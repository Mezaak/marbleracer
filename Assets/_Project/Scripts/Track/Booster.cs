using MarbleRace.Core;
using UnityEngine;

namespace MarbleRace.Track
{
    /// <summary>
    /// Boost zone on an AreaEffector2D: pushes marbles along the piece (local +X for a speed strip,
    /// local +Y for a fan). The push strength changes a little every race; AreaEffector2D's own
    /// force variation adds per-step noise. Flipping the piece reverses the push.
    /// </summary>
    [RequireComponent(typeof(AreaEffector2D))]
    public class Booster : MonoBehaviour, IRaceRandomizable, IPieceConfigurable
    {
        public enum Axis { LocalX, LocalY }

        [SerializeField] Axis pushAxis = Axis.LocalX;
        [SerializeField] float force = 18f;
        [Range(0f, 0.5f)] [SerializeField] float raceVariation = 0.15f;
        [Tooltip("Optional arrows/streaks that are mirrored when the piece is reversed.")]
        [SerializeField] Transform directionVisual;
        [Tooltip("Optional fan blades spun while a race runs.")]
        [SerializeField] Transform spinVisual;
        [SerializeField] float spinDegPerSec = 720f;

        AreaEffector2D _fx;
        bool _reversed;

        void Awake()
        {
            _fx = GetComponent<AreaEffector2D>();
            _fx.useGlobalAngle = false;
            Apply(force);
        }

        public void OnPieceConfigured(TrackPiece piece)
        {
            _reversed = piece.Reversed && pushAxis == Axis.LocalX;
            if (!_fx) _fx = GetComponent<AreaEffector2D>();
            Apply(force);
            if (directionVisual)
            {
                var s = directionVisual.localScale;
                directionVisual.localScale = new Vector3(Mathf.Abs(s.x) * (_reversed ? -1f : 1f), s.y, s.z);
            }
        }

        public void OnRaceRandomize() => Apply(force * (1f + RaceRandom.Signed(raceVariation)));

        void Apply(float f)
        {
            if (!_fx) return;
            float angle = pushAxis == Axis.LocalY ? 90f : (_reversed ? 180f : 0f);
            // a mirrored piece (negative X scale) flips its local frame; keep the push pointing the intended way
            if (pushAxis == Axis.LocalX && transform.lossyScale.x < 0f) angle = 180f - angle;
            _fx.forceAngle = angle;
            _fx.forceMagnitude = f;
            _fx.forceVariation = f * 0.2f;
        }

        void Update()
        {
            if (spinVisual && RaceSimulation.Running)
                spinVisual.Rotate(0f, spinDegPerSec * Time.deltaTime, 0f, Space.Self);
        }
    }
}
