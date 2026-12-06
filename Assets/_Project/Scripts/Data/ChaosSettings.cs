using UnityEngine;

namespace MarbleRace.Data
{
    /// <summary>Tuning for the unpredictability layer and the anti-stuck rescue.</summary>
    [CreateAssetMenu(menuName = "MarbleRace/Chaos Settings", fileName = "ChaosSettings")]
    public class ChaosSettings : ScriptableObject
    {
        [Header("Start")]
        [Tooltip("Max sideways velocity change (m/s) given to each marble when the race starts.")]
        public float launchImpulseMax = 0.12f;

        [Header("Collision jitter")]
        [Tooltip("Max random rotation of the outgoing velocity after an impact, in degrees.")]
        public float angleJitterDeg = 3f;
        [Tooltip("Max random change of the outgoing speed after an impact (0.03 = ±3%).")]
        [Range(0f, 0.2f)] public float speedJitter = 0.03f;
        [Tooltip("Impacts slower than this (m/s) are left alone, so rolling stays smooth.")]
        public float minImpactSpeed = 0.6f;
        [Tooltip("Minimum time between two jitters on the same marble.")]
        public float jitterCooldown = 0.08f;

        [Header("Anti-stuck")]
        [Tooltip("How often the marble's progress is checked (seconds).")]
        public float stuckCheckInterval = 1.25f;
        [Tooltip("If the marble moved less than this in one interval, it is stuck.")]
        public float stuckDistance = 0.12f;
        [Tooltip("First rescue kick (m/s).")]
        public float rescueImpulse = 0.9f;
        [Tooltip("Each rescue in a row is this much stronger.")]
        public float rescueEscalation = 1.5f;
        public int maxEscalationSteps = 4;

        static ChaosSettings _fallback;
        public static ChaosSettings Fallback => _fallback ? _fallback : (_fallback = CreateInstance<ChaosSettings>());
    }
}
