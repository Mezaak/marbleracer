using System.Collections.Generic;
using MarbleRace.Core;
using MarbleRace.Marbles;
using UnityEngine;

namespace MarbleRace.Track
{
    /// <summary>
    /// Start hopper: marbles are packed into its box in a random order, held by the gate,
    /// and fall onto the track when the gate opens.
    /// </summary>
    public class SpawnArea : MonoBehaviour
    {
        [Tooltip("Inner size of the hopper (local units). The box is centred on this transform.")]
        [SerializeField] Vector2 size = new Vector2(1.7f, 2.4f);
        [SerializeField] Collider2D gate;
        [SerializeField] Renderer gateVisual;

        /// <summary>Inner size in world units (follows the piece's scale in the builder).</summary>
        public Vector2 Size => new Vector2(size.x * Mathf.Abs(transform.lossyScale.x), size.y * Mathf.Abs(transform.lossyScale.y));
        public Vector2 Center => transform.position;

        /// <summary>How many marbles of this radius fit (hex packing).</summary>
        public int Capacity(float radius)
        {
            float d = radius * 2f * 1.06f;
            var sz = Size;
            int cols = Mathf.Max(1, Mathf.FloorToInt(sz.x / d));
            int rows = Mathf.Max(1, Mathf.FloorToInt((sz.y - d) / (d * 0.87f)) + 1);
            return cols * rows - rows / 2;
        }

        public void CloseGate() => SetGate(true);
        public void OpenGate() => SetGate(false);

        void SetGate(bool closed)
        {
            if (gate) gate.enabled = closed;
            if (gateVisual) gateVisual.enabled = closed;
        }

        /// <summary>Shuffles the marbles with the race RNG and packs them from the bottom up.</summary>
        public void Arrange(IList<Marble> marbles)
        {
            if (marbles.Count == 0) return;
            var order = new List<Marble>(marbles);
            RaceRandom.Shuffle(order);

            float r = order[0].Radius;
            float d = r * 2f * 1.06f;
            var sz = Size;
            int cols = Mathf.Max(1, Mathf.FloorToInt(sz.x / d));
            if (order.Count > Capacity(r))
                Debug.LogWarning($"[SpawnArea] {order.Count} marbles but room for {Capacity(r)}; extra rows stack above the hopper.");

            Vector2 bottomLeft = Center - sz * 0.5f;
            int i = 0, row = 0;
            while (i < order.Count)
            {
                bool odd = row % 2 == 1;
                int inRow = odd ? cols - 1 : cols;
                if (inRow < 1) inRow = 1;
                float rowWidth = (inRow - 1) * d;
                float x0 = Center.x - rowWidth * 0.5f;
                float y = bottomLeft.y + r + 0.02f + row * d * 0.87f;
                for (int c = 0; c < inRow && i < order.Count; c++, i++)
                {
                    // tiny random offset so stacks never sit perfectly balanced
                    var p = new Vector2(x0 + c * d + RaceRandom.Signed(0.01f), y);
                    order[i].ResetToWaiting(p);
                }
                row++;
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(transform.position, (Vector3)Size);
        }
    }
}
