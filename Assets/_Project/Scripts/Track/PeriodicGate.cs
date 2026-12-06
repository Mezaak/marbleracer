using MarbleRace.Core;
using UnityEngine;

namespace MarbleRace.Track
{
    /// <summary>
    /// A bar that blocks the track, lifts open, and drops shut again on a timer.
    /// Every race starts at a random point of the cycle. A reversed (flipped) gate starts open.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PeriodicGate : MonoBehaviour, IRaceRandomizable, IRaceResettable, IPieceConfigurable
    {
        [SerializeField] float closedTime = 1.6f;
        [SerializeField] float openTime = 1.4f;
        [SerializeField] float moveTime = 0.25f;
        [Tooltip("How far the bar lifts, in piece units.")]
        [SerializeField] float lift = 0.9f;
        [Range(0f, 0.4f)] [SerializeField] float timingJitter = 0.15f;

        Rigidbody2D _rb;
        Vector3 _restLocal;
        float _t, _offset, _closed, _open;
        bool _startOpen;

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _restLocal = transform.localPosition;
            _closed = closedTime;
            _open = openTime;
        }

        public void OnPieceConfigured(TrackPiece piece) => _startOpen = piece.Reversed;

        float Cycle => _closed + _open + 2f * moveTime;

        public void OnRaceRandomize()
        {
            if (!_rb) Awake();
            _closed = closedTime * (1f + RaceRandom.Signed(timingJitter));
            _open = openTime * (1f + RaceRandom.Signed(timingJitter));
            _offset = RaceRandom.Range(0f, Cycle) + (_startOpen ? _closed + moveTime : 0f);
            _t = 0f;
            _rb.position = Target(Openness(_offset));
            transform.position = _rb.position;
        }

        /// <summary>0 = shut, 1 = fully open.</summary>
        float Openness(float t)
        {
            t = Mathf.Repeat(t, Cycle);
            if (t < _closed) return 0f;
            t -= _closed;
            if (t < moveTime) return Mathf.SmoothStep(0f, 1f, t / moveTime);
            t -= moveTime;
            if (t < _open) return 1f;
            t -= _open;
            return Mathf.SmoothStep(1f, 0f, t / moveTime);
        }

        Vector2 Target(float openness)
        {
            var local = _restLocal + Vector3.up * (lift * openness);
            var parent = transform.parent;
            return parent ? (Vector2)parent.TransformPoint(local) : (Vector2)local;
        }

        void FixedUpdate()
        {
            if (!RaceSimulation.Running) return;
            _t += Time.fixedDeltaTime;
            _rb.MovePosition(Target(Openness(_t + _offset)));
        }

        public void ResetForEdit()
        {
            if (!_rb) return;
            transform.localPosition = _restLocal;
            _rb.position = transform.position;
        }
    }
}
