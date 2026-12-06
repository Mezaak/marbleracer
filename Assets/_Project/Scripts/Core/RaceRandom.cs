using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarbleRace.Core
{
    /// <summary>Anything whose start state should be shuffled at the start of every race
    /// (spinner start angle, gate timing offset, ...).</summary>
    public interface IRaceRandomizable
    {
        void OnRaceRandomize();
    }

    /// <summary>
    /// Single source of randomness for a race. Every race gets a fresh seed so results differ,
    /// but a race can be replayed by passing its seed back in.
    /// </summary>
    public static class RaceRandom
    {
        static System.Random _rng = new System.Random();

        public static int Seed { get; private set; }
        public static event Action<int> Seeded;

        /// <summary>Starts a new race. Pass a seed to replay a previous race.</summary>
        public static int BeginRace(int? seed = null)
        {
            Seed = seed ?? (Environment.TickCount ^ Guid.NewGuid().GetHashCode());
            _rng = new System.Random(Seed);
            Seeded?.Invoke(Seed);
            return Seed;
        }

        public static float Value => (float)_rng.NextDouble();
        public static float Range(float min, float max) => min + (max - min) * Value;
        public static int Range(int min, int maxExclusive) => _rng.Next(min, maxExclusive);
        public static float Signed(float magnitude) => Range(-magnitude, magnitude);
        public static bool Chance(float p) => Value < p;

        public static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        public static void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>Calls OnRaceRandomize on every active IRaceRandomizable in the loaded scenes.</summary>
        public static void RandomizeScene()
        {
            // Sorted by position so a replayed seed hands out the same numbers to the same objects.
            var list = new List<MonoBehaviour>();
            foreach (var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>())
                if (mb is IRaceRandomizable) list.Add(mb);
            list.Sort(CompareByPosition);
            foreach (var mb in list) ((IRaceRandomizable)mb).OnRaceRandomize();
        }

        public static int CompareByPosition(Component a, Component b)
        {
            Vector3 pa = a.transform.position, pb = b.transform.position;
            int c = pb.y.CompareTo(pa.y);
            if (c != 0) return c;
            c = pa.x.CompareTo(pb.x);
            return c != 0 ? c : string.CompareOrdinal(a.name, b.name);
        }
    }
}
