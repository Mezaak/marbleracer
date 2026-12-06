using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarbleRace.Data
{
    /// <summary>The roster a player gets on first launch.</summary>
    [CreateAssetMenu(menuName = "MarbleRace/Marble Defaults", fileName = "MarbleDefaults")]
    public class MarbleDefaults : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string name;
            public Color color = Color.white;
            [Tooltip("Optional built-in icon id. Empty = the number is shown.")]
            public string iconId;
        }

        public List<Entry> marbles = new List<Entry>();
    }
}
