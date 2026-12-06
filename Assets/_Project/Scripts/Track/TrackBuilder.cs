using System.Collections.Generic;
using MarbleRace.Data;
using UnityEngine;

namespace MarbleRace.Track
{
    /// <summary>Turns TrackData into pieces under a root, and pieces back into TrackData.</summary>
    public static class TrackBuilder
    {
        public static TrackPiece Spawn(TrackPieceDefinition def, Transform root)
        {
            if (def == null || def.prefab == null) return null;
            var go = Object.Instantiate(def.prefab, root);
            go.name = def.prefab.name;
            var piece = go.GetComponent<TrackPiece>() ?? go.AddComponent<TrackPiece>();
            piece.Init(def);
            return piece;
        }

        public static TrackPiece Spawn(TrackPieceDefinition def, Transform root, PieceData data)
        {
            var p = Spawn(def, root);
            if (p) p.Place(new Vector2(data.x, data.y), data.rot, new Vector2(data.sx, data.sy), data.flip);
            return p;
        }

        /// <summary>Clears the root and builds every piece. Unknown piece ids are skipped and reported.</summary>
        public static List<TrackPiece> Build(TrackData track, TrackPieceCatalog catalog, Transform root)
        {
            Clear(root);
            var list = new List<TrackPiece>();
            foreach (var d in track.pieces)
            {
                var def = catalog.Get(d.def);
                if (def == null) { Debug.LogWarning($"[TrackBuilder] Unknown piece '{d.def}' skipped."); continue; }
                var p = Spawn(def, root, d);
                if (p) list.Add(p);
            }
            return list;
        }

        public static TrackData Capture(Transform root, string name, string theme = "")
        {
            var t = new TrackData { name = name, theme = theme ?? "" };
            foreach (Transform child in root)
            {
                var p = child.GetComponent<TrackPiece>();
                if (p && p.gameObject.activeSelf) t.pieces.Add(p.ToData());
            }
            return t;
        }

        public static void Clear(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var c = root.GetChild(i).gameObject;
                if (Application.isPlaying) { c.SetActive(false); Object.Destroy(c); }
                else Object.DestroyImmediate(c);
            }
        }

        public static T FindInTrack<T>(Transform root) where T : Component
        {
            foreach (Transform child in root)
            {
                if (!child.gameObject.activeSelf) continue;
                var c = child.GetComponentInChildren<T>();
                if (c) return c;
            }
            return null;
        }

        /// <summary>World-space box around every piece (for framing the camera).</summary>
        public static Bounds WorldBounds(Transform root)
        {
            bool any = false;
            var b = new Bounds(root.position, Vector3.zero);
            foreach (Transform child in root)
            {
                var p = child.GetComponent<TrackPiece>();
                if (!p || !child.gameObject.activeSelf) continue;
                foreach (var c in p.WorldCorners())
                {
                    if (!any) { b = new Bounds(c, Vector3.zero); any = true; }
                    else b.Encapsulate(c);
                }
            }
            return b;
        }
    }
}
