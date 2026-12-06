using System.Collections.Generic;
using MarbleRace.Track;
using UnityEngine;

namespace MarbleRace.Race
{
    /// <summary>
    /// How far every point of the course is from the finish line, measured through open space
    /// (a grid flood fill around the static track). Works for any track layout, so the live
    /// leaderboard needs no hand-made path. Moving parts are ignored (they never block for long).
    /// </summary>
    public class ProgressField
    {
        readonly float _cell;
        readonly Vector2 _origin;
        readonly int _w, _h;
        readonly float[] _dist;

        public float MaxDistance { get; private set; }

        ProgressField(Vector2 origin, int w, int h, float cell)
        {
            _origin = origin; _w = w; _h = h; _cell = cell;
            _dist = new float[w * h];
        }

        public static ProgressField Build(Transform trackRoot, float marbleRadius, int trackLayerMask, float cell = 0.12f)
        {
            Physics2D.SyncTransforms();
            var b = TrackBuilder.WorldBounds(trackRoot);
            b.Expand(new Vector3(2f, 2f, 0f));
            int w = Mathf.Clamp(Mathf.CeilToInt(b.size.x / cell), 1, 600);
            int h = Mathf.Clamp(Mathf.CeilToInt(b.size.y / cell), 1, 1500);
            var f = new ProgressField(new Vector2(b.min.x, b.min.y), w, h, cell);

            // 1. which cells a marble can be in
            var blocked = new bool[w * h];
            var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = trackLayerMask };
            var hits = new List<Collider2D>(8);
            float probe = marbleRadius * 0.75f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                hits.Clear();
                Physics2D.OverlapCircle(f.Center(x, y), probe, filter, hits);
                foreach (var c in hits)
                    if (c.attachedRigidbody == null || c.attachedRigidbody.bodyType == RigidbodyType2D.Static) { blocked[y * w + x] = true; break; }
            }

            // 2. seed cells: inside a finish line trigger
            for (int i = 0; i < f._dist.Length; i++) f._dist[i] = float.PositiveInfinity;
            var heap = new MinHeap();
            foreach (var line in Object.FindObjectsByType<FinishLine>())
            {
                if (!line.isActiveAndEnabled || !line.transform.IsChildOf(trackRoot)) continue;
                var lb = line.GetComponent<Collider2D>().bounds;
                lb.Expand(new Vector3(cell, cell, 0));
                f.ToCell(lb.min, out int x0, out int y0);
                f.ToCell(lb.max, out int x1, out int y1);
                for (int y = Mathf.Max(0, y0); y <= Mathf.Min(h - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(w - 1, x1); x++)
                {
                    int i = y * w + x;
                    if (blocked[i]) continue;
                    f._dist[i] = 0f;
                    heap.Push(0f, i);
                }
            }

            // 3. Dijkstra over 8 neighbours
            float diag = cell * 1.41421f;
            while (heap.Count > 0)
            {
                heap.Pop(out float d, out int i);
                if (d > f._dist[i]) continue;
                int cx = i % w, cy = i / w;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = cx + dx, ny = cy + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int n = ny * w + nx;
                    if (blocked[n]) continue;
                    // no corner cutting between two blocked cells
                    if (dx != 0 && dy != 0 && (blocked[cy * w + nx] || blocked[ny * w + cx])) continue;
                    float nd = d + (dx != 0 && dy != 0 ? diag : cell);
                    if (nd < f._dist[n]) { f._dist[n] = nd; heap.Push(nd, n); }
                }
            }
            float max = 0f;
            foreach (var d in f._dist) if (!float.IsInfinity(d) && d > max) max = d;
            f.MaxDistance = max;
            return f;
        }

        Vector2 Center(int x, int y) => _origin + new Vector2((x + 0.5f) * _cell, (y + 0.5f) * _cell);

        void ToCell(Vector2 p, out int x, out int y)
        {
            x = Mathf.FloorToInt((p.x - _origin.x) / _cell);
            y = Mathf.FloorToInt((p.y - _origin.y) / _cell);
        }

        /// <summary>Distance to the finish through open space; +inf if the point is off the course.</summary>
        public float Distance(Vector2 p)
        {
            ToCell(p, out int x, out int y);
            float best = float.PositiveInfinity;
            // the marble's own cell can be blocked when it touches a wall: look a little around it
            for (int r = 0; r <= 3 && float.IsInfinity(best); r++)
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= _w || ny >= _h) continue;
                float d = _dist[ny * _w + nx];
                if (float.IsInfinity(d)) continue;
                d += Vector2.Distance(p, Center(nx, ny));
                if (d < best) best = d;
            }
            return best;
        }

        class MinHeap
        {
            readonly List<(float k, int v)> _a = new List<(float, int)>(1024);
            public int Count => _a.Count;

            public void Push(float k, int v)
            {
                _a.Add((k, v));
                int i = _a.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (_a[p].k <= _a[i].k) break;
                    (_a[p], _a[i]) = (_a[i], _a[p]);
                    i = p;
                }
            }

            public void Pop(out float k, out int v)
            {
                (k, v) = _a[0];
                int last = _a.Count - 1;
                _a[0] = _a[last];
                _a.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < _a.Count && _a[l].k < _a[m].k) m = l;
                    if (r < _a.Count && _a[r].k < _a[m].k) m = r;
                    if (m == i) break;
                    (_a[m], _a[i]) = (_a[i], _a[m]);
                    i = m;
                }
            }
        }
    }
}
