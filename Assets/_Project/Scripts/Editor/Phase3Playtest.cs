using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MarbleRace.Builder;
using MarbleRace.Builder.UI;
using MarbleRace.Data;
using MarbleRace.Marbles;
using MarbleRace.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MarbleRace.EditorTools
{
    /// <summary>
    /// Scripted run of the TrackBuilder scene: drives the editor through its public API, renders
    /// camera + UI into a 1080x1920 target and saves shots, then checks save/load and a test race.
    /// MarbleRace.EditorTools.Phase3Playtest.Run  -outDir dir [-duration 30]
    /// </summary>
    [InitializeOnLoad]
    public static class Phase3Playtest
    {
        const string KeyOut = "MR_P3_OUT", KeyDur = "MR_P3_DUR";
        static readonly StringBuilder Log = new StringBuilder();
        static RenderTexture _rt;
        static int _step;
        static int _finished;
        static readonly List<string> Order = new List<string>();
        static float _testStart = -1f;
        static int _nextRaceShot;
        static readonly float[] RaceShots = { 0.6f, 2f, 4f, 7f, 11f, 16f, 22f };

        public static void Run()
        {
            SessionState.SetString(KeyOut, Path.GetFullPath(EditorUtil.Arg("-outDir", "Temp/P3")));
            SessionState.SetFloat(KeyDur, float.Parse(EditorUtil.Arg("-duration", "30"), System.Globalization.CultureInfo.InvariantCulture));
            Directory.CreateDirectory(SessionState.GetString(KeyOut, ""));
            AgentBridge.EnsureSceneSafe();
            EditorSceneManager.OpenScene(Phase3Builder.ScenePath);
            Reset();
            Hook();
            EditorApplication.EnterPlaymode();
        }

        static Phase3Playtest()
        {
            if (!string.IsNullOrEmpty(SessionState.GetString(KeyOut, ""))) Hook();
        }

        static void Hook()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void Reset()
        {
            _step = 0; _finished = 0; _testStart = -1f; _nextRaceShot = 0;
            Order.Clear(); Log.Clear();
            if (_rt) { _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); _rt = null; }
        }

        static string Out => SessionState.GetString(KeyOut, "");

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (Time.captureFramerate != 60) Time.captureFramerate = 60;
            var ctl = UnityEngine.Object.FindAnyObjectByType<TrackEditorController>();
            if (!ctl) return;
            float t = Time.time;
            try { Steps(ctl, t); }
            catch (Exception e)
            {
                Log.AppendLine("EXCEPTION " + e);
                Finish();
            }
        }

        static bool At(float time, float t) => t >= time;

        static void Steps(TrackEditorController ctl, float t)
        {
            switch (_step)
            {
                case 0:
                    if (!At(0.1f, t)) return;
                    SetupCapture(ctl);
                    ctl.FrameTrack();
                    FinishLine.MarbleFinished += m => { _finished++; Order.Add($"{m.Number}:{m.DisplayName}"); };
                    _step++;
                    break;
                case 1:
                    if (!At(0.7f, t)) return;
                    Shot("01_new_track");
                    Log.AppendLine($"new track: '{ctl.TrackName}' pieces={ctl.CurrentTrack().pieces.Count} problems={ctl.Validate() ?? "none"}");
                    var sample = TrackStore.List().FirstOrDefault(f => f.builtIn);
                    Log.AppendLine($"files: {string.Join(", ", TrackStore.List().Select(f => f.name + (f.builtIn ? "(örnek)" : "")))}");
                    ctl.Open(sample);
                    _step++;
                    break;
                case 2:
                    if (!At(1.2f, t)) return;
                    Shot("02_sample_open");
                    Log.AppendLine($"sample: '{ctl.TrackName}' pieces={ctl.CurrentTrack().pieces.Count} dirty={ctl.Dirty} problems={ctl.Validate() ?? "none"}");
                    var spinner = FindPiece(ctl, "spinner-two");
                    ctl.Select(spinner);
                    _step++;
                    break;
                case 3:
                    if (!At(1.5f, t)) return;
                    Shot("03_selected_spinner");
                    // chain a new slope after a selected slope, then undo it
                    var slope = FindPiece(ctl, "slant-a");
                    ctl.Select(slope);
                    int before = ctl.CurrentTrack().pieces.Count;
                    var added = ctl.AddPiece(ctl.Catalog.Get("slant-long-d"));
                    float gapToChain = added ? Vector2.Distance(added.WorldEntry, slope.WorldExit) : -1f;
                    Log.AppendLine($"add: {before} -> {ctl.CurrentTrack().pieces.Count}, chain gap={gapToChain:0.000}, canUndo={ctl.CanUndo}");
                    _step++;
                    break;
                case 4:
                    if (!At(1.8f, t)) return;
                    Shot("04_added_piece");
                    ctl.Undo();
                    _step++;
                    break;
                case 5:
                    if (!At(2.1f, t)) return;
                    Log.AppendLine($"undo: pieces={ctl.CurrentTrack().pieces.Count} canRedo={ctl.CanRedo}");
                    UnityEngine.Object.FindAnyObjectByType<TrackFilePanel>().Show();
                    _step++;
                    break;
                case 6:
                    if (!At(2.4f, t)) return;
                    Shot("05_file_panel");
                    UnityEngine.Object.FindAnyObjectByType<TrackFilePanel>().Hide();
                    // save under a test name, read it back
                    ctl.Rename("Test Parkuru Çğış");
                    bool saved = ctl.Save();
                    var info = TrackStore.List().FirstOrDefault(f => !f.builtIn && f.file == ctl.CurrentPath);
                    var back = info != null ? TrackStore.Load(info) : null;
                    var now = ctl.CurrentTrack();
                    bool same = back != null && back.pieces.Count == now.pieces.Count &&
                                back.pieces.Zip(now.pieces, (x, y) => x.def == y.def && Mathf.Abs(x.x - y.x) < 0.002f && Mathf.Abs(x.rot - y.rot) < 0.01f && x.flip == y.flip).All(b => b);
                    Log.AppendLine($"save: ok={saved} path={ctl.CurrentPath} roundTrip={same} name='{back?.name}' dirty={ctl.Dirty}");
                    _step++;
                    break;
                case 7:
                    if (!At(2.7f, t)) return;
                    Shot("06_saved");
                    ctl.StartTest();
                    _testStart = t;
                    Log.AppendLine($"test started: testing={ctl.Testing} marbles={UnityEngine.Object.FindObjectsByType<Marble>().Length}");
                    _step++;
                    break;
                case 8:
                    float rt = t - _testStart;
                    if (_nextRaceShot < RaceShots.Length && rt >= RaceShots[_nextRaceShot])
                    {
                        Shot($"07_race_{_nextRaceShot:00}_{RaceShots[_nextRaceShot]:0.0}s");
                        Log.AppendLine($"race t={rt:0.0} finished={_finished} " + MarbleSummary());
                        _nextRaceShot++;
                    }
                    if (rt >= SessionState.GetFloat(KeyDur, 30f) - 3f || (_finished > 0 && _finished == UnityEngine.Object.FindObjectsByType<Marble>().Length && rt > 3f))
                    {
                        Log.AppendLine($"race end t={rt:0.0} finished={_finished}: {string.Join(", ", Order)}");
                        ctl.StopTest();
                        _step++;
                    }
                    break;
                case 9:
                    Shot("08_after_test");
                    Log.AppendLine($"after stop: testing={ctl.Testing} marbles active={UnityEngine.Object.FindObjectsByType<Marble>().Length}");
                    var mine = TrackStore.List().FirstOrDefault(f => !f.builtIn && f.file == ctl.CurrentPath);
                    if (mine != null) Log.AppendLine($"cleanup delete={TrackStore.Delete(mine)}");
                    Finish();
                    break;
            }
        }

        static TrackPiece FindPiece(TrackEditorController ctl, string id)
        {
            foreach (var p in UnityEngine.Object.FindObjectsByType<TrackPiece>())
                if (p.Definition && p.Definition.id == id && p.gameObject.activeInHierarchy) return p;
            return null;
        }

        static string MarbleSummary()
        {
            var ms = UnityEngine.Object.FindObjectsByType<Marble>();
            if (ms.Length == 0) return "no marbles";
            int rescues = ms.Sum(m => m.GetComponent<AntiStuck>().RescueCount);
            return $"marbles={ms.Length} y=[{ms.Min(m => m.Body.position.y):0.0},{ms.Max(m => m.Body.position.y):0.0}] rescues={rescues}";
        }

        /// <summary>Camera renders into a portrait target; the canvas is switched to camera space so it lands in the shot.</summary>
        static void SetupCapture(TrackEditorController ctl)
        {
            _rt = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _rt.Create();
            var cam = ctl.Camera;
            cam.targetTexture = _rt;
            var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
        }

        static void Shot(string name)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            // half size is plenty to review
            var small = new RenderTexture(540, 960, 0);
            Graphics.Blit(tex, small);
            RenderTexture.active = small;
            var tex2 = new Texture2D(540, 960, TextureFormat.RGB24, false);
            tex2.ReadPixels(new Rect(0, 0, 540, 960), 0, 0);
            tex2.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(Out, name + ".png"), tex2.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(tex2);
            small.Release();
            UnityEngine.Object.DestroyImmediate(small);
        }

        static void Finish()
        {
            string dir = Out;
            File.WriteAllText(Path.Combine(dir, "p3_log.txt"), Log.ToString());
            Debug.Log("PHASE3 PLAYTEST\n" + Log);
            SessionState.EraseString(KeyOut);
            EditorApplication.update -= Tick;
            var ctl = UnityEngine.Object.FindAnyObjectByType<TrackEditorController>();
            if (ctl && ctl.Camera) ctl.Camera.targetTexture = null;
            Reset();
            File.WriteAllText(Path.Combine(dir, "p3_done.txt"), "done");
            if (Application.isBatchMode) EditorApplication.Exit(0);
            else EditorApplication.ExitPlaymode();
        }
    }
}
