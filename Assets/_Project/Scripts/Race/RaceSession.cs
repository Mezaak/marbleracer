using MarbleRace.Data;
using UnityEngine;

namespace MarbleRace.Race
{
    /// <summary>Carries the chosen track between the editor and race scenes.</summary>
    public static class RaceSession
    {
        public const string RaceScene = "Race";
        public const string EditorScene = "TrackBuilder";

        /// <summary>Track to race (or to reopen in the editor). Null = let the player pick.</summary>
        public static TrackData Track;
        /// <summary>Saved file of that track, if any (so the editor reopens the same file).</summary>
        public static string TrackPath;
        /// <summary>The track came from the editor and may have unsaved changes.</summary>
        public static bool FromEditor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Track = null;
            TrackPath = null;
            FromEditor = false;
        }
    }
}
