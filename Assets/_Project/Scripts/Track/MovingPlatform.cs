using MarbleRace.Core;
using UnityEngine;

namespace MarbleRace.Track
{
    /// <summary>
    /// Kinematic body that slides back and forth along its piece's X axis (sine motion).
    /// Each race starts at a random phase and with a slightly random period.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class MovingPlatform : MonoBehaviour, IRaceRandomizable, IRaceResettable, IPieceConfigurable
    {
        [Tooltip("Travel either side of the rest position, in piece units.")]
        [SerializeField] float amplitude = 0.8f;
        [SerializeField] float period = 3f;
        [Range(0f, 0.4f)] [SerializeField] float periodJitter = 0.15f;
        [SerializeField] bool vertical;

        Rigidbody2D _rb;
        Vector3 _restLocal;
        float _phase, _period, _t;
        int _dir = 1;

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _restLocal = transform.localPosition;
            _period = period;
        }

        public void OnPieceConfigured(TrackPiece piece) => _dir = piece.Reversed ? -1 : 1;

        public void OnRaceRandomize()
        {
            if (!_rb) Awake();
            _phase = RaceRandom.Range(0f, Mathf.PI * 2f);
            _period = period * (1f + RaceRandom.Signed(periodJitter));
            _t = 0f;
            _rb.position = Target(0f);
            transform.position = _rb.position;
        }

        Vector2 Target(float t)
        {
            var parent = transform.parent;
            Vector3 axis = vertical ? Vector3.up : Vector3.right;
            Vector3 local = _restLocal + axis * (amplitude * _dir * Mathf.Sin(_phase + t * Mathf.PI * 2f / Mathf.Max(0.2f, _period)));
            return parent ? (Vector2)parent.TransformPoint(local) : (Vector2)local;
        }

        void FixedUpdate()
        {
            if (!RaceSimulation.Running) return;
            _t += Time.fixedDeltaTime;
            _rb.MovePosition(Target(_t));
        }

        public void ResetForEdit()
        {
            if (!_rb) return;
            transform.localPosition = _restLocal;
            _rb.position = transform.position;
            _rb.linearVelocity = Vector2.zero;
        }
    }
}
