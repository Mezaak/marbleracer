using MarbleRace.Data;
using UnityEngine;

namespace MarbleRace.Track
{
    /// <summary>Pieces with their own behaviour react when the piece is placed, flipped or scaled.</summary>
    public interface IPieceConfigurable
    {
        void OnPieceConfigured(TrackPiece piece);
    }

    /// <summary>
    /// A placeable track part. Entry/exit are the ends of its rolling surface in local 2D space,
    /// used to snap pieces together. LocalBounds is the visual box used for picking in the builder.
    /// </summary>
    [DisallowMultipleComponent]
    public class TrackPiece : MonoBehaviour
    {
        [SerializeField] string pieceId;
        [SerializeField] Vector2 entryPoint;
        [SerializeField] Vector2 exitPoint;
        [SerializeField] bool hasEndpoints;
        [SerializeField] Bounds localBounds = new Bounds(Vector3.zero, Vector3.one);

        public string PieceId { get => pieceId; set => pieceId = value; }
        public Vector2 EntryPoint { get => entryPoint; set { entryPoint = value; hasEndpoints = true; } }
        public Vector2 ExitPoint { get => exitPoint; set { exitPoint = value; hasEndpoints = true; } }
        public bool HasEndpoints { get => hasEndpoints; set => hasEndpoints = value; }
        public Bounds LocalBounds { get => localBounds; set => localBounds = value; }

        public Vector2 WorldEntry => transform.TransformPoint(entryPoint);
        public Vector2 WorldExit => transform.TransformPoint(exitPoint);

        // --- placement state (what TrackData stores) ---
        public TrackPieceDefinition Definition { get; private set; }
        public Vector2 Scale { get; private set; } = Vector2.one;
        public bool Flipped { get; private set; }
        /// <summary>For Reverse-flip pieces: behaviour runs the other way.</summary>
        public bool Reversed => Flipped && Definition != null && Definition.flipMode == PieceFlipMode.Reverse;
        public float Rotation => transform.eulerAngles.z;

        public void Init(TrackPieceDefinition def) => Definition = def;

        public void Place(Vector2 position, float rotationDeg, Vector2 scale, bool flipped)
        {
            if (Definition != null)
            {
                float min = Definition.minScale, max = Definition.maxScale;
                scale = new Vector2(Mathf.Clamp(scale.x, min, max), Mathf.Clamp(Definition.freeAspect ? scale.y : scale.x, min, max));
                if (Definition.flipMode == PieceFlipMode.None) flipped = false;
            }
            Scale = scale;
            Flipped = flipped;
            bool mirror = flipped && (Definition == null || Definition.flipMode == PieceFlipMode.Mirror);
            transform.SetPositionAndRotation(new Vector3(position.x, position.y, 0f), Quaternion.Euler(0f, 0f, rotationDeg));
            float depth = Definition != null && Definition.freeAspect ? 1f : scale.x;
            transform.localScale = new Vector3(mirror ? -scale.x : scale.x, scale.y, depth);
            foreach (var c in GetComponentsInChildren<IPieceConfigurable>(true)) c.OnPieceConfigured(this);
        }

        public PieceData ToData() => new PieceData
        {
            def = Definition != null ? Definition.id : pieceId,
            x = Round(transform.position.x), y = Round(transform.position.y), rot = Round(Mathf.DeltaAngle(0f, Rotation)),
            sx = Round(Scale.x), sy = Round(Scale.y), flip = Flipped,
        };

        static float Round(float v) => Mathf.Round(v * 1000f) / 1000f;

        /// <summary>True if the world point is inside this piece's (rotated, scaled) visual box.</summary>
        public bool Contains(Vector2 world, float padding = 0.08f)
        {
            Vector3 local = transform.InverseTransformPoint(new Vector3(world.x, world.y, 0f));
            var b = localBounds;
            float sx = Mathf.Max(Mathf.Abs(transform.lossyScale.x), 1e-3f), sy = Mathf.Max(Mathf.Abs(transform.lossyScale.y), 1e-3f);
            return Mathf.Abs(local.x - b.center.x) <= b.extents.x + padding / sx &&
                   Mathf.Abs(local.y - b.center.y) <= b.extents.y + padding / sy;
        }

        public float PickArea => localBounds.size.x * localBounds.size.y * Mathf.Abs(transform.lossyScale.x * transform.lossyScale.y);

        /// <summary>The piece's visual box corners in world space (for the selection outline).</summary>
        public Vector3[] WorldCorners()
        {
            var b = localBounds;
            var c = new Vector3[4];
            c[0] = transform.TransformPoint(new Vector3(b.min.x, b.min.y, 0));
            c[1] = transform.TransformPoint(new Vector3(b.max.x, b.min.y, 0));
            c[2] = transform.TransformPoint(new Vector3(b.max.x, b.max.y, 0));
            c[3] = transform.TransformPoint(new Vector3(b.min.x, b.max.y, 0));
            return c;
        }

        void OnDrawGizmosSelected()
        {
            if (!hasEndpoints) return;
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(WorldEntry, 0.06f);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(WorldExit, 0.06f);
        }
    }
}
