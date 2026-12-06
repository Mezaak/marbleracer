using MarbleRace.Marbles;
using MarbleRace.Track;
using UnityEngine;

namespace MarbleRace.Race
{
    public enum RaceCameraMode { Leader, Overview }

    /// <summary>
    /// Orthographic, pitched race camera. Leader: smooth-damps onto the leading marble that is still
    /// racing (with a little look-ahead). Overview: zooms out to keep the whole racing pack in view.
    /// The view never leaves the track sideways when the track is narrower than the screen.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class RaceCamera : MonoBehaviour
    {
        [SerializeField] RaceManager race;
        [SerializeField] RaceCameraMode mode = RaceCameraMode.Leader;
        [SerializeField] float followSize = 4.2f;
        [SerializeField] float maxSize = 16f;
        [SerializeField] float smoothTime = 0.35f;
        [SerializeField] float zoomSmoothTime = 0.5f;
        [SerializeField] float lookAhead = 0.25f;
        [SerializeField] float distance = 25f;
        [Tooltip("Screen space kept for the top bar / leaderboard (fraction of height).")]
        [SerializeField] float topInset = 0.1f;

        public RaceCameraMode Mode { get => mode; set => mode = value; }

        Camera _cam;
        Vector2 _pos, _vel;
        float _size, _sizeVel;
        bool _snap = true;

        void Awake()
        {
            _cam = GetComponent<Camera>();
            _size = _cam.orthographicSize;
            _pos = Focus(transform.position);
        }

        public void ToggleMode() => mode = mode == RaceCameraMode.Leader ? RaceCameraMode.Overview : RaceCameraMode.Leader;

        /// <summary>Jump to the target next frame instead of gliding (new race, new track).</summary>
        public void Snap() => _snap = true;

        Vector2 Focus(Vector3 camPos)
        {
            // the point on the z=0 plane the camera looks at
            var f = transform.forward;
            float t = -camPos.z / f.z;
            return camPos + f * t;
        }

        float CosPitch => Mathf.Cos(transform.eulerAngles.x * Mathf.Deg2Rad);

        /// <summary>Ortho size that shows a world box (the pitch squashes height).</summary>
        float SizeFor(Vector2 size, float margin) =>
            Mathf.Max(size.y * CosPitch * 0.5f / (1f - topInset), (size.x * 0.5f) / Mathf.Max(0.1f, _cam.aspect)) + margin;

        void LateUpdate()
        {
            if (!race || race.TrackRoot.childCount == 0) return;
            var track = TrackBuilder.WorldBounds(race.TrackRoot);
            float minSize = Mathf.Max(followSize, SizeFor(new Vector2(track.size.x, 0f), 0.3f));
            Vector2 target; float size;

            switch (race.Phase)
            {
                case RacePhase.Idle:
                    target = track.center;
                    size = Mathf.Min(SizeFor(track.size, 0.5f), maxSize * 1.5f);
                    break;
                case RacePhase.Countdown:
                    target = race.Spawn ? race.Spawn.Center + Vector2.down * 1.2f : (Vector2)track.center;
                    size = minSize;
                    break;
                default:
                    if (mode == RaceCameraMode.Overview) PackView(track, out target, out size);
                    else LeaderView(track, out target, out size);
                    size = Mathf.Clamp(size, minSize, maxSize);
                    break;
            }

            // when the track fits across the screen, keep it centred horizontally
            float halfW = size * _cam.aspect;
            if (track.size.x * 0.5f + 0.3f <= halfW) target.x = track.center.x;
            else target.x = Mathf.Clamp(target.x, track.min.x - 0.3f + halfW, track.max.x + 0.3f - halfW);
            // the top bar covers part of the screen: aim a bit higher
            target.y += size * topInset / CosPitch;

            float dt = Time.unscaledDeltaTime;
            if (_snap) { _pos = target; _size = size; _vel = Vector2.zero; _sizeVel = 0f; _snap = false; }
            else
            {
                _pos = Vector2.SmoothDamp(_pos, target, ref _vel, smoothTime / Mathf.Max(1f, race.Speed * 0.75f), Mathf.Infinity, dt);
                _size = Mathf.SmoothDamp(_size, size, ref _sizeVel, zoomSmoothTime, Mathf.Infinity, dt);
            }
            _cam.orthographicSize = _size;
            transform.position = new Vector3(_pos.x, _pos.y, 0f) - transform.forward * distance;
        }

        void LeaderView(Bounds track, out Vector2 target, out float size)
        {
            Marble lead = null;
            foreach (var m in race.Standings) if (m && m.IsRacing) { lead = m; break; }
            if (!lead)
            {
                // everyone is in: look at the finish area
                var line = TrackBuilder.FindInTrack<FinishLine>(race.TrackRoot);
                target = line ? (Vector2)line.transform.position : (Vector2)track.center;
                size = followSize;
                return;
            }
            target = lead.Body.position + lead.Body.linearVelocity * lookAhead;
            size = followSize;
        }

        void PackView(Bounds track, out Vector2 target, out float size)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var m in race.Marbles)
            {
                if (!m || !m.IsRacing) continue;
                if (!any) { b = new Bounds(m.Body.position, Vector3.zero); any = true; }
                else b.Encapsulate(m.Body.position);
            }
            if (!any) { LeaderView(track, out target, out size); return; }
            target = b.center;
            size = SizeFor(b.size, 1.2f);
        }
    }
}
