using System.Collections.Generic;
using UnityEngine;

namespace MarbleRace.Scenery
{
    /// <summary>All themes, in the order the editor cycles through them. "" = studio (no scenery).</summary>
    [CreateAssetMenu(menuName = "MarbleRace/Theme Library")]
    public class ThemeLibrary : ScriptableObject
    {
        public List<TrackTheme> themes = new List<TrackTheme>();
        public const string StudioName = "Stüdyo";

        public TrackTheme Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var t in themes) if (t && t.id == id) return t;
            return null;
        }

        public string DisplayName(string id) => Get(id)?.displayName ?? StudioName;

        /// <summary>studio → theme 1 → … → last → studio.</summary>
        public string NextId(string id)
        {
            int i = themes.FindIndex(t => t && t.id == id);
            if (i + 1 >= themes.Count) return "";
            return themes[i + 1].id;
        }
    }
}
