using MarbleRace.Marbles;
using MarbleRace.Race;
using MarbleRace.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MarbleRace.EditorTools
{
    /// <summary>Builds the Phase 1 sandbox scene: zig-zag course, hopper with gate, 10 marbles, 2.5D camera.</summary>
    public static class Phase1SceneBuilder
    {
        const string P = Phase1Builder.P;
        public const string ScenePath = P + "Scenes/Sandbox_Phase1.unity";
        public const float CameraPitch = 30f;
        const float WallX = 2.75f;

        static Transform _course;

        [MenuItem("MarbleRace/Phase 1/Build Sandbox Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var frameMat = AssetDatabase.LoadAssetAtPath<Material>(P + "Materials/M_Frame.mat");
            var backMat = LoadOrMakeBackdropMat();
            var pmWall = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(P + "Physics/PM_Wall.physicsMaterial2D");
            int trackLayer = LayerMask.NameToLayer("Track");

            // ---------- lighting ----------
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

            // ---------- course ----------
            _course = new GameObject("Course").transform;
            // Every row's high end touches a side wall (no gap to fall through);
            // the low end leaves a ~1.5 gap where marbles drop to the next row.
            float y = 4.2f;
            float rightStart = WallX - 0.05f, leftStart = -WallX + 0.05f;
            Vector2 a = new Vector2(rightStart, y);
            a = Place("slant-long-b", -1, a);
            a = Place("slant-long-a", -1, a);

            a = new Vector2(leftStart, a.y - 1.0f);
            a = Place("slant-long-c", +1, a);
            a = Place("slant-long-a", +1, a);

            a = new Vector2(rightStart, a.y - 1.0f);
            a = Place("wave-b", -1, a, tiltDeg: 8f);

            a = new Vector2(leftStart, a.y - 1.0f);
            a = Place("slant-long-b", +1, a);
            a = Place("slant-a", +1, a);
            a = Place("slant-a", +1, a);

            // finish basin: flat floor closed at both ends
            float basinY = a.y - 1.2f;
            Vector2 b = new Vector2(-1.5f, basinY);
            Place("end-rounded", +1, b, alignExit: true);          // wall on the left
            for (int i = 0; i < 3; i++) b = Place("straight", +1, b);
            Place("end-rounded", -1, b, alignExit: true);          // wall on the right

            // ---------- side walls ----------
            float top = 7.4f, bottom = basinY - 0.6f;
            Wall("Wall_L", -WallX, top, bottom, frameMat, pmWall, trackLayer);
            Wall("Wall_R", WallX, top, bottom, frameMat, pmWall, trackLayer);

            // ---------- hopper ----------
            var hopper = new GameObject("SpawnHopper").transform;
            float hopperBottom = y + 0.45f;
            // wide enough for 50 marbles (9 columns x 7 rows)
            float hopperLeft = -1.15f;
            hopper.position = new Vector3((hopperLeft + WallX) * 0.5f, (hopperBottom + top) * 0.5f, 0f);
            Wall("Hopper_L", hopperLeft - 0.05f, top, hopperBottom, frameMat, pmWall, trackLayer).SetParent(hopper);
            var gate = Box("Gate", new Vector2((hopperLeft + WallX) * 0.5f, hopperBottom - 0.05f), new Vector2(WallX - hopperLeft + 0.1f, 0.1f), frameMat, pmWall, trackLayer);
            gate.SetParent(hopper);
            var spawnArea = hopper.gameObject.AddComponent<SpawnArea>();
            var saSo = new SerializedObject(spawnArea);
            saSo.FindProperty("size").vector2Value = new Vector2(WallX - hopperLeft - 0.12f, top - hopperBottom);
            saSo.FindProperty("gate").objectReferenceValue = gate.GetComponent<Collider2D>();
            saSo.FindProperty("gateVisual").objectReferenceValue = gate.GetComponent<Renderer>();
            saSo.ApplyModifiedPropertiesWithoutUndo();

            // ---------- spawner + race starter ----------
            var spawner = new GameObject("MarbleSpawner").AddComponent<MarbleSpawner>();
            var marblesRoot = new GameObject("Marbles").transform;
            var spSo = new SerializedObject(spawner);
            spSo.FindProperty("marblePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Marble>(P + "Prefabs/Marbles/Marble.prefab");
            spSo.FindProperty("labelPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MarbleLabel>(P + "Prefabs/Marbles/MarbleLabel.prefab");
            spSo.FindProperty("icons").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MarbleRace.Data.MarbleIconLibrary>(P + "ScriptableObjects/MarbleIconLibrary.asset");
            spSo.FindProperty("container").objectReferenceValue = marblesRoot;
            spSo.ApplyModifiedPropertiesWithoutUndo();

            var starter = new GameObject("RaceStarter").AddComponent<SandboxRaceStarter>();
            var so = new SerializedObject(starter);
            so.FindProperty("spawner").objectReferenceValue = spawner;
            so.FindProperty("spawnArea").objectReferenceValue = spawnArea;
            so.FindProperty("defaults").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MarbleRace.Data.MarbleDefaults>(P + "ScriptableObjects/MarbleDefaults.asset");
            so.FindProperty("demoCount").intValue = int.Parse(EditorUtil.Arg("-marbles", "16"));
            var photos = so.FindProperty("demoPhotos");
            var photoPaths = new[] { "demo_sample", "demo_varA", "demo_varC" };
            photos.arraySize = photoPaths.Length;
            for (int i = 0; i < photoPaths.Length; i++)
                photos.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(P + "Sprites/DemoPhotos/" + photoPaths[i] + ".png");
            so.ApplyModifiedPropertiesWithoutUndo();

            // ---------- backdrop + camera ----------
            var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            back.name = "Backdrop";
            Object.DestroyImmediate(back.GetComponent<Collider>());
            back.transform.position = new Vector3(0f, (top + bottom) * 0.5f, 0.75f);
            back.transform.localScale = new Vector3(12f, 20f, 1f);
            back.GetComponent<Renderer>().sharedMaterial = backMat;

            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.13f, 0.12f, 0.18f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 60f;
            FrameCamera(cam, (top + bottom) * 0.5f, top - bottom);
            cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().antialiasing =
                UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("SANDBOX BUILT " + ScenePath);
        }

        /// <summary>Orthographic, pitched down so we can see into the channels; framed for a 9:16 screen.</summary>
        public static void FrameCamera(Camera cam, float centerY, float height)
        {
            var rot = Quaternion.Euler(CameraPitch, 0f, 0f);
            cam.transform.rotation = rot;
            cam.transform.position = new Vector3(0f, centerY, 0f) - rot * Vector3.forward * 25f;
            float aspect = 9f / 16f;
            float byHeight = height * Mathf.Cos(CameraPitch * Mathf.Deg2Rad) * 0.5f + 0.3f;
            float byWidth = (WallX * 2f + 0.4f) / aspect * 0.5f;
            cam.orthographicSize = Mathf.Max(byHeight, byWidth);
        }

        /// <summary>Places a piece so its entry (or exit) sits on the anchor, travelling in dir (+1 = right).</summary>
        static Vector2 Place(string id, int dir, Vector2 anchor, bool alignExit = false, float tiltDeg = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(P + "Prefabs/TrackPieces/Piece_" + id + ".prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _course);
            var piece = go.GetComponent<TrackPiece>();
            int native = piece.ExitPoint.x >= piece.EntryPoint.x ? 1 : -1;
            float sx = native == dir ? 1f : -1f;
            go.transform.localScale = new Vector3(sx, 1f, 1f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, tiltDeg);
            Vector2 local = alignExit ? piece.ExitPoint : piece.EntryPoint;
            Vector2 offset = MarbleRace.Core.RaceRandom.Rotate(new Vector2(local.x * sx, local.y), tiltDeg);
            go.transform.position = new Vector3(anchor.x - offset.x, anchor.y - offset.y, 0f);
            return piece.WorldExit;
        }

        static Transform Wall(string name, float x, float top, float bottom, Material mat, PhysicsMaterial2D pm, int layer)
            => Box(name, new Vector2(x, (top + bottom) * 0.5f), new Vector2(0.1f, top - bottom), mat, pm, layer);

        static Transform Box(string name, Vector2 center, Vector2 size, Material mat, PhysicsMaterial2D pm, int layer)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<BoxCollider>());
            go.transform.position = new Vector3(center.x, center.y, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var c = go.AddComponent<BoxCollider2D>();
            c.sharedMaterial = pm;
            go.layer = layer;
            return go.transform;
        }

        static Material LoadOrMakeBackdropMat()
        {
            const string path = P + "Materials/M_Backdrop.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(0.24f, 0.22f, 0.32f));
            m.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
