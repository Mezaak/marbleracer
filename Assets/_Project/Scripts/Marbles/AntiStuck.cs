using MarbleRace.Core;
using MarbleRace.Data;
using UnityEngine;

namespace MarbleRace.Marbles
{
    /// <summary>
    /// Watches a racing marble's progress. If it barely moved during one check interval
    /// (stopped, wedged, or rocking in place), it gets a rescue kick that grows each time in a row.
    /// </summary>
    [RequireComponent(typeof(Marble))]
    public class AntiStuck : MonoBehaviour
    {
        [SerializeField] ChaosSettings settings;

        public int RescueCount { get; private set; }

        Marble _marble;
        Vector2 _anchor;
        float _timer;
        int _streak;
        float _lastSide = 1f;

        ChaosSettings S => settings ? settings : ChaosSettings.Fallback;

        void Awake()
        {
            _marble = GetComponent<Marble>();
            _marble.Released += _ => ResetWatch();
        }

        void ResetWatch()
        {
            _anchor = _marble.Body.position;
            _timer = 0f;
            _streak = 0;
        }

        void FixedUpdate()
        {
            if (!_marble.IsRacing) return;

            _timer += Time.fixedDeltaTime;
            if (_timer < S.stuckCheckInterval) return;
            _timer = 0f;

            Vector2 pos = _marble.Body.position;
            if ((pos - _anchor).sqrMagnitude < S.stuckDistance * S.stuckDistance)
                Rescue();
            else
                _streak = 0;
            _anchor = pos;
        }

        void Rescue()
        {
            var body = _marble.Body;
            // first kick picks a random side; if still stuck, alternate so a valley can be left either way
            float side = _streak == 0 ? (RaceRandom.Chance(0.5f) ? -1f : 1f) : -_lastSide;
            _lastSide = side;
            Vector2 dir = new Vector2(side * RaceRandom.Range(0.35f, 1f), RaceRandom.Range(0.6f, 1f)).normalized;
            float power = S.rescueImpulse * Mathf.Pow(S.rescueEscalation, Mathf.Min(_streak, S.maxEscalationSteps));
            body.WakeUp();
            body.AddForce(dir * power * body.mass, ForceMode2D.Impulse);
            _streak++;
            RescueCount++;
        }
    }
}
