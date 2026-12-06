using System.Collections.Generic;
using UnityEngine;

namespace MarbleRace.EditorTools
{
    /// <summary>
    /// Bakes a 3D track model into 2D collider polylines: along the piece's length (root X),
    /// casts rays straight down on the channel's centre line (root Z = 0) and keeps the highest hit.
    /// Gaps (holes) split the result into separate segments.
    /// </summary>
    public static class ProfileBaker
    {
        public const float Step = 1f / 48f;
        public const float Tolerance = 0.003f;

        public static List<List<Vector2>> Bake(GameObject model)
        {
            var root = model.transform.parent ? model.transform.parent : model.transform;
            var tris = new List<Vector3>();
            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                if (!mesh) continue;
                var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var v = mesh.vertices;
                var t = mesh.triangles;
                for (int i = 0; i < t.Length; i++)
                {
                    var p = m.MultiplyPoint3x4(v[t[i]]);
                    tris.Add(p);
                    minX = Mathf.Min(minX, p.x);
                    maxX = Mathf.Max(maxX, p.x);
                }
            }

            var segments = new List<List<Vector2>>();
            List<Vector2> current = null;
            int n = Mathf.CeilToInt((maxX - minX) / Step);
            for (int s = 0; s <= n; s++)
            {
                float x = Mathf.Lerp(minX + 0.0005f, maxX - 0.0005f, s / (float)n);
                if (TopHit(tris, x, 0f, out float y))
                {
                    if (current == null) { current = new List<Vector2>(); segments.Add(current); }
                    current.Add(new Vector2(x, y));
                }
                else current = null;
            }

            for (int i = segments.Count - 1; i >= 0; i--)
            {
                if (segments[i].Count < 2) { segments.RemoveAt(i); continue; }
                segments[i] = Simplify(segments[i], Tolerance);
            }
            return segments;
        }

        static bool TopHit(List<Vector3> tris, float x, float z, out float best)
        {
            best = float.MinValue;
            bool hit = false;
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = tris[i], b = tris[i + 1], c = tris[i + 2];
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-9f) continue; // vertical triangle
                float w1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
                float w2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                float w3 = 1f - w1 - w2;
                const float e = -1e-5f;
                if (w1 < e || w2 < e || w3 < e) continue;
                float y = w1 * a.y + w2 * b.y + w3 * c.y;
                if (y > best) { best = y; hit = true; }
            }
            return hit;
        }

        // Ramer–Douglas–Peucker
        public static List<Vector2> Simplify(List<Vector2> pts, float tol)
        {
            if (pts.Count < 3) return pts;
            var keep = new bool[pts.Count];
            keep[0] = keep[pts.Count - 1] = true;
            var stack = new Stack<(int, int)>();
            stack.Push((0, pts.Count - 1));
            while (stack.Count > 0)
            {
                var (i0, i1) = stack.Pop();
                float maxD = 0f; int idx = -1;
                for (int i = i0 + 1; i < i1; i++)
                {
                    float dd = DistToSegment(pts[i], pts[i0], pts[i1]);
                    if (dd > maxD) { maxD = dd; idx = i; }
                }
                if (idx >= 0 && maxD > tol)
                {
                    keep[idx] = true;
                    stack.Push((i0, idx));
                    stack.Push((idx, i1));
                }
            }
            var result = new List<Vector2>();
            for (int i = 0; i < pts.Count; i++) if (keep[i]) result.Add(pts[i]);
            return result;
        }

        static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-9f));
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
