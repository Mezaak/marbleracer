using MarbleRace.Core;
using UnityEngine;

namespace MarbleRace.Track
{
    /// <summary>
    /// Motor-driven rotor (kinematic Rigidbody2D, so marbles can't stall it). Every race starts at a
    /// random angle with a slightly random speed. Flipping the piece reverses the spin.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Spinner : MonoBehaviour, IRaceRandomizable, IRaceResettable, IPieceConfigurable
    {
        [SerializeField] float degreesPerSecond = 110f;
        [Range(0f, 0.5f)] [SerializeField] float speedJitter = 0.12f;
        [SerializeField] bool randomStartAngle = true;

        Rigidbody2D _rb;
        float _restLocalAngle;
        float _speed;
        int _dir = -1;

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _restLocalAngle = transform.localEulerAngles.z;
            _speed = degreesPerSecond;
        }

        public void OnPieceConfigured(TrackPiece piece) => _dir = piece.Reversed ? 1 : -1;

        public void OnRaceRandomize()
        {
            if (!_rb) Awake();
            _speed = degreesPerSecond * (1f + RaceRandom.Signed(speedJitter));
            if (randomStartAngle)
            {
                transform.localRotation = Quaternion.Euler(0f, 0f, _restLocalAngle + RaceRandom.Range(0f, 360f));
                _rb.rotation = transform.eulerAngles.z;
            }
        }

        void FixedUpdate()
        {
            if (!RaceSimulation.Running) return;
            _rb.MoveRotation(_rb.rotation + _dir * _speed * Time.fixedDeltaTime);
        }

        public void ResetForEdit()
        {
            if (!_rb) return;
            transform.localRotation = Quaternion.Euler(0f, 0f, _restLocalAngle);
            _rb.rotation = transform.eulerAngles.z;
            _rb.angularVelocity = 0f;
        }
    }
}
