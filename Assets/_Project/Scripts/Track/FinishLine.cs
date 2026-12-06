using System;
using MarbleRace.Marbles;
using UnityEngine;

namespace MarbleRace.Track
{
    /// <summary>Trigger across the track. The first time a racing marble crosses it, it finishes.</summary>
    [RequireComponent(typeof(Collider2D))]
    public class FinishLine : MonoBehaviour
    {
        public static event Action<Marble> MarbleFinished;

        void Reset() => GetComponent<Collider2D>().isTrigger = true;

        void OnTriggerEnter2D(Collider2D other)
        {
            var rb = other.attachedRigidbody;
            if (!rb || !rb.TryGetComponent<Marble>(out var m) || !m.IsRacing) return;
            m.MarkFinished();
            MarbleFinished?.Invoke(m);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => MarbleFinished = null;
    }
}
