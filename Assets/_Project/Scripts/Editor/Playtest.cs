using System.IO;
using System.Linq;
using System.Text;
using MarbleRace.Marbles;
using MarbleRace.Race;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MarbleRace.EditorTools
{
    /// <summary>
    /// Headless playtest: opens a scene, enters Play mode at a fixed 60 fps, saves camera shots at
    /// set times, logs marble state, then quits. Dev tool only.
    /// -executeMethod MarbleRace.EditorTools.Playtest.Run -outDir &lt;dir&gt; [-scene &lt;path&gt;] [-duration 25] [-tag name]
    /// </summary>
    [InitializeOnLoad]
    public static class Playtest
    {
        const string KeyOut = "MR_PT_OUT", KeyDur = "MR_PT_DUR", KeyTag = "MR_PT_TAG", KeyClose = "MR_PT_CLOSE";
        static bool _closeDone;
        static readonly float[] Shots = { 0.5f, 1.5f, 2.5f, 4f, 6f, 9f, 13f, 18f, 24f };
        static int _nextShot;
        static readonly StringBuilder Log = new StringBuilder();

        public static void Run()
        {
            SessionState.SetString(KeyOut, EditorUtil.Arg("-outDir", "Temp/Playtest"));
            SessionState.SetFloat(KeyDur, float.Parse(EditorUtil.Arg("-duration", "25"), System.Globalization.CultureInfo.InvariantCulture));
            SessionState.SetString(KeyTag, EditorUtil.Arg("-tag", "run"));
            SessionState.SetString(KeyClose, EditorUtil.Arg("-closeup", ""));
            EditorSceneManager.OpenScene(EditorUtil.Arg("-scene", Phase1SceneBuilder.ScenePath));
            Hook();
            EditorApplication.EnterPlaymode();
        }

        // Covers both cases: domain reload on enter-play (static ctor runs again) and no reload (Run hooked it).
        static Playtest()
        {
            if (!string.IsNullOrEmpty(SessionState.GetString(KeyOut, ""))) Hook();
        }

        static void Hook()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (Time.captureFramerate != 60) Time.captureFramerate = 60;

            string outDir = SessionState.GetString(KeyOut, "");
            string tag = SessionState.GetString(KeyTag, "run");
            float dur = SessionState.GetFloat(KeyDur, 25f);
            float t = Time.time;

            // optional close-up: -closeup x,y,orthoSize (taken once, at 0.9 s)
            string close = SessionState.GetString(KeyClose, "");
            if (!_closeDone && close.Length > 0 && t >= 0.9f && Camera.main)
            {
                _closeDone = true;
                var v = close.Split(',');
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                var cam = Camera.main;
                var (pos, size) = (cam.transform.position, cam.orthographicSize);
                var target = new Vector3(float.Parse(v[0], ci), float.Parse(v[1], ci), 0f);
                cam.transform.position = target - cam.transform.forward * 25f;
                cam.orthographicSize = float.Parse(v[2], ci);
                EditorUtil.Capture(cam, Path.Combine(outDir, $"{tag}_closeup.png"), 1080, 1080 * 16 / 9);
                cam.transform.position = pos;
                cam.orthographicSize = size;
            }

            if (_nextShot < Shots.Length && t >= Shots[_nextShot])
            {
                var cam = Camera.main;
                if (cam) EditorUtil.Capture(cam, Path.Combine(outDir, $"{tag}_{_nextShot:00}_{Shots[_nextShot]:0.0}s.png"), 540, 960);
                Log.AppendLine($"t={t:0.00} " + Snapshot());
                _nextShot++;
            }

            if (t >= dur)
            {
                var starter = Object.FindAnyObjectByType<SandboxRaceStarter>();
                Log.Insert(0, $"seed={(starter ? starter.Seed : 0)}\n");
                Log.AppendLine("FINAL " + Snapshot(true));
                File.WriteAllText(Path.Combine(outDir, tag + "_log.txt"), Log.ToString());
                Debug.Log("PLAYTEST DONE\n" + Log);
                SessionState.EraseString(KeyOut);
                EditorApplication.update -= Tick;
                _nextShot = 0;
                _closeDone = false;
                Log.Clear();
                File.WriteAllText(Path.Combine(outDir, tag + "_done.txt"), "done");
                if (Application.isBatchMode) EditorApplication.Exit(0);
                else EditorApplication.ExitPlaymode();   // running inside the user's open Editor
            }
        }

        static string Snapshot(bool detail = false)
        {
            var ms = Object.FindObjectsByType<Marble>().OrderBy(m => m.Number).ToArray();
            int rescues = ms.Sum(m => m.GetComponent<AntiStuck>().RescueCount);
            float minY = ms.Length > 0 ? ms.Min(m => m.Body.position.y) : 0, maxY = ms.Length > 0 ? ms.Max(m => m.Body.position.y) : 0;
            var s = $"marbles={ms.Length} yRange=[{minY:0.00},{maxY:0.00}] rescues={rescues}";
            if (detail)
                s += "\n" + string.Join("\n", ms.Select(m => $"  #{m.Number} pos={m.Body.position:F2} v={m.Body.linearVelocity.magnitude:0.00} rescues={m.GetComponent<AntiStuck>().RescueCount} state={m.State}"));
            return s;
        }
    }
}
