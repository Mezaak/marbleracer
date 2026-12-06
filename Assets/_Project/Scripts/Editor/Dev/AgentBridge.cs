using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MarbleRace.EditorTools
{
    /// <summary>
    /// Dev-only bridge so build/test steps can run inside the already-open Editor (a second Editor
    /// can't open the same project). Polls Temp/AgentBridge/cmd_*.txt. Each file is:
    ///   line 1: method  (only public static methods in the MarbleRace.EditorTools namespace, or "refresh")
    ///   next lines: -name value  arguments (read through EditorUtil.Arg)
    /// Writes Temp/AgentBridge/res_*.txt and a heartbeat. Never saves or discards a modified scene.
    /// </summary>
    [InitializeOnLoad]
    public static class AgentBridge
    {
        public static readonly string Dir = Path.GetFullPath("Temp/AgentBridge");
        public static readonly Dictionary<string, string> Args = new Dictionary<string, string>();
        public static bool Active => Args.Count > 0 || _running;

        static double _nextPoll;
        static bool _running;

        static AgentBridge()
        {
            Directory.CreateDirectory(Dir);
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 0.5;
            try { File.WriteAllText(Path.Combine(Dir, "heartbeat.txt"), DateTime.Now.ToString("O") + (EditorApplication.isCompiling ? " compiling" : "") + (EditorApplication.isPlaying ? " playing" : "")); }
            catch { /* ignore */ }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;

            foreach (var file in Directory.GetFiles(Dir, "cmd_*.txt"))
            {
                string id = Path.GetFileNameWithoutExtension(file).Substring(4);
                string[] lines;
                try { lines = File.ReadAllLines(file); File.Delete(file); }
                catch { continue; }
                Run(id, lines);
                break; // one per poll; a command may trigger a reload
            }
        }

        static void Run(string id, string[] lines)
        {
            string method = lines.Length > 0 ? lines[0].Trim() : "";
            Args.Clear();
            for (int i = 1; i < lines.Length; i++)
            {
                var l = lines[i].Trim();
                int sp = l.IndexOf(' ');
                if (l.StartsWith("-") && sp > 0) Args[l.Substring(0, sp)] = l.Substring(sp + 1).Trim();
                else if (l.StartsWith("-")) Args[l] = "";
            }

            var logs = new List<string>();
            Application.LogCallback cb = (msg, st, type) => logs.Add($"[{type}] {msg}" + (type == LogType.Exception || type == LogType.Error ? "\n" + st : ""));
            Application.logMessageReceived += cb;
            string status = "ok";
            try
            {
                _running = true;
                if (method == "refresh")
                {
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                }
                else
                {
                    int dot = method.LastIndexOf('.');
                    string typeName = method.Substring(0, dot), name = method.Substring(dot + 1);
                    if (!typeName.StartsWith("MarbleRace.EditorTools.")) throw new Exception("not allowed: " + method);
                    var type = typeof(AgentBridge).Assembly.GetType(typeName) ?? throw new Exception("type not found: " + typeName);
                    var mi = type.GetMethod(name, BindingFlags.Public | BindingFlags.Static) ?? throw new Exception("method not found: " + method);
                    mi.Invoke(null, null);
                }
            }
            catch (Exception e)
            {
                status = "error: " + (e.InnerException ?? e);
            }
            finally
            {
                _running = false;
                Application.logMessageReceived -= cb;
            }
            File.WriteAllText(Path.Combine(Dir, $"res_{id}.txt"), status + "\n" + string.Join("\n", logs));
        }

        /// <summary>Scene-replacing steps call this first so an unsaved user scene is never thrown away.</summary>
        public static void EnsureSceneSafe()
        {
            if (Application.isBatchMode) return;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty)
                    throw new Exception($"Scene '{EditorSceneManager.GetSceneAt(i).name}' has unsaved changes; not replacing it.");
        }
    }
}
