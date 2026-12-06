using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MarbleRace.Marbles;
using MarbleRace.Race;
using MarbleRace.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MarbleRace.EditorTools
{
    /// <summary>
    /// Scripted run of the Race scene: lobby → roster editor → race (pause, 2x, overview camera)
    /// → results → rematch with the same seed (determinism check) → lobby. Shots at 1080x1920.
    /// MarbleRace.EditorTools.Phase4Playtest.Run -outDir dir [-marbles 0 = saved roster]
    /// </summary>
    [InitializeOnLoad]
    public static class Phase4Playtest
    {
        const string KeyOut = "MR_P4_OUT";
        static readonly StringBuilder Log = new StringBuilder();
        static RenderTexture _rt;
        static int _step, _race, _nextShot;
        static float _mark, _pausedAt;
        static string _firstOrder;
        static readonly float[] RaceShots = { 0.05f, 2f, 5f, 8f, 11f, 14f };

        public static void Run()
        {
            SessionState.SetString(KeyOut, Path.GetFullPath(EditorUtil.Arg("-outDir", "Temp/P4")));
            Directory.CreateDirectory(Out);
            AgentBridge.EnsureSceneSafe();
            EditorSceneManager.OpenScene(Phase4Builder.ScenePath);
            Reset();
            Hook();
            EditorApplication.EnterPlaymode();
        }

        static Phase4Playtest()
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
            _step = 0; _race = 0; _nextShot = 0; _mark = 0; _firstOrder = null;
            Log.Clear();
            if (_rt) { _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); _rt = null; }
        }

        static string Out => SessionState.GetString(KeyOut, "");

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (Time.captureFramerate != 60) Time.captureFramerate = 60;
            var race = UnityEngine.Object.FindAnyObjectByType<RaceManager>();
            if (!race) return;
            try { Steps(race, Time.unscaledTime); }
            catch (Exception e) { Log.AppendLine("EXCEPTION " + e); Finish(); }
        }

        static string Order(RaceManager r) => string.Join(", ", r.Standings.Select(m => $"{m.Number}:{(r.HasFinished(m) ? RaceHud.FormatTime(r.FinishTimeOf(m)) : "DNF")}"));

        static void Steps(RaceManager race, float t)
        {
            switch (_step)
            {
                case 0:
                    if (t < 0.2f) return;
                    SetupCapture();
                    _step++; break;
                case 1:
                    if (t < 0.8f) return;
                    Shot("01_lobby");
                    Log.AppendLine($"lobby: track='{race.Track?.name}' phase={race.Phase}");
                    UnityEngine.Object.FindAnyObjectByType<RosterPanel>().Show();
                    _step++; break;
                case 2:
                    if (t < 1.1f) return;
                    Shot("02_roster");
                    var rp = UnityEngine.Object.FindAnyObjectByType<RosterPanel>();
                    Log.AppendLine($"roster: {rp.Roster.Count} marbles");
                    rp.Close();
                    _step++; break;
                case 3:
                    if (t < 1.3f) return;
                    bool ok = race.StartRace();
                    Log.AppendLine($"start: ok={ok} seed={race.Seed} marbles={race.Marbles.Count}");
                    _mark = t; _nextShot = 0; _race = 1;
                    _step++; break;
                case 4:
                case 7:
                    if (race.Paused)
                    {
                        if (t - _pausedAt < 0.4f) return;
                        Shot("04_paused");
                        race.SetPaused(false);
                        _mark += t - _pausedAt;   // paused time does not count
                    }
                    float rt = t - _mark;
                    if (_race == 1 && _nextShot < RaceShots.Length && race.RaceTime >= RaceShots[_nextShot])
                    {
                        Shot($"03_race_{_nextShot}_{RaceShots[_nextShot]:0.0}s");
                        Log.AppendLine($"  t={rt:0.0} phase={race.Phase} raceTime={race.RaceTime:0.0} finished={race.FinishOrder.Count} leader={(race.Standings.Count > 0 ? race.Standings[0].DisplayName : "-")} lead%={(race.Standings.Count > 0 ? race.ProgressOf(race.Standings[0]) : 0):0.00}");
                        _nextShot++;
                        // exercise the controls mid race
                        if (_nextShot == 3) { race.SetPaused(true); _pausedAt = t; }
                        if (_nextShot == 4) { UnityEngine.Object.FindAnyObjectByType<RaceCamera>().ToggleMode(); race.ToggleSpeed(); }
                    }
                    if (race.Phase == RacePhase.Finished)
                    {
                        Log.AppendLine($"race {_race} finished: raceTime={race.RaceTime:0.0} done={race.FinishOrder.Count}/{race.Marbles.Count}");
                        Log.AppendLine("  order " + Order(race));
                        _mark = t;
                        _step++;
                    }
                    else if (rt > 200f) { Log.AppendLine("TIMEOUT"); Finish(); }
                    break;
                case 5:
                case 8:
                    if (t - _mark < 2.6f) return;
                    Shot(_race == 1 ? "05_results" : "07_results_rematch");
                    if (_race == 1)
                    {
                        _firstOrder = Order(race);
                        UnityEngine.Object.FindAnyObjectByType<RaceCamera>().ToggleMode();
                        if (race.Speed > 1.5f) race.ToggleSpeed();
                        UnityEngine.Object.FindAnyObjectByType<ResultsPanel>().Hide();
                        Log.AppendLine($"replay start: {race.StartReplay()}");
                        _race = 2;
                        _mark = t;
                        _step = 6;
                    }
                    else
                    {
                        Log.AppendLine($"replay matches the race: {Order(race) == _firstOrder}");
                        UnityEngine.Object.FindAnyObjectByType<ResultsPanel>().Hide();
                        race.Abort();
                        _mark = t;
                        _step = 9;
                    }
                    break;
                case 6:
                    if (race.RaceTime < 6f) return;
                    Shot("06_replay_6s");
                    _step = 7; break;
                case 9:
                    if (t - _mark < 0.6f) return;
                    Shot("08_back_to_lobby");
                    Log.AppendLine($"after abort: phase={race.Phase} timeScale={Time.timeScale}");
                    Finish();
                    break;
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
            File.WriteAllText(Path.Combine(dir, "p4_log.txt"), Log.ToString());
            Debug.Log("PHASE4 PLAYTEST\n" + Log);
            SessionState.EraseString(KeyOut);
            EditorApplication.update -= Tick;
            if (Camera.main) Camera.main.targetTexture = null;
            Reset();
            File.WriteAllText(Path.Combine(dir, "p4_done.txt"), "done");
            if (Application.isBatchMode) EditorApplication.Exit(0);
            else EditorApplication.ExitPlaymode();
        }
    }
}
