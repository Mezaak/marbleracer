using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MarbleRace.Data
{
    [Serializable]
    public class PieceData
    {
        public string def;      // TrackPieceDefinition.id
        public float x, y;
        public float rot;       // degrees around Z
        public float sx = 1f, sy = 1f;
        public bool flip;
    }

    /// <summary>A saved track. Plain data, stored as JSON.</summary>
    [Serializable]
    public class TrackData
    {
        public int version = 1;
        public string name = "Yeni Parkur";
        /// <summary>TrackTheme id ("" = studio).</summary>
        public string theme = "";
        public string updatedUtc;
        public List<PieceData> pieces = new List<PieceData>();

        public string ToJson(bool pretty = true) => JsonUtility.ToJson(this, pretty);
        public static TrackData FromJson(string json)
        {
            var t = JsonUtility.FromJson<TrackData>(json);
            if (t != null) t.pieces ??= new List<PieceData>();
            return t;
        }
    }

    public class TrackFileInfo
    {
        public string name;
        public string file;        // full path for player tracks, Resources path for built-in ones
        public bool builtIn;
        public DateTime updated;
    }

    /// <summary>
    /// Track files: player tracks in persistentDataPath/tracks/*.json (editable),
    /// built-in samples in Resources/Tracks (read-only; editing one saves a copy).
    /// </summary>
    public static class TrackStore
    {
        public static string Folder => Path.Combine(Application.persistentDataPath, "tracks");

        public static List<TrackFileInfo> List()
        {
            var list = new List<TrackFileInfo>();
            if (Directory.Exists(Folder))
            {
                foreach (var path in Directory.GetFiles(Folder, "*.json"))
                {
                    try
                    {
                        var t = TrackData.FromJson(File.ReadAllText(path));
                        if (t == null) continue;
                        list.Add(new TrackFileInfo { name = t.name, file = path, builtIn = false, updated = File.GetLastWriteTimeUtc(path) });
                    }
                    catch { /* skip unreadable file */ }
                }
            }
            list.Sort((a, b) => b.updated.CompareTo(a.updated));
            foreach (var ta in Resources.LoadAll<TextAsset>("Tracks"))
            {
                var t = TrackData.FromJson(ta.text);
                if (t != null) list.Add(new TrackFileInfo { name = t.name, file = "Tracks/" + ta.name, builtIn = true });
            }
            return list;
        }

        public static TrackData Load(TrackFileInfo info)
        {
            try
            {
                string json = info.builtIn ? Resources.Load<TextAsset>(info.file)?.text : File.ReadAllText(info.file);
                return json == null ? null : TrackData.FromJson(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[TrackStore] Could not load {info.file}: {e.Message}");
                return null;
            }
        }

        /// <summary>Saves under a file named after the track. Returns the full path.</summary>
        public static string Save(TrackData track, string previousPath = null)
        {
            Directory.CreateDirectory(Folder);
            if (string.IsNullOrWhiteSpace(track.name)) track.name = "Yeni Parkur";
            track.name = track.name.Trim();
            track.updatedUtc = DateTime.UtcNow.ToString("O");
            string path = Path.Combine(Folder, Slug(track.name) + ".json");
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, track.ToJson());
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            // renamed: remove the old file
            if (!string.IsNullOrEmpty(previousPath) && File.Exists(previousPath) &&
                !string.Equals(Path.GetFullPath(previousPath), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
                File.Delete(previousPath);
            return path;
        }

        public static bool Delete(TrackFileInfo info)
        {
            if (info.builtIn || !File.Exists(info.file)) return false;
            File.Delete(info.file);
            return true;
        }

        public static bool NameTaken(string name, string exceptPath = null)
        {
            string path = Path.Combine(Folder, Slug(name) + ".json");
            if (exceptPath != null && string.Equals(Path.GetFullPath(path), Path.GetFullPath(exceptPath), StringComparison.OrdinalIgnoreCase)) return false;
            return File.Exists(path);
        }

        /// <summary>File-safe name, Turkish letters folded to ASCII ("Çılgın Şelale" → "cilgin-selale").</summary>
        public static string Slug(string name)
        {
            var sb = new StringBuilder();
            foreach (char ch in name.Trim().Replace('İ', 'i').Replace('I', 'ı').ToLowerInvariant())
            {
                char c = ch switch { 'ç' => 'c', 'ğ' => 'g', 'ı' => 'i', 'i' => 'i', 'ö' => 'o', 'ş' => 's', 'ü' => 'u', _ => ch };
                if (c >= 'a' && c <= 'z' || c >= '0' && c <= '9') sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            }
            var s = sb.ToString().Trim('-');
            return s.Length == 0 ? "parkur" : (s.Length > 40 ? s.Substring(0, 40) : s);
        }
    }
}
