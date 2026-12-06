using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MarbleRace.Data;
using MarbleRace.Marbles;
using MarbleRace.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MarbleRace.EditorTools
{
    /// <summary>
    /// Phase 1 asset setup: project/physics settings, physics + render materials,
    /// track piece prefabs with baked 2D colliders, and the marble prefab.
    /// Menu: MarbleRace/Phase 1/Build Assets  (or -executeMethod MarbleRace.EditorTools.Phase1Builder.BuildAssets)
    /// </summary>
    public static class Phase1Builder
    {
        public const string Kit = "Assets/ThirdParty/KenneyMarbleKit/";
        public const string P = "Assets/_Project/";

        // Pieces whose side profile makes sense in a 2D (side view) race.
        public static readonly string[] PieceIds =
        {
            "straight", "straight-wide", "straight-hole",
            "ramp-start-a", "ramp-start-b", "ramp-start-c", "ramp-start-d",
            "ramp-long-a", "ramp-long-b", "ramp-long-c", "ramp-long-d",
            "ramp-end-a", "ramp-end-b", "ramp-end-c", "ramp-end-d",
            "slant-a", "slant-b", "slant-c", "slant-d",
            "slant-long-a", "slant-long-b", "slant-long-c", "slant-long-d",
            "wave-a", "wave-b", "wave-c",
            "bump-a", "bump-b", "bump-c", "bump-d",
            "funnel", "funnel-long",
            "end-rounded", "end-square", "end-hole-rounded", "end-hole-square",
        };

        [MenuItem("MarbleRace/Phase 1/Build Assets")]
        public static void BuildAssets()
        {
            var log = new StringBuilder("PHASE1 BUILD\n");

            int marbleLayer = EditorUtil.EnsureLayer("Marble");
            int trackLayer = EditorUtil.EnsureLayer("Track");
            ApplyProjectSettings();

            // ---------- Physics materials ----------
            var pmMarble = PhysMat("PM_Marble", 0.35f, 0.15f);
            var pmTrack = PhysMat("PM_Track", 0.2f, 0.05f);
            var pmBumper = PhysMat("PM_Bumper", 0f, 1.2f);
            pmBumper.bounceCombine = PhysicsMaterialCombine2D.Maximum;
            var pmWall = PhysMat("PM_Wall", 0f, 0.3f);
            EditorUtility.SetDirty(pmBumper);

            // ---------- Chaos settings ----------
            var chaos = EditorUtil.LoadOrCreate(P + "ScriptableObjects/ChaosSettings.asset", ScriptableObject.CreateInstance<ChaosSettings>);

            // ---------- Render materials ----------
            FixPaletteImport(Kit + "Textures/");
            FixPaletteImport(Kit + "Models/Textures/");
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(Kit + "Models/Textures/colormap.png");
            var mTrack = LitMat("M_Track", Color.white, palette, 0.35f);
            var mMarble = LitMat("M_MarbleBase", new Color(0.95f, 0.95f, 0.95f), null, 0.85f);
            LitMat("M_Frame", new Color(0.42f, 0.33f, 0.78f), null, 0.3f);

            // ---------- Track pieces ----------
            EditorUtil.EnsureFolder(P + "Prefabs/TrackPieces");
            foreach (var id in PieceIds)
            {
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Models/" + id + ".fbx");
                if (!fbx) { log.AppendLine($"  {id}: FBX missing"); continue; }
                log.AppendLine(BuildPiece(id, fbx, mTrack, pmTrack, trackLayer));
            }

            // ---------- Marble ----------
            BuildMarble(mMarble, pmMarble, chaos, marbleLayer);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(log.ToString());
        }

        static void ApplyProjectSettings()
        {
            Physics2D.gravity = new Vector2(0f, -12f);
            Physics2D.velocityIterations = 10;
            Physics2D.positionIterations = 4;
            Physics2D.defaultContactOffset = 0.005f;
            Physics2D.queriesHitTriggers = true;
            Time.fixedDeltaTime = 1f / 60f;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.productName = "Marble Race";
            PlayerSettings.companyName = "Rodiora";
            AssetDatabase.SaveAssets();
        }

        static PhysicsMaterial2D PhysMat(string name, float friction, float bounce)
        {
            var m = EditorUtil.LoadOrCreate(P + "Physics/" + name + ".physicsMaterial2D", () => new PhysicsMaterial2D(name));
            m.friction = friction;
            m.bounciness = bounce;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material LitMat(string name, Color color, Texture tex, float smooth)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = EditorUtil.LoadOrCreate(P + "Materials/" + name + ".mat", () => new Material(shader));
            m.shader = shader;
            m.SetColor("_BaseColor", color);
            if (tex) m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void FixPaletteImport(string folder)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti.filterMode == FilterMode.Point && !ti.mipmapEnabled) continue;
                ti.filterMode = FilterMode.Point;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------ pieces

        public static string BuildPiece(string id, GameObject fbx, Material mat, PhysicsMaterial2D pm, int layer)
        {
            var root = new GameObject("Piece_" + id);
            var piece = root.AddComponent<TrackPiece>();
            piece.PieceId = id;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            // Kenney channels run along +Z; turn them so they run along world +X (the 2D plane).
            model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();

            var segments = ProfileBaker.Bake(model);
            foreach (var seg in segments)
            {
                var edge = root.AddComponent<EdgeCollider2D>();
                edge.points = seg.ToArray();
                edge.edgeRadius = 0.01f;
                edge.sharedMaterial = pm;
            }
            EditorUtil.SetLayerRecursive(root, layer);

            string info;
            if (segments.Count > 0)
            {
                var a = segments[0][0];
                var b = segments[segments.Count - 1][segments[segments.Count - 1].Count - 1];
                bool aHigher = a.y > b.y + 0.001f || (Mathf.Abs(a.y - b.y) <= 0.001f && a.x < b.x);
                piece.EntryPoint = aHigher ? a : b;
                piece.ExitPoint = aHigher ? b : a;
                info = $"  {id}: segs={segments.Count} pts={segments.Sum(s => s.Count)} entry={piece.EntryPoint:F3} exit={piece.ExitPoint:F3}";
            }
            else info = $"  {id}: NO PROFILE";
            piece.LocalBounds = LocalBounds(root);

            PrefabUtility.SaveAsPrefabAsset(root, P + "Prefabs/TrackPieces/Piece_" + id + ".prefab");
            Object.DestroyImmediate(root);
            return info;
        }

        /// <summary>Visual box of a piece in its own 2D space (root must sit at the origin, unrotated).</summary>
        public static Bounds LocalBounds(GameObject root)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is LineRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) return new Bounds(Vector3.zero, Vector3.one);
            var c = b.center; c.z = 0f;
            var sz = b.size; sz.z = 0f;
            return new Bounds(c, sz);
        }

        // ------------------------------------------------------------------ marble

        static void BuildMarble(Material mat, PhysicsMaterial2D pm, ChaosSettings chaos, int layer)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Models/marble-high.fbx");
            var root = new GameObject("Marble");
            var rb = root.AddComponent<Rigidbody2D>();
            rb.mass = 1f;
            rb.gravityScale = 1f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0.05f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

            var col = root.AddComponent<CircleCollider2D>();
            col.radius = 0.195f;
            col.sharedMaterial = pm;

            root.AddComponent<Marble>();
            root.AddComponent<MarbleVisual>();
            var chaosComp = root.AddComponent<MarbleChaos>();
            var stuck = root.AddComponent<AntiStuck>();
            SetSettings(chaosComp, chaos);
            SetSettings(stuck, chaos);

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);
            foreach (var r in visual.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            EditorUtil.SetLayerRecursive(root, layer);

            EditorUtil.EnsureFolder(P + "Prefabs/Marbles");
            PrefabUtility.SaveAsPrefabAsset(root, P + "Prefabs/Marbles/Marble.prefab");
            Object.DestroyImmediate(root);
        }

        static void SetSettings(Object comp, ChaosSettings chaos)
        {
            var so = new SerializedObject(comp);
            so.FindProperty("settings").objectReferenceValue = chaos;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ verification

        /// <summary>Lays every piece out in a grid, draws its baked collider and saves a side-view PNG.</summary>
        public static void CaptureProfiles()
        {
            string outDir = EditorUtil.Arg("-outDir", "Temp/Captures");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var lineMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            lineMat.SetColor("_BaseColor", Color.red);

            int cols = 6, i = 0;
            float cellW = 5f, cellH = 1.6f;
            foreach (var id in PieceIds)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(P + "Prefabs/TrackPieces/Piece_" + id + ".prefab");
                if (!prefab) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.position = new Vector3((i % cols) * cellW, -(i / cols) * cellH, 0f);
                foreach (var e in go.GetComponents<EdgeCollider2D>())
                {
                    var lr = new GameObject("line").AddComponent<LineRenderer>();
                    lr.transform.SetParent(go.transform, false);
                    lr.useWorldSpace = false;
                    lr.widthMultiplier = 0.03f;
                    lr.sharedMaterial = lineMat;
                    lr.positionCount = e.pointCount;
                    lr.SetPositions(e.points.Select(p => new Vector3(p.x, p.y, -0.6f)).ToArray());
                }
                i++;
            }

            var cam = Camera.main;
            cam.orthographic = true;
            int rows = (i + cols - 1) / cols;
            cam.transform.position = new Vector3((cols - 1) * cellW * 0.5f, -(rows - 1) * cellH * 0.5f + 0.4f, -20f);
            cam.transform.rotation = Quaternion.identity;
            cam.orthographicSize = rows * cellH * 0.5f + 0.4f;
            cam.backgroundColor = new Color(0.16f, 0.16f, 0.2f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            float aspect = (cols * cellW) / (rows * cellH + 0.8f);
            int h = 900;
            EditorUtil.Capture(cam, Path.Combine(outDir, "profiles.png"), Mathf.RoundToInt(h * aspect), h);
            Debug.Log("CAPTURED " + outDir);
        }
    }
}
