using MarbleRace.Core;
using MarbleRace.Data;
using UnityEngine;

namespace MarbleRace.Marbles
{
    /// <summary>
    /// Makes races unpredictable: a micro-impulse on release, and a small random bend of the
    /// outgoing velocity after real impacts (walls, bumpers, other marbles).
    /// </summary>
    [RequireComponent(typeof(Marble))]
    public class MarbleChaos : MonoBehaviour
    {
        [SerializeField] ChaosSettings settings;

        Marble _marble;
        float _lastJitterTime = -1f;

        ChaosSettings S => settings ? settings : ChaosSettings.Fallback;

        void Awake()
        {
            _marble = GetComponent<Marble>();
            _marble.Released += OnReleased;
        }

        void OnDestroy()
        {
            if (_marble) _marble.Released -= OnReleased;
        }

        void OnReleased(Marble m)
        {
            float dv = RaceRandom.Signed(S.launchImpulseMax);
            m.Body.AddForce(new Vector2(dv * m.Body.mass, 0f), ForceMode2D.Impulse);
            m.Body.AddTorque(RaceRandom.Signed(0.002f), ForceMode2D.Impulse);
        }

        void OnCollisionEnter2D(Collision2D collision)
        {
            if (!_marble.IsRacing) return;
            if (collision.relativeVelocity.magnitude < S.minImpactSpeed) return;
            if (Time.time - _lastJitterTime < S.jitterCooldown) return;
            _lastJitterTime = Time.time;
            Jitter(S.angleJitterDeg, S.speedJitter);
        }

        /// <summary>Bends the current velocity by up to ±angle degrees and scales it by up to ±speed.
        /// Public so bumpers can ask for a stronger kick.</summary>
        public void Jitter(float maxAngleDeg, float maxSpeedFraction)
        {
            var body = _marble.Body;
            Vector2 v = body.linearVelocity;
            if (v.sqrMagnitude < 1e-4f) return;
            v = RaceRandom.Rotate(v, RaceRandom.Signed(maxAngleDeg));
            v *= 1f + RaceRandom.Signed(maxSpeedFraction);
            body.linearVelocity = v;
        }
    }
}
