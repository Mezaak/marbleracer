using System;
using System.Collections.Generic;
using MarbleRace.Core;
using MarbleRace.Data;
using MarbleRace.Marbles;
using MarbleRace.Track;
using UnityEngine;

namespace MarbleRace.Race
{
    public enum RacePhase { Idle, Countdown, Racing, Finished, Replay }

    /// <summary>
    /// Runs a race on a track: builds it, spawns the roster, seeds the RNG, counts down, releases,
    /// keeps live standings, records the finish order and ends the race.
    /// The race clock and countdown run on physics steps, so a replay with the same seed sees the
    /// same sequence of steps at 1x, 2x or after pauses.
    /// </summary>
    public class RaceManager : MonoBehaviour
    {
        [SerializeField] TrackPieceCatalog catalog;
        [SerializeField] Transform trackRoot;
        [SerializeField] MarbleSpawner spawner;
        [SerializeField] MarbleDefaults defaults;

        [Header("Timing (seconds of race time)")]
        [SerializeField] float countdown = 3f;
        [Tooltip("After the first marble finishes, the rest get this long.")]
        [SerializeField] float lateLimit = 60f;
        [SerializeField] float maxRaceTime = 300f;

        public RacePhase Phase { get; private set; } = RacePhase.Idle;
        public TrackData Track { get; private set; }
        public int Seed { get; private set; }
        public float RaceTime { get; private set; }
        /// <summary>Countdown seconds left (3, 2, 1) or 0 = go.</summary>
        public int CountdownValue { get; private set; }
        public bool Paused { get; private set; }
        public float Speed { get; private set; } = 1f;
        public Transform TrackRoot => trackRoot;
        public SpawnArea Spawn { get; private set; }
        public ProgressField Field { get; private set; }

        /// <summary>Finished marbles in finish order, then the rest by distance to the finish.</summary>
        public IReadOnlyList<Marble> Standings => _standings;
        public IReadOnlyList<Marble> FinishOrder => _finishOrder;
        /// <summary>Marbles over the line so far (during a replay: so far in the replay).</summary>
        public int FinishedCount { get { int n = 0; foreach (var m in _finishOrder) if (HasFinished(m)) n++; return n; } }
        public bool CanReplay => _frames.Count > 1;
        public bool IsReplaying => Phase == RacePhase.Replay;
        public IReadOnlyList<Marble> Marbles => _marbles;

        public event Action PhaseChanged;
        public event Action<int> CountdownTick;
        /// <summary>marble, place (1-based), race time</summary>
        public event Action<Marble, int, float> MarbleFinished;
        public event Action<Marble> MarbleRescued;

        readonly List<Marble> _marbles = new List<Marble>();
        readonly List<Marble> _standings = new List<Marble>();
        readonly List<Marble> _finishOrder = new List<Marble>();
        readonly Dictionary<Marble, float> _finishTime = new Dictionary<Marble, float>();
        readonly Dictionary<Marble, float> _progress = new Dictionary<Marble, float>();
        int _steps, _countdownSteps;
        // recording: per physics step, x/y/angle of every marble and every moving track body
        readonly List<float[]> _frames = new List<float[]>();
        readonly List<Rigidbody2D> _bodies = new List<Rigidbody2D>();
        float _replayTime;
        int _replayFinishIdx;
        float _firstFinish = -1f;
        Bounds _bounds;

        void OnEnable() => FinishLine.MarbleFinished += OnFinishLine;

        void OnDisable()
        {
            FinishLine.MarbleFinished -= OnFinishLine;
            Time.timeScale = 1f;
            Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
            if (Phase != RacePhase.Idle) RaceSimulation.Stop();
        }

        // ------------------------------------------------------------------ control

        public void LoadTrack(TrackData track)
        {
            Abort();
            Track = track;
            TrackBuilder.Build(track, catalog, trackRoot);
            Physics2D.SyncTransforms();
            Spawn = TrackBuilder.FindInTrack<SpawnArea>(trackRoot);
            if (MarbleRace.Scenery.EnvironmentBuilder.Current)
                MarbleRace.Scenery.EnvironmentBuilder.Current.Apply(track.theme, TrackBuilder.WorldBounds(trackRoot), track.name);
        }

        /// <summary>Null seed = a new random race; pass Seed to replay the last one.</summary>
        public bool StartRace(int? seed = null)
        {
            if (Track == null) return false;
            StopReplay();
            RaceSimulation.Stop();
            // a fresh copy of the track: every moving part starts from its rest pose
            TrackBuilder.Build(Track, catalog, trackRoot);
            Physics2D.SyncTransforms();
            Spawn = TrackBuilder.FindInTrack<SpawnArea>(trackRoot);
            if (!Spawn || !TrackBuilder.FindInTrack<FinishLine>(trackRoot)) return false;
            _bounds = TrackBuilder.WorldBounds(trackRoot);

            var roster = MarbleRosterStore.Load(defaults);
            _marbles.Clear();
            _marbles.AddRange(spawner.Spawn(roster));
            _finishOrder.Clear();
            _finishTime.Clear();
            _progress.Clear();
            _standings.Clear();
            _standings.AddRange(_marbles);
            _firstFinish = -1f;
            RaceTime = 0f;
            Field = null;

            Seed = RaceRandom.BeginRace(seed);
            RaceRandom.RandomizeScene();
            Spawn.CloseGate();
            Spawn.Arrange(_marbles);

            _steps = 0;
            _countdownSteps = Mathf.RoundToInt(countdown / Time.fixedDeltaTime);
            CountdownValue = Mathf.CeilToInt(countdown);
            SetPhase(RacePhase.Countdown);
            CountdownTick?.Invoke(CountdownValue);
            ApplyTimeScale();
            Debug.Log($"[Race] '{Track.name}' seed {Seed}, {_marbles.Count} marbles");
            return true;
        }

        /// <summary>Back to the lobby state: marbles removed, track kept.</summary>
        public void Abort()
        {
            StopReplay();
            _frames.Clear();
            RaceSimulation.Stop();
            spawner.Clear();
            _marbles.Clear();
            _standings.Clear();
            _finishOrder.Clear();
            Paused = false;
            ApplyTimeScale();
            if (Phase != RacePhase.Idle) SetPhase(RacePhase.Idle);
        }

        public void SetPaused(bool paused)
        {
            Paused = paused;
            ApplyTimeScale();
            PhaseChanged?.Invoke();
        }

        public void TogglePause() => SetPaused(!Paused);

        public void ToggleSpeed()
        {
            Speed = Speed > 1.5f ? 1f : 2f;
            ApplyTimeScale();
            PhaseChanged?.Invoke();
        }

        void ApplyTimeScale() => Time.timeScale = Paused && Phase != RacePhase.Idle ? 0f : (Phase == RacePhase.Idle || Phase == RacePhase.Finished ? 1f : Speed);

        void SetPhase(RacePhase p)
        {
            Phase = p;
            ApplyTimeScale();
            PhaseChanged?.Invoke();
        }

        public bool HasFinished(Marble m) =>
            _finishTime.TryGetValue(m, out var t) && (Phase != RacePhase.Replay || t <= RaceTime + 1e-4f);
        public float FinishTimeOf(Marble m) => HasFinished(m) ? _finishTime[m] : -1f;
        public int PlaceOf(Marble m) => _standings.IndexOf(m) + 1;
        /// <summary>0 at the start .. 1 at the finish.</summary>
        public float ProgressOf(Marble m)
        {
            if (HasFinished(m)) return 1f;
            if (Field == null || !_progress.TryGetValue(m, out var d) || float.IsInfinity(d)) return 0f;
            return Field.MaxDistance > 0 ? Mathf.Clamp01(1f - d / Field.MaxDistance) : 0f;
        }

        // ------------------------------------------------------------------ simulation

        void FixedUpdate()
        {
            switch (Phase)
            {
                case RacePhase.Countdown:
                    _steps++;
                    int left = Mathf.CeilToInt((_countdownSteps - _steps) * Time.fixedDeltaTime);
                    if (left != CountdownValue && left > 0) { CountdownValue = left; CountdownTick?.Invoke(left); }
                    if (_steps >= _countdownSteps) Go();
                    break;
                case RacePhase.Racing:
                case RacePhase.Finished:
                    _steps++;
                    if (Phase == RacePhase.Racing)
                    {
                        RaceTime += Time.fixedDeltaTime;
                        if (_steps % 15 == 0) RescueEscaped();
                        Record();
                        CheckEnd();
                    }
                    break;
            }
        }

        void Go()
        {
            Spawn.OpenGate();
            Field = ProgressField.Build(trackRoot, _marbles.Count > 0 ? _marbles[0].Radius : 0.195f, 1 << LayerMask.NameToLayer("Track"));
            RaceSimulation.Start();
            foreach (var m in _marbles) m.Release();
            _bodies.Clear();
            _frames.Clear();
            foreach (var m in _marbles) _bodies.Add(m.Body);
            foreach (var rb in trackRoot.GetComponentsInChildren<Rigidbody2D>())
                if (rb.bodyType == RigidbodyType2D.Kinematic) _bodies.Add(rb);
            Record();
            _steps = 0;
            CountdownValue = 0;
            CountdownTick?.Invoke(0);
            SetPhase(RacePhase.Racing);
        }

        void OnFinishLine(Marble m)
        {
            if (Phase != RacePhase.Racing || !_marbles.Contains(m) || _finishTime.ContainsKey(m)) return;
            _finishTime[m] = RaceTime;
            _finishOrder.Add(m);
            if (_firstFinish < 0) _firstFinish = RaceTime;
            MarbleFinished?.Invoke(m, _finishOrder.Count, RaceTime);
        }

        void CheckEnd()
        {
            bool all = _finishOrder.Count >= _marbles.Count;
            bool late = _firstFinish >= 0 && RaceTime - _firstFinish > lateLimit;
            if (all || late || RaceTime > maxRaceTime)
            {
                UpdateStandings();
                SetPhase(RacePhase.Finished);
            }
        }

        /// <summary>A marble that left the course is dropped back in under the start area.</summary>
        void RescueEscaped()
        {
            foreach (var m in _marbles)
            {
                if (!m.IsRacing) continue;
                var p = m.Body.position;
                if (p.y < _bounds.min.y - 3f || p.x < _bounds.min.x - 3f || p.x > _bounds.max.x + 3f)
                {
                    m.Body.position = Spawn.Center + new Vector2(RaceRandom.Signed(Spawn.Size.x * 0.3f), -Spawn.Size.y * 0.5f - 0.3f);
                    m.Body.linearVelocity = Vector2.zero;
                    MarbleRescued?.Invoke(m);
                }
            }
        }

        void Update()
        {
            if (Phase == RacePhase.Racing) UpdateStandings();
            else if (Phase == RacePhase.Replay) ReplayStep();
        }

        // ------------------------------------------------------------------ replay

        void Record()
        {
            var f = new float[_bodies.Count * 3];
            for (int i = 0; i < _bodies.Count; i++)
            {
                var rb = _bodies[i];
                f[i * 3] = rb.position.x; f[i * 3 + 1] = rb.position.y; f[i * 3 + 2] = rb.rotation;
            }
            _frames.Add(f);
        }

        /// <summary>Plays the recorded race back exactly (physics paused). Ends on the results again.</summary>
        public bool StartReplay()
        {
            if (!CanReplay || Phase != RacePhase.Finished) return false;
            Physics2D.simulationMode = SimulationMode2D.Script;
            foreach (var rb in _bodies) if (rb) rb.interpolation = RigidbodyInterpolation2D.None;
            foreach (var m in _marbles) SetMarbleBehaviours(m, false);
            _replayTime = 0f;
            _replayFinishIdx = 0;
            RaceTime = 0f;
            Paused = false;
            SetPhase(RacePhase.Replay);
            ApplyFrame(0f);
            UpdateStandings();
            return true;
        }

        void StopReplay()
        {
            if (Phase != RacePhase.Replay && Physics2D.simulationMode == SimulationMode2D.FixedUpdate) return;
            Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
            foreach (var rb in _bodies) if (rb) rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            foreach (var m in _marbles) if (m) SetMarbleBehaviours(m, true);
            if (_frames.Count > 0) ApplyFrame(_frames.Count - 1);
            Physics2D.SyncTransforms();
        }

        static void SetMarbleBehaviours(Marble m, bool on)
        {
            foreach (var b in m.GetComponents<MonoBehaviour>())
                if (b is AntiStuck || b is MarbleChaos) b.enabled = on;
        }

        void ReplayStep()
        {
            _replayTime += Time.deltaTime;
            float frame = _replayTime / Time.fixedDeltaTime;
            if (frame >= _frames.Count - 1)
            {
                ApplyFrame(_frames.Count - 1);
                RaceTime = (_frames.Count - 1) * Time.fixedDeltaTime;
                StopReplay();
                SetPhase(RacePhase.Finished);
                UpdateStandings();
                return;
            }
            ApplyFrame(frame);
            RaceTime = _replayTime;
            while (_replayFinishIdx < _finishOrder.Count && _finishTime[_finishOrder[_replayFinishIdx]] <= RaceTime)
            {
                var m = _finishOrder[_replayFinishIdx++];
                MarbleFinished?.Invoke(m, _replayFinishIdx, _finishTime[m]);
            }
            UpdateStandings();
        }

        void ApplyFrame(float frame)
        {
            int a = Mathf.Clamp(Mathf.FloorToInt(frame), 0, _frames.Count - 1);
            int b = Mathf.Min(a + 1, _frames.Count - 1);
            float k = frame - a;
            float[] fa = _frames[a], fb = _frames[b];
            for (int i = 0; i < _bodies.Count; i++)
            {
                var rb = _bodies[i];
                if (!rb) continue;
                var p = new Vector2(Mathf.Lerp(fa[i * 3], fb[i * 3], k), Mathf.Lerp(fa[i * 3 + 1], fb[i * 3 + 1], k));
                float r = Mathf.LerpAngle(fa[i * 3 + 2], fb[i * 3 + 2], k);
                rb.position = p;
                rb.rotation = r;
                rb.transform.SetPositionAndRotation(new Vector3(p.x, p.y, rb.transform.position.z), Quaternion.Euler(0, 0, r));
            }
        }

        Vector2 PosOf(Marble m) => Phase == RacePhase.Replay ? (Vector2)m.transform.position : m.Body.position;

        void UpdateStandings()
        {
            if (Field != null)
                foreach (var m in _marbles)
                    if (!HasFinished(m)) _progress[m] = Field.Distance(PosOf(m));
            _standings.Clear();
            foreach (var m in _finishOrder) if (HasFinished(m)) _standings.Add(m);
            int start = _standings.Count;
            foreach (var m in _marbles) if (!HasFinished(m)) _standings.Add(m);
            _standings.Sort(start, _standings.Count - start, Comparer<Marble>.Create(CompareRacing));
        }

        int CompareRacing(Marble a, Marble b)
        {
            float da = _progress.TryGetValue(a, out var x) ? x : float.PositiveInfinity;
            float db = _progress.TryGetValue(b, out var y) ? y : float.PositiveInfinity;
            int c = da.CompareTo(db);
            if (c != 0) return c;
            c = PosOf(a).y.CompareTo(PosOf(b).y);
            return c != 0 ? c : a.Number.CompareTo(b.Number);
        }
    }
}
