using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarbleRace.Core
{
    /// <summary>Moving pieces put themselves back in their editor pose when a test/race stops.</summary>
    public interface IRaceResettable
    {
        void ResetForEdit();
    }

    /// <summary>
    /// Global "is a race running" switch. Moving pieces (spinners, gates, platforms) only move while
    /// it is on, so the track stays still and editable otherwise.
    /// </summary>
    public static class RaceSimulation
    {
        public static bool Running { get; private set; }
        public static event Action<bool> RunningChanged;

        public static void Start()
        {
            if (Running) return;
            Running = true;
            RunningChanged?.Invoke(true);
        }

        public static void Stop()
        {
            if (!Running) return;
            Running = false;
            var list = new List<IRaceResettable>();
            foreach (var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>())
                if (mb is IRaceResettable r) list.Add(r);
            foreach (var r in list) r.ResetForEdit();
            RunningChanged?.Invoke(false);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()   // domain reload is off in this project
        {
            Running = false;
            RunningChanged = null;
        }
    }
}
