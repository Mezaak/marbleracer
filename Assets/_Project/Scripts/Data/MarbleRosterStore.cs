using System;
using System.IO;
using UnityEngine;

namespace MarbleRace.Data
{
    /// <summary>Loads and saves the marble roster as JSON in Application.persistentDataPath.</summary>
    public static class MarbleRosterStore
    {
        public const string FileName = "marbles.json";
        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>Loads the saved roster, or builds the default one on first launch / unreadable file.</summary>
        public static MarbleRoster Load(MarbleDefaults defaults = null)
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var roster = JsonUtility.FromJson<MarbleRoster>(File.ReadAllText(FilePath));
                    if (roster != null)
                    {
                        roster.Validate();
                        return roster;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MarbleRosterStore] Could not read {FilePath}: {e.Message}. Using defaults.");
            }
            return CreateDefault(defaults);
        }

        public static void Save(MarbleRoster roster)
        {
            roster.Validate();
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(roster, true));
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(tmp, FilePath);   // write-then-move so a crash never leaves half a file
        }

        public static MarbleRoster CreateDefault(MarbleDefaults defaults = null)
        {
            var roster = new MarbleRoster();
            if (defaults != null && defaults.marbles.Count > 0)
            {
                foreach (var d in defaults.marbles)
                {
                    var m = roster.Add(d.name, d.color);
                    if (m == null) break;
                    if (!string.IsNullOrEmpty(d.iconId)) { m.face = MarbleFaceKind.Icon; m.iconId = d.iconId; }
                }
            }
            else
            {
                for (int i = 0; i < 8; i++) roster.Add();
            }
            roster.Validate();
            return roster;
        }
    }
}
