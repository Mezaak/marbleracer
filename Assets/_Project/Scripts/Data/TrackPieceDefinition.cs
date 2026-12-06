using UnityEngine;

namespace MarbleRace.Data
{
    /// <summary>What the builder can place: one entry per prefab.</summary>
    [CreateAssetMenu(menuName = "MarbleRace/Track Piece Definition", fileName = "TPD_")]
    public class TrackPieceDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public PieceCategory category;
        public GameObject prefab;
        public Texture2D icon;
        public PieceFlipMode flipMode = PieceFlipMode.Mirror;
        [Tooltip("Width and height scale separately (walls, start area).")]
        public bool freeAspect;
        public float minScale = 0.5f;
        public float maxScale = 3f;
        [Tooltip("Only one per track (start area, finish line).")]
        public bool unique;
    }
}
