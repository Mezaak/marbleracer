using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MarbleRace.Builder;
using MarbleRace.Builder.UI;
using MarbleRace.Data;
using MarbleRace.Marbles;
using MarbleRace.Track;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace MarbleRace.EditorTools
{
    /// <summary>
    /// Phase 3: dynamic piece prefabs, the piece catalog + thumbnails, sample/new track JSON and the
    /// TrackBuilder scene with its mobile UI.
    ///   MarbleRace.EditorTools.Phase3Builder.BuildAssets   (pieces, catalog, icons, tracks)
    ///   MarbleRace.EditorTools.Phase3Builder.BuildScene    (Scenes/TrackBuilder.unity)
    /// </summary>
    public static class Phase3Builder
    {
        const string P = Phase1Builder.P;
        const string Kit = Phase1Builder.Kit;
        const string PieceDir = P + "Prefabs/TrackPieces/";
        const string DefDir = P + "ScriptableObjects/Pieces/";
        const string CatalogPath = P + "ScriptableObjects/TrackPieceCatalog.asset";
        const string IconDir = P + "Sprites/PieceIcons/";
        const string UiDir = P + "Sprites/UI/";
        public const string ScenePath = P + "Scenes/TrackBuilder.unity";
        const string TemplatePath = P + "ScriptableObjects/NewTrackTemplate.json";
        const string SamplePath = P + "Resources/Tracks/ornek-parkur.json";
        internal const float WallX = 2.75f;

        static Material _mTrack, _mFrame, _mBumper, _mCap, _mGate, _mWind, _mArrows, _mChecker, _mHopperBack, _mDark;
        static PhysicsMaterial2D _pmTrack, _pmBumper, _pmWall;
        static int _trackLayer, _marbleLayer;

        // ================================================================== assets

        [MenuItem("MarbleRace/Phase 3/Build Assets")]
        public static void BuildAssets()
        {
            var log = new StringBuilder("PHASE3 BUILD\n");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            LoadShared();
            ImportUiTextures();

            // static pieces again, now with their pick boxes
            foreach (var id in Phase1Builder.PieceIds)
            {
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Models/" + id + ".fbx");
                if (fbx) log.AppendLine(Phase1Builder.BuildPiece(id, fbx, _mTrack, _pmTrack, _trackLayer));
            }

            BuildSpinner("spinner-two", "fan-simple-two", false);
            BuildSpinner("spinner-four", "fan-simple-four", true);
            BuildBumper();
            BuildFan();
            BuildBoostStrip();
            BuildMover();
            BuildGate();
            BuildSpawn();
            BuildFinish();
            BuildWall();
            AssetDatabase.SaveAssets();

            var catalog = BuildCatalog(log);
            RenderIcons(catalog);
            BuildTracks(catalog, log);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(log.ToString());
        }

        static void LoadShared()
        {
            _trackLayer = LayerMask.NameToLayer("Track");
            _marbleLayer = LayerMask.NameToLayer("Marble");
            _mTrack = AssetDatabase.LoadAssetAtPath<Material>(P + "Materials/M_Track.mat");
            _mFrame = AssetDatabase.LoadAssetAtPath<Material>(P + "Materials/M_Frame.mat");
            _pmTrack = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(P + "Physics/PM_Track.physicsMaterial2D");
            _pmBumper = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(P + "Physics/PM_Bumper.physicsMaterial2D");
            _pmWall = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(P + "Physics/PM_Wall.physicsMaterial2D");
            _mBumper = Lit("M_Bumper", new Color(1f, 0.32f, 0.55f), 0.75f);
            _mCap = Lit("M_BumperCap", new Color(1f, 0.93f, 0.97f), 0.6f);
            _mGate = Lit("M_Gate", new Color(1f, 0.45f, 0.18f), 0.5f);
            _mHopperBack = Lit("M_HopperBack", new Color(0.3f, 0.26f, 0.45f), 0.1f);
            _mDark = Lit("M_Rail", new Color(0.18f, 0.16f, 0.26f), 0.3f);
        }

        static Material Lit(string name, Color c, float smooth)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = EditorUtil.LoadOrCreate(P + "Materials/" + name + ".mat", () => new Material(sh));
            m.shader = sh;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>URP Unlit, alpha blended, double sided.</summary>
        static Material Unlit(string name, Color c, Texture tex, Vector2 tiling, bool transparent = true)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            var m = EditorUtil.LoadOrCreate(P + "Materials/" + name + ".mat", () => new Material(sh));
            m.shader = sh;
            m.SetColor("_BaseColor", c);
            if (tex) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tiling); }
            m.SetFloat("_Cull", 0f);
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetOverrideTag("RenderType", "Transparent");
            }
            else
            {
                m.SetFloat("_Surface", 0f);
                m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = -1;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void ImportUiTextures()
        {
            // checker for the finish line
            string checker = UiDir + "fx_checker.png";
            if (!File.Exists(checker))
            {
                var t = new Texture2D(2, 8, TextureFormat.RGBA32, false);
                for (int y = 0; y < 8; y++) for (int x = 0; x < 2; x++)
                    t.SetPixel(x, y, (x + y) % 2 == 0 ? Color.white : new Color(0.1f, 0.1f, 0.12f));
                File.WriteAllBytes(checker, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(checker, ImportAssetOptions.ForceSynchronousImport);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { UiDir.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                string file = Path.GetFileNameWithoutExtension(path);
                bool ui = file.StartsWith("ui_");
                bool changed = false;
                if (ui)
                {
                    if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
                    if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
                    var border = file == "ui_round" ? new Vector4(32, 32, 32, 32) : Vector4.zero;
                    if (ti.spriteBorder != border) { ti.spriteBorder = border; changed = true; }
                    if (ti.alphaIsTransparency != true) { ti.alphaIsTransparency = true; changed = true; }
                }
                else
                {
                    if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; changed = true; }
                    var f = file == "fx_checker" ? FilterMode.Point : FilterMode.Bilinear;
                    if (ti.filterMode != f) { ti.filterMode = f; changed = true; }
                    if (ti.alphaIsTransparency != true) { ti.alphaIsTransparency = true; changed = true; }
                }
                if (changed) ti.SaveAndReimport();
            }
            _mWind = Unlit("M_Wind", new Color(0.75f, 0.95f, 1f, 0.55f), Tex("fx_wind"), new Vector2(1f, 1f));
            _mArrows = Unlit("M_Arrows", new Color(1f, 1f, 1f, 0.95f), Tex("fx_arrows"), new Vector2(2f, 1f));
            _mChecker = Unlit("M_Checker", Color.white, Tex("fx_checker"), Vector2.one, false);
            Unlit("M_Grid", new Color(1f, 1f, 1f, 0.55f), Tex("fx_grid"), new Vector2(200f, 200f));
            Unlit("M_Outline", new Color(1f, 0.82f, 0.2f, 1f), null, Vector2.one, false);
        }

        internal static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(UiDir + name + ".png");
        internal static Sprite Spr(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + name + ".png");

        // ------------------------------------------------------------------ helpers

        static GameObject Root(string id, out TrackPiece piece)
        {
            var root = new GameObject("Piece_" + id);
            piece = root.AddComponent<TrackPiece>();
            piece.PieceId = id;
            return root;
        }

        static GameObject Model(string fbxName, Transform parent, Quaternion rot, Material mat = null)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Models/" + fbxName + ".fbx");
            var m = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            PrefabUtility.UnpackPrefabInstance(m, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            m.name = "Model";
            m.transform.SetParent(parent, false);
            m.transform.localRotation = rot;
            mat = mat ? mat : _mTrack;
            foreach (var r in m.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
            return m;
        }

        /// <summary>Bakes the model's side profile into edge colliders on host. Returns the segments.</summary>
        static List<List<Vector2>> Profile(GameObject host, GameObject model)
        {
            var segs = ProfileBaker.Bake(model);
            foreach (var s in segs)
            {
                var e = host.AddComponent<EdgeCollider2D>();
                e.points = s.ToArray();
                e.edgeRadius = 0.01f;
                e.sharedMaterial = _pmTrack;
            }
            return segs;
        }

        static void SetEnds(TrackPiece piece, List<List<Vector2>> segs)
        {
            if (segs.Count == 0) return;
            var a = segs[0][0];
            var b = segs[segs.Count - 1][segs[segs.Count - 1].Count - 1];
            bool aHigher = a.y > b.y + 0.001f || (Mathf.Abs(a.y - b.y) <= 0.001f && a.x < b.x);
            piece.EntryPoint = aHigher ? a : b;
            piece.ExitPoint = aHigher ? b : a;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static void Save(GameObject root, TrackPiece piece, Bounds? bounds = null)
        {
            EditorUtil.SetLayerRecursive(root, _trackLayer);
            piece.LocalBounds = bounds ?? Phase1Builder.LocalBounds(root);
            PrefabUtility.SaveAsPrefabAsset(root, PieceDir + root.name + ".prefab");
            Object.DestroyImmediate(root);
        }

        static void Set(Object comp, string prop, Object value)
        {
            var so = new SerializedObject(comp);
            so.FindProperty(prop).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetF(Object comp, string prop, float value)
        {
            var so = new SerializedObject(comp);
            var p = so.FindProperty(prop);
            if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = (int)value; else p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ dynamic pieces

        static void BuildSpinner(string id, string fbx, bool four)
        {
            var root = Root(id, out var piece);
            Prim(PrimitiveType.Cylinder, "Hub", root.transform, new Vector3(0, 0, 0.25f), new Vector3(0.24f, 0.25f, 0.24f), _mDark, Quaternion.Euler(90, 0, 0));
            var rotor = new GameObject("Rotor");
            rotor.transform.SetParent(root.transform, false);
            var rb = rotor.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.useFullKinematicContacts = true;

            var model = Model(fbx, rotor.transform, Quaternion.Euler(-90f, 0f, 0f));
            model.transform.localScale = Vector3.one * 2f;
            // the root mesh is the pole: hide it, keep the blades
            var poleRenderer = model.GetComponent<Renderer>();
            if (poleRenderer) poleRenderer.enabled = false;
            // centre the blades on the rotor axis and on the marble plane
            var blades = model.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            var bb = blades[0].bounds;
            foreach (var r in blades) bb.Encapsulate(r.bounds);
            model.transform.localPosition -= bb.center;

            float len = bb.size.x * 0.98f;
            var c1 = rotor.AddComponent<BoxCollider2D>();
            c1.size = new Vector2(len, 0.26f);
            c1.sharedMaterial = _pmTrack;
            if (four)
            {
                var c2 = rotor.AddComponent<BoxCollider2D>();
                c2.size = new Vector2(0.26f, len);
                c2.sharedMaterial = _pmTrack;
            }
            rotor.AddComponent<Spinner>();
            Save(root, piece, new Bounds(Vector3.zero, new Vector3(len, len, 0f)));
        }

        static void BuildBumper()
        {
            var root = Root("bumper", out var piece);
            var vis = new GameObject("Visual");
            vis.transform.SetParent(root.transform, false);
            Prim(PrimitiveType.Cylinder, "Body", vis.transform, Vector3.zero, new Vector3(0.64f, 0.25f, 0.64f), _mBumper, Quaternion.Euler(90, 0, 0));
            Prim(PrimitiveType.Cylinder, "Cap", vis.transform, new Vector3(0, 0, -0.26f), new Vector3(0.44f, 0.015f, 0.44f), _mCap, Quaternion.Euler(90, 0, 0));
            Prim(PrimitiveType.Cylinder, "Dot", vis.transform, new Vector3(0, 0, -0.28f), new Vector3(0.16f, 0.01f, 0.16f), _mBumper, Quaternion.Euler(90, 0, 0));
            var col = root.AddComponent<CircleCollider2D>();
            col.radius = 0.32f;
            col.sharedMaterial = _pmBumper;
            var b = root.AddComponent<Bumper>();
            Set(b, "visual", vis.transform);
            Save(root, piece, new Bounds(Vector3.zero, new Vector3(0.66f, 0.66f, 0)));
        }

        static void BuildFan()
        {
            const float windH = 2.6f;
            var root = Root("fan", out var piece);
            var model = Model("fan-four", root.transform, Quaternion.Euler(0, 90, 0));
            var box = root.AddComponent<BoxCollider2D>();
            box.offset = new Vector2(0, 0.25f);
            box.size = new Vector2(1f, 0.5f);
            box.sharedMaterial = _pmTrack;

            var wind = new GameObject("Wind");
            wind.transform.SetParent(root.transform, false);
            wind.transform.localPosition = new Vector3(0, 0.5f + windH * 0.5f, 0);
            var trig = wind.AddComponent<BoxCollider2D>();
            trig.size = new Vector2(0.78f, windH);
            trig.isTrigger = true;
            trig.usedByEffector = true;
            var fx = wind.AddComponent<AreaEffector2D>();
            fx.useColliderMask = true;
            fx.colliderMask = 1 << _marbleLayer;
            fx.useGlobalAngle = false;
            var boost = wind.AddComponent<Booster>();
            SetF(boost, "pushAxis", (float)Booster.Axis.LocalY);
            SetF(boost, "force", 21f);
            var blades = model.transform.childCount > 0 ? model.transform.GetChild(0) : null;
            if (blades) Set(boost, "spinVisual", blades);

            var q = Prim(PrimitiveType.Quad, "WindFx", wind.transform, new Vector3(0, 0, 0.3f), new Vector3(0.85f, windH, 1f), _mWind);
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            _mWind.SetTextureScale("_BaseMap", new Vector2(1f, windH / 2f));
            Save(root, piece);
        }

        static void BuildBoostStrip()
        {
            var root = Root("boost", out var piece);
            var model = Model("straight", root.transform, Quaternion.Euler(0, 90, 0));
            SetEnds(piece, Profile(root, model));
            var zone = new GameObject("Boost");
            zone.transform.SetParent(root.transform, false);
            zone.transform.localPosition = new Vector3(0, 0.5f, 0);
            var trig = zone.AddComponent<BoxCollider2D>();
            trig.size = new Vector2(1f, 0.5f);
            trig.isTrigger = true;
            trig.usedByEffector = true;
            var fx = zone.AddComponent<AreaEffector2D>();
            fx.useColliderMask = true;
            fx.colliderMask = 1 << _marbleLayer;
            var boost = zone.AddComponent<Booster>();
            SetF(boost, "pushAxis", (float)Booster.Axis.LocalX);
            SetF(boost, "force", 16f);
            var arrows = Prim(PrimitiveType.Quad, "Arrows", root.transform, new Vector3(0, 0.258f, 0), new Vector3(0.96f, 0.55f, 1f), _mArrows, Quaternion.Euler(90, 0, 0));
            arrows.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Set(boost, "directionVisual", arrows.transform);
            Save(root, piece);
        }

        static void BuildMover()
        {
            var root = Root("mover", out var piece);
            Prim(PrimitiveType.Cube, "Rail", root.transform, new Vector3(0, 0.12f, 0.45f), new Vector3(2.6f, 0.05f, 0.05f), _mDark);
            var plat = new GameObject("Platform");
            plat.transform.SetParent(root.transform, false);
            var rb = plat.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.useFullKinematicContacts = true;
            var model = Model("straight", plat.transform, Quaternion.Euler(0, 90, 0));
            Profile(plat, model);
            plat.AddComponent<MovingPlatform>();
            var b = Phase1Builder.LocalBounds(root);
            b.Encapsulate(new Vector3(-1.3f, b.center.y, 0));
            b.Encapsulate(new Vector3(1.3f, b.center.y, 0));
            Save(root, piece, b);
        }

        static void BuildGate()
        {
            var root = Root("gate", out var piece);
            var model = Model("straight", root.transform, Quaternion.Euler(0, 90, 0));
            SetEnds(piece, Profile(root, model));
            Prim(PrimitiveType.Cube, "PostBack", root.transform, new Vector3(0, 0.95f, 0.46f), new Vector3(0.07f, 1.4f, 0.07f), _mDark);
            Prim(PrimitiveType.Cube, "PostFront", root.transform, new Vector3(0, 0.95f, -0.46f), new Vector3(0.07f, 1.4f, 0.07f), _mDark);
            Prim(PrimitiveType.Cube, "Top", root.transform, new Vector3(0, 1.66f, 0), new Vector3(0.07f, 0.07f, 0.99f), _mDark);
            var bar = new GameObject("Bar");
            bar.transform.SetParent(root.transform, false);
            bar.transform.localPosition = new Vector3(0, 0.25f + 0.3f, 0);
            var rb = bar.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.useFullKinematicContacts = true;
            var col = bar.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.12f, 0.6f);
            col.sharedMaterial = _pmWall;
            Prim(PrimitiveType.Cube, "BarFx", bar.transform, Vector3.zero, new Vector3(0.12f, 0.6f, 0.86f), _mGate);
            bar.AddComponent<PeriodicGate>();
            Save(root, piece);
        }

        static void BuildSpawn()
        {
            var root = Root("spawn", out var piece);
            var size = new Vector2(1.7f, 2.4f);
            float hw = size.x * 0.5f, hh = size.y * 0.5f, t = 0.1f;
            Box("WallL", root.transform, new Vector2(-hw - t * 0.5f, 0.05f), new Vector2(t, size.y + 0.1f), _mFrame, _pmWall);
            Box("WallR", root.transform, new Vector2(hw + t * 0.5f, 0.05f), new Vector2(t, size.y + 0.1f), _mFrame, _pmWall);
            var gate = Box("Gate", root.transform, new Vector2(0, -hh - t * 0.5f), new Vector2(size.x + 2 * t, t), _mGate, _pmWall);
            Prim(PrimitiveType.Quad, "Back", root.transform, new Vector3(0, 0.05f, 0.5f), new Vector3(size.x + 2 * t, size.y + 0.1f, 1), _mHopperBack);
            var sa = root.AddComponent<SpawnArea>();
            var so = new SerializedObject(sa);
            so.FindProperty("size").vector2Value = size;
            so.FindProperty("gate").objectReferenceValue = gate.GetComponent<Collider2D>();
            so.FindProperty("gateVisual").objectReferenceValue = gate.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
            Save(root, piece);
        }

        static GameObject Box(string name, Transform parent, Vector2 c, Vector2 s, Material mat, PhysicsMaterial2D pm)
        {
            var go = Prim(PrimitiveType.Cube, name, parent, new Vector3(c.x, c.y, 0), new Vector3(s.x, s.y, 1f), mat);
            go.AddComponent<BoxCollider2D>().sharedMaterial = pm;
            return go;
        }

        static void BuildFinish()
        {
            var root = Root("finish", out var piece);
            var model = Model("straight", root.transform, Quaternion.Euler(0, 90, 0));
            SetEnds(piece, Profile(root, model));
            var banner = Model("banner-high", root.transform, Quaternion.identity);
            banner.name = "Banner";
            banner.transform.localPosition = new Vector3(0, 0.25f, 0.44f);
            var chk = Prim(PrimitiveType.Quad, "Checker", root.transform, new Vector3(0, 0.256f, 0), new Vector3(0.16f, 0.9f, 1f), _mChecker, Quaternion.Euler(90, 0, 0));
            chk.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var line = new GameObject("Line");
            line.transform.SetParent(root.transform, false);
            line.transform.localPosition = new Vector3(0, 0.25f + 0.6f, 0);
            var trig = line.AddComponent<BoxCollider2D>();
            trig.size = new Vector2(0.12f, 1.2f);
            trig.isTrigger = true;
            line.AddComponent<FinishLine>();
            Save(root, piece);
        }

        static void BuildWall()
        {
            var root = Root("wall", out var piece);
            Box("Block", root.transform, Vector2.zero, new Vector2(0.2f, 2f), _mFrame, _pmWall);
            Save(root, piece);
        }

        // ------------------------------------------------------------------ catalog

        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["straight"] = "Düz", ["straight-wide"] = "Geniş Düz", ["straight-hole"] = "Delikli Düz",
            ["funnel"] = "Huni", ["funnel-long"] = "Uzun Huni",
            ["end-rounded"] = "Yuvarlak Uç", ["end-square"] = "Köşeli Uç",
            ["end-hole-rounded"] = "Delikli Uç", ["end-hole-square"] = "Delikli Köşe",
            ["spinner-two"] = "Pervane", ["spinner-four"] = "Çift Pervane", ["mover"] = "Kayan Zemin", ["gate"] = "Kapı",
            ["bumper"] = "Zıplatıcı", ["fan"] = "Rüzgâr Fanı", ["boost"] = "Hız Şeridi",
            ["spawn"] = "Başlangıç", ["finish"] = "Bitiş", ["wall"] = "Duvar",
        };

        static string DisplayName(string id)
        {
            if (Names.TryGetValue(id, out var n)) return n;
            string suffix = id.Substring(id.Length - 1).ToUpperInvariant();
            if (id.StartsWith("ramp-start")) return "Rampa Girişi " + suffix;
            if (id.StartsWith("ramp-long")) return "Uzun Rampa " + suffix;
            if (id.StartsWith("ramp-end")) return "Rampa Çıkışı " + suffix;
            if (id.StartsWith("slant-long")) return "Uzun Eğim " + suffix;
            if (id.StartsWith("slant")) return "Eğim " + suffix;
            if (id.StartsWith("wave")) return "Dalga " + suffix;
            if (id.StartsWith("bump")) return "Tümsek " + suffix;
            return id;
        }

        static PieceCategory Category(string id)
        {
            if (id.StartsWith("wave") || id.StartsWith("bump-")) return PieceCategory.Dalgalar;
            if (id.StartsWith("funnel") || id.StartsWith("end-")) return PieceCategory.Uclar;
            if (id.StartsWith("spinner") || id == "mover" || id == "gate") return PieceCategory.Hareketli;
            if (id == "bumper" || id == "fan" || id == "boost") return PieceCategory.Etkiler;
            if (id == "spawn" || id == "finish" || id == "wall") return PieceCategory.Yapi;
            return PieceCategory.Rampalar;
        }

        static TrackPieceCatalog BuildCatalog(StringBuilder log)
        {
            var ids = new List<string>(Phase1Builder.PieceIds);
            ids.AddRange(new[] { "spinner-two", "spinner-four", "mover", "gate", "bumper", "fan", "boost", "spawn", "finish", "wall" });
            EditorUtil.EnsureFolder(DefDir.TrimEnd('/'));
            var cat = EditorUtil.LoadOrCreate(CatalogPath, ScriptableObject.CreateInstance<TrackPieceCatalog>);
            cat.pieces.Clear();
            foreach (var id in ids)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PieceDir + "Piece_" + id + ".prefab");
                if (!prefab) { log.AppendLine("  missing prefab " + id); continue; }
                var d = EditorUtil.LoadOrCreate(DefDir + "TPD_" + id + ".asset", ScriptableObject.CreateInstance<TrackPieceDefinition>);
                d.id = id;
                d.displayName = DisplayName(id);
                d.category = Category(id);
                d.prefab = prefab;
                d.freeAspect = id == "spawn" || id == "wall";
                d.unique = id == "spawn" || id == "finish";
                d.minScale = id == "wall" ? 0.25f : 0.5f;
                d.maxScale = id == "wall" ? 6f : 3f;
                d.flipMode = id switch
                {
                    "straight" or "straight-wide" or "straight-hole" or "bumper" or "fan" or "spawn" or "finish" or "wall" => PieceFlipMode.None,
                    "spinner-two" or "spinner-four" or "mover" or "gate" or "boost" => PieceFlipMode.Reverse,
                    _ => PieceFlipMode.Mirror,
                };
                EditorUtility.SetDirty(d);
                cat.pieces.Add(d);
            }
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            log.AppendLine($"  catalog: {cat.pieces.Count} pieces");
            return cat;
        }

        /// <summary>One thumbnail per piece, seen through the same pitched camera as the game.</summary>
        static void RenderIcons(TrackPieceCatalog cat)
        {
            EditorUtil.EnsureFolder(IconDir.TrimEnd('/'));
            var stage = EditorSceneManager.NewPreviewScene();
            var camGo = new GameObject("IconCam");
            SceneManager_Move(camGo, stage);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = stage;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.18f, 0.29f);
            cam.transform.rotation = Quaternion.Euler(Phase1SceneBuilder.CameraPitch, 0, 0);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 60f;
            cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            var lightGo = new GameObject("Sun");
            SceneManager_Move(lightGo, stage);
            var sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.4f;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            foreach (var d in cat.pieces)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(d.prefab, stage);
                var piece = go.GetComponent<TrackPiece>();
                var b = piece.LocalBounds;
                float span = Mathf.Max(b.size.x, b.size.y * Mathf.Cos(Phase1SceneBuilder.CameraPitch * Mathf.Deg2Rad) + 0.3f);
                cam.transform.position = new Vector3(b.center.x, b.center.y, 0) - cam.transform.forward * 25f;
                cam.orthographicSize = span * 0.5f + 0.12f;
                string path = IconDir + d.id + ".png";
                EditorUtil.Capture(cam, path, 192, 192);
                Object.DestroyImmediate(go);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti.mipmapEnabled || ti.wrapMode != TextureWrapMode.Clamp)
                {
                    ti.mipmapEnabled = false;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.SaveAndReimport();
                }
                d.icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                EditorUtility.SetDirty(d);
            }
            EditorSceneManager.ClosePreviewScene(stage);
            AssetDatabase.SaveAssets();
        }

        static void SceneManager_Move(GameObject go, UnityEngine.SceneManagement.Scene s) =>
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, s);

        // ------------------------------------------------------------------ tracks

        internal static Transform _chainRoot;
        internal static TrackPieceCatalog _cat;

        /// <summary>Places a piece so its entry sits on anchor, rolling in dir (+1 right). Returns the far end.</summary>
        internal static Vector2 Chain(string id, Vector2 anchor, int dir, float rot = 0f, float scale = 1f, bool alignExit = false)
        {
            var def = _cat.Get(id);
            var p = TrackBuilder.Spawn(def, _chainRoot);
            int native = p.ExitPoint.x >= p.EntryPoint.x ? 1 : -1;
            bool canMirror = def.flipMode == PieceFlipMode.Mirror;
            // mirrored pieces flip; one-way pieces (booster) reverse their push for leftward rows
            bool flip = canMirror ? native != dir : def.flipMode == PieceFlipMode.Reverse && dir < 0 && id == "boost";
            bool fromExit = !canMirror && native != dir;   // symmetric piece used backwards
            float sx = flip ? -scale : scale;
            bool useExit = alignExit ^ fromExit;
            Vector2 local = useExit ? p.ExitPoint : p.EntryPoint;
            Vector2 off = MarbleRace.Core.RaceRandom.Rotate(new Vector2(local.x * sx, local.y * scale), rot);
            p.Place(anchor - off, rot, new Vector2(scale, scale), flip);
            return useExit ? p.WorldEntry : p.WorldExit;
        }

        internal static TrackPiece Put(string id, Vector2 pos, float rot = 0f, float sx = 1f, float sy = 1f, bool flip = false)
        {
            var p = TrackBuilder.Spawn(_cat.Get(id), _chainRoot);
            p.Place(pos, rot, new Vector2(sx, sy), flip);
            return p;
        }

        static void BuildTracks(TrackPieceCatalog cat, StringBuilder log)
        {
            _cat = cat;
            var stage = EditorSceneManager.NewPreviewScene();
            var rootGo = new GameObject("Track");
            SceneManager_Move(rootGo, stage);
            _chainRoot = rootGo.transform;

            // ---------- sample course ----------
            float rx = WallX - 0.05f, lx = -WallX + 0.05f;
            Put("spawn", new Vector2(1.05f, 6.15f), 0, 1.8f, 1.1f);
            Vector2 a = new Vector2(rx, 4.3f);
            a = Chain("slant-long-b", a, -1);
            a = Chain("slant-long-a", a, -1);
            Put("bumper", new Vector2(-2.0f, a.y - 0.65f));

            a = new Vector2(lx, a.y - 1.6f);
            a = Chain("boost", a, +1, -4f);
            a = Chain("slant-long-c", a, +1);
            a = Chain("slant-long-a", a, +1);
            Put("spinner-two", new Vector2(2.05f, a.y - 0.75f));

            // rows are at most ~4 units long so a drop gap stays open at the low end
            a = new Vector2(rx, a.y - 1.7f);
            a = Chain("slant-a", a, -1);
            a = Chain("gate", a, -1, 6f);
            a = Chain("slant-long-a", a, -1);

            a = new Vector2(lx, a.y - 1.1f);
            a = Chain("wave-a", a, +1, -8f, 0.75f);
            a = Chain("finish", a, +1, -6f);

            float basinY = a.y - 1.1f;
            Vector2 b = new Vector2(-1.2f, basinY);
            Chain("end-rounded", b, +1, alignExit: true);   // wall on the left, floor end on b
            for (int i = 0; i < 3; i++) b = Chain("straight", b, +1);
            Chain("end-rounded", b, -1, alignExit: true);   // wall on the right

            float top = 8.6f, bottom = basinY - 0.4f, h = top - bottom;
            Put("wall", new Vector2(-WallX - 0.1f, (top + bottom) * 0.5f), 0, 1f, h / 2f);
            Put("wall", new Vector2(WallX + 0.1f, (top + bottom) * 0.5f), 0, 1f, h / 2f);
            WriteTrack("Örnek Parkur", SamplePath);
            log.AppendLine($"  sample: {_chainRoot.childCount} pieces, basin y={basinY:0.00}");

            // ---------- new-track template: start, one slope, finish ----------
            TrackBuilder.Clear(_chainRoot);
            Put("spawn", new Vector2(-1.0f, 2.2f));
            a = new Vector2(-2.0f, 0.6f);
            a = Chain("slant-long-b", a, +1);
            a = Chain("finish", a, +1, -6f);
            Chain("end-square", a, -1, alignExit: true);
            WriteTrack("Yeni Parkur", TemplatePath);

            EditorSceneManager.ClosePreviewScene(stage);
        }

        internal static void WriteTrack(string name, string assetPath, string theme = "")
        {
            var t = TrackBuilder.Capture(_chainRoot, name, theme);
            var full = Path.GetFullPath(assetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, t.ToJson(), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        }

        // ================================================================== scene

        static TMP_FontAsset _font;
        static Sprite _round;

        /// <summary>Loads the font and panel sprite the UI helpers use (for other builders).</summary>
        internal static void InitUi()
        {
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(P + "UI/Fonts/LabelFont SDF.asset");
            _round = Spr("ui_round");
        }

        internal static readonly Color PanelColor = new Color(0.1f, 0.09f, 0.15f, 0.92f);
        static readonly Color Panel = new Color(0.1f, 0.09f, 0.15f, 0.92f);
        static readonly Color BtnBg = new Color(1f, 1f, 1f, 0.12f);
        static readonly Color Accent = new Color(1f, 0.76f, 0.25f);

        [MenuItem("MarbleRace/Phase 3/Build TrackBuilder Scene")]
        public static void BuildScene()
        {
            AgentBridge.EnsureSceneSafe();
            LoadShared();
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(P + "UI/Fonts/LabelFont SDF.asset");
            _round = Spr("ui_round");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------- light ----------
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -25f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.6f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.4f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.3f);

            // ---------- camera ----------
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.15f, 0.14f, 0.21f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 80f;
            cam.transform.rotation = Quaternion.Euler(Phase1SceneBuilder.CameraPitch, 0, 0);
            cam.transform.position = new Vector3(0, 2, 0) - cam.transform.forward * 25f;
            cam.orthographicSize = 7f;
            cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().antialiasing =
                UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var grid = GameObject.CreatePrimitive(PrimitiveType.Quad);
            grid.name = "Grid";
            Object.DestroyImmediate(grid.GetComponent<Collider>());
            grid.transform.position = new Vector3(0, 0, 0.6f);
            grid.transform.localScale = new Vector3(200f, 200f, 1f);
            var gr = grid.GetComponent<Renderer>();
            gr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(P + "Materials/M_Grid.mat");
            gr.shadowCastingMode = ShadowCastingMode.Off;
            Phase5Builder.AddEnvironment(cam, sun);

            // ---------- track + marbles ----------
            var trackRoot = new GameObject("Track").transform;
            var spawner = new GameObject("MarbleSpawner").AddComponent<MarbleSpawner>();
            var marblesRoot = new GameObject("Marbles").transform;
            var spSo = new SerializedObject(spawner);
            spSo.FindProperty("marblePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Marble>(P + "Prefabs/Marbles/Marble.prefab");
            spSo.FindProperty("labelPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MarbleLabel>(P + "Prefabs/Marbles/MarbleLabel.prefab");
            spSo.FindProperty("icons").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MarbleIconLibrary>(P + "ScriptableObjects/MarbleIconLibrary.asset");
            spSo.FindProperty("container").objectReferenceValue = marblesRoot;
            spSo.ApplyModifiedPropertiesWithoutUndo();

            var outline = new GameObject("SelectionOutline").AddComponent<LineRenderer>();
            outline.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(P + "Materials/M_Outline.mat");
            outline.loop = true;
            outline.useWorldSpace = true;
            outline.numCornerVertices = 3;
            outline.shadowCastingMode = ShadowCastingMode.Off;
            outline.enabled = false;

            var ctl = new GameObject("TrackEditor").AddComponent<TrackEditorController>();
            var so = new SerializedObject(ctl);
            so.FindProperty("catalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TrackPieceCatalog>(CatalogPath);
            so.FindProperty("trackRoot").objectReferenceValue = trackRoot;
            so.FindProperty("cam").objectReferenceValue = cam;
            so.FindProperty("selectionOutline").objectReferenceValue = outline;
            so.FindProperty("spawner").objectReferenceValue = spawner;
            so.FindProperty("defaults").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MarbleDefaults>(P + "ScriptableObjects/MarbleDefaults.asset");
            so.FindProperty("newTrackTemplate").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(TemplatePath);
            so.ApplyModifiedPropertiesWithoutUndo();

            BuildUi(ctl);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(Phase1SceneBuilder.ScenePath, true),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("TRACKBUILDER SCENE BUILT " + ScenePath);
        }

        // ------------------------------------------------------------------ UI

        static void BuildUi(TrackEditorController ctl)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.layer = 5;
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var safe = R("SafeArea", canvasGo.transform);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            // ---------- top bar ----------
            var top = R("TopBar", safe);
            Anchor(top, 0, 1, 1, 1, new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(-32, 236));
            Img(top, Panel);
            var editOnly = R("EditOnly", top);
            Stretch(editOnly);
            var editGroup = editOnly.gameObject.AddComponent<CanvasGroup>();

            var name = InputField(editOnly, "NameField");
            Anchor(name, 0, 1, 1, 1, new Vector2(0, 1), new Vector2(18, -16), new Vector2(-18 - 4 * 122, 100));
            var bTheme = IconButton(editOnly, "Theme", "ui_theme", "Tema");
            Place(bTheme, 1, 1, new Vector2(-18 - 3 * 122, -16), new Vector2(110, 100));
            var bNew = IconButton(editOnly, "New", "ui_new", "Yeni");
            Place(bNew, 1, 1, new Vector2(-18 - 2 * 122, -16), new Vector2(110, 100));
            var bOpen = IconButton(editOnly, "Open", "ui_folder", "Aç");
            Place(bOpen, 1, 1, new Vector2(-18 - 122, -16), new Vector2(110, 100));
            var bSave = IconButton(editOnly, "Save", "ui_save", "Kaydet");
            Place(bSave, 1, 1, new Vector2(-18, -16), new Vector2(110, 100));

            var row = new[] { ("Undo", "ui_undo", "Geri"), ("Redo", "ui_redo", "İleri"), ("Grid", "ui_grid", "Izgara"), ("Angle", "ui_angle", "Açı"), ("Fit", "ui_fit", "Sığdır") };
            var rowButtons = new Button[row.Length];
            for (int i = 0; i < row.Length; i++)
            {
                rowButtons[i] = IconButton(editOnly, row[i].Item1, row[i].Item2, row[i].Item3);
                Place(rowButtons[i], 0, 1, new Vector2(18 + i * 122, -124), new Vector2(110, 100), new Vector2(0, 1));
            }
            var bRace = IconButton(editOnly, "Race", "ui_flag", "Yarış");
            Place(bRace, 0, 1, new Vector2(18 + row.Length * 122, -124), new Vector2(110, 100), new Vector2(0, 1));
            var test = Button(top, "Test", Accent);
            Place(test, 1, 1, new Vector2(-18, -124), new Vector2(280, 100));
            var testIcon = Img(R("Icon", test.transform), new Color(0.12f, 0.1f, 0.18f), Spr("ui_play"));
            Anchor(testIcon.rectTransform, 0, 0.5f, 0, 0.5f, new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(56, 56));
            var testLabel = Text(test.transform, "Test", 40, new Color(0.12f, 0.1f, 0.18f), TextAlignmentOptions.Center);
            Anchor(testLabel.rectTransform, 0, 0, 1, 1, new Vector2(0.5f, 0.5f), new Vector2(30, 0), new Vector2(-90, 0));
            testLabel.fontStyle = FontStyles.Bold;

            // ---------- palette ----------
            var pal = R("Palette", safe);
            Anchor(pal, 0, 0, 1, 0, new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(-32, 400));
            Img(pal, Panel);
            pal.gameObject.AddComponent<CanvasGroup>();
            var tabs = R("Tabs", pal);
            Anchor(tabs, 0, 1, 1, 1, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(-28, 76));
            var hl = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            var tabT = Button(tabs, "TabTemplate", BtnBg);
            var tabLabel = Text(tabT.transform, "Kategori", 28, Color.white, TextAlignmentOptions.Center);
            Stretch(tabLabel.rectTransform, 6);
            tabLabel.enableAutoSizing = true; tabLabel.fontSizeMin = 16; tabLabel.fontSizeMax = 28;
            tabLabel.fontStyle = FontStyles.Bold;

            var scroll = ScrollArea(pal, "Items", true, out var content);
            Anchor((RectTransform)scroll.transform, 0, 0, 1, 1, new Vector2(0.5f, 0.5f), new Vector2(0, -50), new Vector2(-16, -118));
            var item = Button(content, "ItemTemplate", BtnBg);
            var le = item.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 196;
            var raw = R("Icon", item.transform).gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            Anchor(raw.rectTransform, 0.5f, 1, 0.5f, 1, new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(180, 180));
            var itemLabel = Text(item.transform, "Parça", 24, Color.white, TextAlignmentOptions.Center);
            Anchor(itemLabel.rectTransform, 0, 0, 1, 0, new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(-12, 62));
            itemLabel.enableAutoSizing = true; itemLabel.fontSizeMin = 16; itemLabel.fontSizeMax = 25;

            var palette = pal.gameObject.AddComponent<PiecePalette>();
            var pso = new SerializedObject(palette);
            pso.FindProperty("editor").objectReferenceValue = ctl;
            pso.FindProperty("tabRow").objectReferenceValue = tabs;
            pso.FindProperty("itemContent").objectReferenceValue = content;
            pso.FindProperty("scroll").objectReferenceValue = scroll;
            pso.FindProperty("tabTemplate").objectReferenceValue = tabT;
            pso.FindProperty("itemTemplate").objectReferenceValue = item;
            pso.ApplyModifiedPropertiesWithoutUndo();

            // ---------- selection toolbar ----------
            var selCtl = new GameObject("SelectionHandles", typeof(RectTransform)).GetComponent<RectTransform>();
            selCtl.SetParent(safe, false);
            selCtl.gameObject.layer = 5;
            var bar = R("Bar", safe);
            bar.anchorMin = bar.anchorMax = Vector2.zero;
            bar.pivot = new Vector2(0.5f, 0.5f);
            bar.sizeDelta = new Vector2(5 * 112 + 4 * 10 + 28, 128);
            Img(bar, Panel);
            var bh = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            bh.padding = new RectOffset(14, 14, 12, 12); bh.spacing = 10;
            bh.childControlWidth = bh.childControlHeight = true; bh.childForceExpandWidth = bh.childForceExpandHeight = true;
            var rotH = Handle(bar, "Rotate", "ui_rotate");
            var sclH = Handle(bar, "Scale", "ui_scale");
            var flipB = IconButton(bar, "Flip", "ui_flip", null);
            var copyB = IconButton(bar, "Copy", "ui_copy", null);
            var delB = IconButton(bar, "Delete", "ui_trash", null);
            delB.image.color = new Color(0.9f, 0.25f, 0.3f, 0.9f);
            var sh = selCtl.gameObject.AddComponent<SelectionHandles>();
            var sso = new SerializedObject(sh);
            sso.FindProperty("editor").objectReferenceValue = ctl;
            sso.FindProperty("bar").objectReferenceValue = bar;
            sso.FindProperty("rotateHandle").objectReferenceValue = rotH;
            sso.FindProperty("scaleHandle").objectReferenceValue = sclH;
            sso.FindProperty("flipButton").objectReferenceValue = flipB;
            sso.FindProperty("copyButton").objectReferenceValue = copyB;
            sso.FindProperty("deleteButton").objectReferenceValue = delB;
            sso.ApplyModifiedPropertiesWithoutUndo();
            bar.gameObject.SetActive(false);

            // ---------- toast ----------
            var toast = R("Toast", safe);
            Anchor(toast, 0.5f, 0, 0.5f, 0, new Vector2(0.5f, 0), new Vector2(0, 440), new Vector2(940, 96));
            Img(toast, new Color(0.05f, 0.05f, 0.08f, 0.9f)).raycastTarget = false;
            var tg = toast.gameObject.AddComponent<CanvasGroup>();
            tg.blocksRaycasts = false; tg.interactable = false;
            var toastText = Text(toast, "", 32, Color.white, TextAlignmentOptions.Center);
            Stretch(toastText.rectTransform, 18);
            toastText.enableAutoSizing = true; toastText.fontSizeMin = 20; toastText.fontSizeMax = 32;

            // ---------- file panel ----------
            var fileCtl = new GameObject("FilePanelController").AddComponent<TrackFilePanel>();
            fileCtl.transform.SetParent(safe, false);
            var dim = R("FilePanel", canvasGo.transform);
            Stretch(dim);
            Img(dim, new Color(0, 0, 0, 0.6f));
            var box = R("Box", dim);
            Anchor(box, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960, 1300));
            Img(box, new Color(0.13f, 0.12f, 0.19f, 1f));
            var title = Text(box, "Parkurlarım", 52, Color.white, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            Anchor(title.rectTransform, 0, 1, 1, 1, new Vector2(0, 1), new Vector2(40, -30), new Vector2(-200, 80));
            var close = IconButton(box, "Close", "ui_close", null);
            Place(close, 1, 1, new Vector2(-26, -26), new Vector2(96, 96));
            var list = ScrollArea(box, "List", false, out var listContent);
            Anchor((RectTransform)list.transform, 0, 0, 1, 1, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(-60, -200));
            var rowT = Button(listContent, "RowTemplate", BtnBg);
            rowT.gameObject.AddComponent<LayoutElement>().preferredHeight = 130;
            var rowName = Text(rowT.transform, "Parkur", 38, Color.white, TextAlignmentOptions.Left);
            Anchor(rowName.rectTransform, 0, 0, 1, 1, new Vector2(0, 0.5f), new Vector2(32, 0), new Vector2(-300, 0));
            rowName.textWrappingMode = TextWrappingModes.NoWrap;
            rowName.overflowMode = TextOverflowModes.Truncate;
            var del = Button(rowT.transform, "Delete", new Color(0.9f, 0.25f, 0.3f, 0.9f));
            Place(del, 1, 0.5f, new Vector2(-20, 0), new Vector2(220, 90), new Vector2(1, 0.5f));
            var delLabel = Text(del.transform, "Sil", 32, Color.white, TextAlignmentOptions.Center);
            Stretch(delLabel.rectTransform, 6);
            delLabel.fontStyle = FontStyles.Bold;
            var empty = Text(box, "Henüz kayıtlı parkur yok.", 34, new Color(1, 1, 1, 0.6f), TextAlignmentOptions.Center);
            Anchor(empty.rectTransform, 0, 0.5f, 1, 0.5f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-80, 80));

            var fso = new SerializedObject(fileCtl);
            fso.FindProperty("editor").objectReferenceValue = ctl;
            fso.FindProperty("root").objectReferenceValue = dim.gameObject;
            fso.FindProperty("listContent").objectReferenceValue = listContent;
            fso.FindProperty("rowTemplate").objectReferenceValue = rowT.gameObject;
            fso.FindProperty("closeButton").objectReferenceValue = close;
            fso.FindProperty("emptyLabel").objectReferenceValue = empty;
            fso.ApplyModifiedPropertiesWithoutUndo();

            // ---------- HUD ----------
            var hud = top.gameObject.AddComponent<EditorHud>();
            var hso = new SerializedObject(hud);
            hso.FindProperty("editor").objectReferenceValue = ctl;
            hso.FindProperty("filePanel").objectReferenceValue = fileCtl;
            hso.FindProperty("nameField").objectReferenceValue = name.GetComponent<TMP_InputField>();
            hso.FindProperty("newButton").objectReferenceValue = bNew;
            hso.FindProperty("openButton").objectReferenceValue = bOpen;
            hso.FindProperty("saveButton").objectReferenceValue = bSave;
            hso.FindProperty("undoButton").objectReferenceValue = rowButtons[0];
            hso.FindProperty("redoButton").objectReferenceValue = rowButtons[1];
            hso.FindProperty("gridButton").objectReferenceValue = rowButtons[2];
            hso.FindProperty("angleButton").objectReferenceValue = rowButtons[3];
            hso.FindProperty("fitButton").objectReferenceValue = rowButtons[4];
            hso.FindProperty("testButton").objectReferenceValue = test;
            hso.FindProperty("raceButton").objectReferenceValue = bRace;
            hso.FindProperty("themeButton").objectReferenceValue = bTheme;
            hso.FindProperty("testLabel").objectReferenceValue = testLabel;
            hso.FindProperty("testIcon").objectReferenceValue = testIcon;
            hso.FindProperty("playSprite").objectReferenceValue = Spr("ui_play");
            hso.FindProperty("stopSprite").objectReferenceValue = Spr("ui_stop");
            hso.FindProperty("editOnlyGroup").objectReferenceValue = editGroup;
            hso.FindProperty("toastText").objectReferenceValue = toastText;
            hso.FindProperty("toastGroup").objectReferenceValue = tg;
            hso.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static RectTransform R(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        internal static void Stretch(RectTransform rt, float inset = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
        }

        internal static void Anchor(RectTransform rt, float minX, float minY, float maxX, float maxY, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(minX, minY); rt.anchorMax = new Vector2(maxX, maxY);
            rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        internal static void Place(Component c, float ax, float ay, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var rt = (RectTransform)c.transform;
            Anchor(rt, ax, ay, ax, ay, pivot ?? new Vector2(ax, ay), pos, size);
        }

        internal static Image Img(RectTransform rt, Color c, Sprite sprite = null)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite ? sprite : _round;
            img.type = sprite ? Image.Type.Simple : Image.Type.Sliced;
            if (!sprite) img.pixelsPerUnitMultiplier = 2f;
            img.preserveAspect = sprite;
            img.color = c;
            return img;
        }

        internal static TextMeshProUGUI Text(Transform parent, string s, float size, Color c, TextAlignmentOptions align)
        {
            var t = R("Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = _font;
            t.text = s;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        internal static Button Button(Transform parent, string name, Color bg)
        {
            var rt = R(name, parent);
            var img = Img(rt, bg);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            cb.disabledColor = new Color(1, 1, 1, 0.35f);
            b.colors = cb;
            return b;
        }

        internal static Button IconButton(Transform parent, string name, string icon, string label)
        {
            var b = Button(parent, name, BtnBg);
            var ic = Img(R("Icon", b.transform), Color.white, Spr(icon));
            ic.raycastTarget = false;
            if (label == null)
            {
                Anchor(ic.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56));
            }
            else
            {
                Anchor(ic.rectTransform, 0.5f, 1, 0.5f, 1, new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(48, 48));
                var t = Text(b.transform, label, 22, Color.white, TextAlignmentOptions.Center);
                Anchor(t.rectTransform, 0, 0, 1, 0, new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(-6, 34));
                t.enableAutoSizing = true; t.fontSizeMin = 14; t.fontSizeMax = 22;
            }
            return b;
        }

        internal static HandleDrag Handle(Transform parent, string name, string icon)
        {
            var rt = R(name, parent);
            Img(rt, new Color(0.35f, 0.6f, 1f, 0.55f));
            var ic = Img(R("Icon", rt), Color.white, Spr(icon));
            ic.raycastTarget = false;
            Anchor(ic.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56));
            return rt.gameObject.AddComponent<HandleDrag>();
        }

        internal static RectTransform InputField(Transform parent, string name)
        {
            var rt = R(name, parent);
            var bg = Img(rt, new Color(1, 1, 1, 0.1f));
            var area = R("Text Area", rt);
            Stretch(area);
            area.offsetMin = new Vector2(24, 8); area.offsetMax = new Vector2(-24, -8);
            area.gameObject.AddComponent<RectMask2D>();
            var ph = Text(area, "Parkur adı", 40, new Color(1, 1, 1, 0.4f), TextAlignmentOptions.Left);
            Stretch(ph.rectTransform);
            ph.fontStyle = FontStyles.Italic;
            var txt = Text(area, "", 40, Color.white, TextAlignmentOptions.Left);
            Stretch(txt.rectTransform);
            txt.fontStyle = FontStyles.Bold;
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = area;
            input.textComponent = txt;
            input.placeholder = ph;
            input.fontAsset = _font;
            input.pointSize = 40;
            input.characterLimit = 32;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.caretColor = Accent;
            input.customCaretColor = true;
            return rt;
        }

        internal static ScrollRect ScrollArea(Transform parent, string name, bool horizontal, out RectTransform content)
        {
            var rt = R(name, parent);
            var sr = rt.gameObject.AddComponent<ScrollRect>();
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            var vp = R("Viewport", rt);
            Stretch(vp);
            vp.gameObject.AddComponent<RectMask2D>();
            content = R("Content", vp);
            if (horizontal)
            {
                Anchor(content, 0, 0, 0, 1, new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
                var h = content.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.padding = new RectOffset(14, 14, 0, 0); h.spacing = 12;
                h.childControlWidth = true; h.childControlHeight = true;
                h.childForceExpandWidth = false; h.childForceExpandHeight = true;
                content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            else
            {
                Anchor(content, 0, 1, 1, 1, new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
                var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
                v.spacing = 14;
                v.childControlWidth = true; v.childControlHeight = true;
                v.childForceExpandWidth = true; v.childForceExpandHeight = false;
                content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            sr.content = content;
            sr.viewport = vp;
            sr.horizontal = horizontal;
            sr.vertical = !horizontal;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 30f;
            return sr;
        }
    }
}
