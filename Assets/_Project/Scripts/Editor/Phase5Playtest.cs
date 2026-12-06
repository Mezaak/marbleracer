using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MarbleRace.Data;
using MarbleRace.Race;
using MarbleRace.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MarbleRace.EditorTools
{
    /// <summary>
    /// Races every built-in themed track once (2x speed) and shoots the lobby view, the start,
    /// the middle and the end of each. MarbleRace.EditorTools.Phase5Playtest.Run -outDir dir [-only a1]
    /// </summary>
    [InitializeOnLoad]
    public static class Phase5Playtest
    {
        const string KeyOut = "MR_P5_OUT", KeyOnly = "MR_P5_ONLY";
        static readonly StringBuilder Log = new StringBuilder();
        static RenderTexture _rt;
        static int _step, _track, _shot, _rescues;
        static float _mark;
        static List<TrackFileInfo> _tracks;
        static readonly Dictionary<MarbleRace.Marbles.Marble, Queue<Vector2>> _trail = new Dictionary<MarbleRace.Marbles.Marble, Queue<Vector2>>();
        static readonly float[] Shots = { 0.6f, 5f, 10f };

        public static void Run()
        {
            SessionState.SetString(KeyOut, Path.GetFullPath(EditorUtil.Arg("-outDir", "Temp/P5")));
            SessionState.SetString(KeyOnly, EditorUtil.Arg("-only", ""));
            Directory.CreateDirectory(Out);
            AgentBridge.EnsureSceneSafe();
            EditorSceneManager.OpenScene(Phase4Builder.ScenePath);
            Reset();
            Hook();
            EditorApplication.EnterPlaymode();
        }

        static Phase5Playtest() { if (!string.IsNullOrEmpty(SessionState.GetString(KeyOut, ""))) Hook(); }
        static void Hook() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }
        static string Out => SessionState.GetString(KeyOut, "");

        static void Reset()
        {
            _step = 0; _track = 0; _shot = 0; _mark = 0; _tracks = null;
            Log.Clear();
            if (_rt) { _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); _rt = null; }
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (Time.captureFramerate != 60) Time.captureFramerate = 60;
            var race = UnityEngine.Object.FindAnyObjectByType<RaceManager>();
            if (!race) return;
            foreach (var m in race.Marbles)
            {
                if (!m) continue;
                if (!_trail.TryGetValue(m, out var q)) _trail[m] = q = new Queue<Vector2>();
                if (q.Count == 0 || (q.Last() - m.Body.position).sqrMagnitude > 0.25f) { q.Enqueue(m.Body.position); if (q.Count > 4) q.Dequeue(); }
            }
            try { Steps(race, Time.unscaledTime); }
            catch (Exception e) { Log.AppendLine("EXCEPTION " + e); Finish(); }
        }

        static string Tag => $"{_track + 1}_{_tracks[_track].file.Replace("Tracks/", "")}";

        static void Steps(RaceManager race, float t)
        {
            switch (_step)
            {
                case 0:
                    if (t < 0.3f) return;
                    SetupCapture();
                    string only = SessionState.GetString(KeyOnly, "");
                    _tracks = TrackStore.List().Where(f => f.builtIn && f.file.Contains("/a") && (only == "" || f.file.Contains(only))).ToList();
                    Log.AppendLine($"tracks: {string.Join(", ", _tracks.Select(x => x.name))}");
                    race.MarbleRescued += m =>
                    {
                        _rescues++;
                        if (_trail.TryGetValue(m, out var q) && _rescues <= 12)
                            Log.AppendLine($"    rescue {m.DisplayName}: seen at {string.Join(" ", q.Select(v => $"({v.x:0.0},{v.y:0.0})"))}");
                    };
                    _step = 1; break;
                case 1:   // pick the track the way the lobby does
                    if (_track >= _tracks.Count) { Finish(); return; }
                    var data = TrackStore.Load(_tracks[_track]);
                    race.LoadTrack(data);
                    UnityEngine.Object.FindAnyObjectByType<RaceCamera>().Snap();
                    Log.AppendLine($"[{data.name}] theme={data.theme} pieces={data.pieces.Count}");
                    _mark = t; _step = 2; break;
                case 2:
                    if (t - _mark < 0.5f) return;
                    Shot(Tag + "_0_lobby");
                    _rescues = 0; _trail.Clear();
                    Log.AppendLine($"  start ok={race.StartRace()}");
                    if (race.Speed < 1.5f) race.ToggleSpeed();
                    _shot = 0; _mark = t; _step = 3; break;
                case 3:
                    if (_shot < Shots.Length && race.RaceTime >= Shots[_shot] && race.Phase == RacePhase.Racing)
                    {
                        Shot($"{Tag}_{_shot + 1}_race_{Shots[_shot]:0}s");
                        _shot++;
                    }
                    if (race.Phase == RacePhase.Finished)
                    {
                        var times = race.FinishOrder.Select(m => race.FinishTimeOf(m)).ToList();
                        Log.AppendLine($"  finished {race.FinishedCount}/{race.Marbles.Count} first={times.FirstOrDefault():0.0}s last={race.RaceTime:0.0}s rescues={_rescues}");
                        Log.AppendLine("  " + string.Join(" ", times.Select(x => x.ToString("0.0"))));
                        _mark = t; _step = 4;
                    }
                    else if (t - _mark > 240f) { Log.AppendLine("  TIMEOUT"); _step = 4; }
                    break;
                case 4:
                    if (t - _mark < 2.2f) return;
                    Shot(Tag + "_9_results");
                    UnityEngine.Object.FindAnyObjectByType<ResultsPanel>().Hide();
                    race.Abort();
                    _track++; _step = 1; break;
            }
        }

        static void SetupCapture()
        {
            _rt = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _rt.Create();
            var cam = Camera.main;
            cam.targetTexture = _rt;
            foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>())
            {
                if (!canvas.isRootCanvas) continue;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
            }
        }

        static void Shot(string name)
        {
            Canvas.ForceUpdateCanvases();
            var prev = RenderTexture.active;
            var small = new RenderTexture(540, 960, 0);
            Graphics.Blit(_rt, small);
            RenderTexture.active = small;
            var tex = new Texture2D(540, 960, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 540, 960), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(Out, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            small.Release();
            UnityEngine.Object.DestroyImmediate(small);
        }

        static void Finish()
        {
            string dir = Out;
            File.WriteAllText(Path.Combine(dir, "p5_log.txt"), Log.ToString());
            Debug.Log("PHASE5 PLAYTEST\n" + Log);
            SessionState.EraseString(KeyOut);
            EditorApplication.update -= Tick;
            if (Camera.main) Camera.main.targetTexture = null;
            Reset();
            File.WriteAllText(Path.Combine(dir, "p5_done.txt"), "done");
            EditorApplication.ExitPlaymode();
        }
    }
}
