using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarbleRace.Data
{
    public enum MarbleFaceKind
    {
        Number = 0,   // no picture: the number is drawn on the marble
        Photo = 1,    // a picture the player imported
        Icon = 2,     // one of the built-in icons
    }

    /// <summary>One marble's customisation. Plain data, saved as JSON.</summary>
    [Serializable]
    public class MarbleData
    {
        public string id;
        public string name;
        public int number;
        public string colorHex = "#FFFFFF";
        public MarbleFaceKind face = MarbleFaceKind.Number;
        public string iconId;      // when face == Icon
        public string photoFile;   // when face == Photo, file name inside MarbleImageStore

        public Color Color
        {
            get => ColorUtility.TryParseHtmlString(colorHex, out var c) ? c : Color.white;
            set => colorHex = "#" + ColorUtility.ToHtmlStringRGB(value);
        }

        public static MarbleData Create(string name, int number, Color color)
            => new MarbleData { id = Guid.NewGuid().ToString("N"), name = name, number = number, Color = color };
    }

    /// <summary>The player's marble list (2–50 marbles).</summary>
    [Serializable]
    public class MarbleRoster
    {
        public const int MinMarbles = 2;
        public const int MaxMarbles = 50;
        public const int MaxNumber = 99;

        public int version = 1;
        public List<MarbleData> marbles = new List<MarbleData>();

        public int Count => marbles.Count;
        public bool CanAdd => marbles.Count < MaxMarbles;
        public bool CanRemove => marbles.Count > MinMarbles;

        public MarbleData Add(string name = null, Color? color = null)
        {
            if (!CanAdd) return null;
            int n = NextFreeNumber();
            var m = MarbleData.Create(string.IsNullOrWhiteSpace(name) ? $"Bilye {n}" : name.Trim(), n,
                color ?? MarblePalette.Get(marbles.Count));
            marbles.Add(m);
            return m;
        }

        public bool Remove(string id)
        {
            if (!CanRemove) return false;
            return marbles.RemoveAll(m => m.id == id) > 0;
        }

        public MarbleData Find(string id) => marbles.Find(m => m.id == id);

        public int NextFreeNumber()
        {
            for (int n = 1; n <= MaxNumber; n++)
                if (!marbles.Exists(m => m.number == n)) return n;
            return MaxNumber;
        }

        /// <summary>Repairs data loaded from disk: ids, names, numbers in 1..99 and unique, count within limits.</summary>
        public void Validate()
        {
            marbles ??= new List<MarbleData>();
            marbles.RemoveAll(m => m == null);
            if (marbles.Count > MaxMarbles) marbles.RemoveRange(MaxMarbles, marbles.Count - MaxMarbles);

            var used = new HashSet<int>();
            foreach (var m in marbles)
            {
                if (string.IsNullOrEmpty(m.id)) m.id = Guid.NewGuid().ToString("N");
                if (m.number < 1 || m.number > MaxNumber || used.Contains(m.number)) m.number = 0;
                else used.Add(m.number);
            }
            foreach (var m in marbles)
            {
                if (m.number == 0)
                {
                    int n = 1;
                    while (used.Contains(n)) n++;
                    m.number = n;
                    used.Add(n);
                }
                if (string.IsNullOrWhiteSpace(m.name)) m.name = $"Bilye {m.number}";
                if (m.name.Length > 16) m.name = m.name.Substring(0, 16);
            }
            while (marbles.Count < MinMarbles) Add();
        }
    }

    /// <summary>Default colours, chosen to stay distinguishable side by side.</summary>
    public static class MarblePalette
    {
        static readonly string[] Hex =
        {
            "#E83B3B", "#F5A623", "#F7D417", "#4CC94C", "#2EB8D9", "#3366F0", "#9452E6", "#F06EB4",
            "#F2F2F2", "#2B2B30", "#8B5A2B", "#1F9E89", "#B8E05C", "#FF7F50", "#7FA8FF", "#C21E56",
        };

        public static Color Get(int index)
        {
            ColorUtility.TryParseHtmlString(Hex[index % Hex.Length], out var c);
            if (index >= Hex.Length)
            {
                // later laps around the palette get a lighter / darker shade so they stay distinct
                Color.RGBToHSV(c, out var h, out var s, out var v);
                int lap = index / Hex.Length;
                v = Mathf.Clamp01(v * (lap % 2 == 1 ? 0.7f : 1.15f));
                s = Mathf.Clamp01(s * (lap % 2 == 1 ? 1f : 0.75f));
                c = Color.HSVToRGB(h, s, v);
            }
            return c;
        }

        public static int Count => Hex.Length;
    }
}
