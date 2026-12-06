using MarbleRace.Core;
using MarbleRace.Marbles;
using UnityEngine;

namespace MarbleRace.Track
{
    /// <summary>
    /// Pinball bumper: on top of its very bouncy material it adds a kick away from its centre with a
    /// random angle deviation, and its visual pops.
    /// </summary>
    public class Bumper : MonoBehaviour
    {
        [SerializeField] float kick = 2.2f;
        [SerializeField] float angleJitterDeg = 9f;
        [SerializeField] Transform visual;
        [SerializeField] float popScale = 1.18f;
        [Tooltip("Speed cap right after a hit, so a marble can't be launched off the track.")]
        [SerializeField] float maxSpeed = 6.5f;

        Vector3 _visualScale = Vector3.one;
        float _pop;

        void Awake()
        {
            if (visual) _visualScale = visual.localScale;
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            var rb = c.rigidbody;
            if (!rb || !rb.TryGetComponent<Marble>(out var marble)) return;
            Vector2 dir = ((Vector2)rb.position - (Vector2)transform.position).normalized;
            dir = RaceRandom.Rotate(dir, RaceRandom.Signed(angleJitterDeg));
            float k = kick * (1f + RaceRandom.Signed(0.15f));
            // the bounce is already solved here; add the kick and cap the result
            rb.linearVelocity = Vector2.ClampMagnitude(rb.linearVelocity + dir * k, maxSpeed);
            _pop = 1f;
        }

        void Update()
        {
            if (!visual || _pop <= 0f) return;
            _pop = Mathf.Max(0f, _pop - Time.deltaTime * 6f);
            float s = Mathf.Lerp(1f, popScale, _pop * _pop);
            visual.localScale = _visualScale * s;
        }
    }
}
