using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarbleRace.Data
{
    /// <summary>Built-in marble icons. Each is a white shape on transparent; the marble tints it.</summary>
    [CreateAssetMenu(menuName = "MarbleRace/Marble Icon Library", fileName = "MarbleIconLibrary")]
    public class MarbleIconLibrary : ScriptableObject
    {
        [Serializable]
        public class Icon
        {
            public string id;
            public string displayName;
            public Texture2D texture;
        }

        public List<Icon> icons = new List<Icon>();
        [Tooltip("Digits 0-9 side by side, white on transparent. Used for number faces.")]
        public Texture2D digitAtlas;

        public Texture2D Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var icon = icons.Find(i => i.id == id);
            return icon?.texture;
        }
    }
}
