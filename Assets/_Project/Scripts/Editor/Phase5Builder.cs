using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MarbleRace.Data;
using MarbleRace.Scenery;
using MarbleRace.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using P3 = MarbleRace.EditorTools.Phase3Builder;

namespace MarbleRace.EditorTools
{
    /// <summary>
    /// Themed tracks: imports the Kenney scenery kits, makes height-normalised decor prefabs, the
    /// themes (sky, light, ground, mountains, decor, weather), six themed sample tracks, and rebuilds
    /// both scenes with an EnvironmentBuilder. MarbleRace.EditorTools.Phase5Builder.Build
    /// </summary>
    public static class Phase5Builder
    {
        const string P = Phase1Builder.P;
        const string TP = "Assets/ThirdParty/";
        const string ThemeDir = P + "ScriptableObjects/Themes/";
        const string LibraryPath = ThemeDir + "ThemeLibrary.asset";
        const string DecorDir = P + "Prefabs/Decor/";
        const string EnvMatDir = P + "Materials/Environment/";
        const string EnvTexDir = P + "Sprites/Environment/";
        static readonly StringBuilder Log = new StringBuilder();

        static readonly (string folder, string tag)[] Kits =
        {
            ("KenneyNatureKit", "nat"), ("KenneyHolidayKit", "hol"), ("KenneyPirateKit", "pir"),
            ("KenneyCityCommercial", "com"), ("KenneyCitySuburban", "sub"), ("KenneyCityRoads", "road"), ("KenneyMiniForest", "for"),
        };

        [MenuItem("MarbleRace/Phase 5/Build Themes + Scenes")]
        public static void Build()
        {
            AgentBridge.EnsureSceneSafe();
            Log.Clear();
            ImportKits();
            EditorUtil.EnsureFolder(ThemeDir.TrimEnd('/'));
            EditorUtil.EnsureFolder(DecorDir.TrimEnd('/'));
            EditorUtil.EnsureFolder(EnvMatDir.TrimEnd('/'));
            EditorUtil.EnsureFolder(EnvTexDir.TrimEnd('/'));
            BuildThemes();
            BuildTracks();
            AssetDatabase.SaveAssets();
            Phase4Builder.ImportNewIcons();
            P3.BuildScene();
            Phase4Builder.BuildScene();
            Debug.Log("PHASE5 BUILT\n" + Log);
        }

        /// <summary>Called by the scene builders: the scenery root of a scene.</summary>
        public static EnvironmentBuilder AddEnvironment(Camera cam, Light sun, params GameObject[] studioOnly)
        {
            var env = new GameObject("Environment").AddComponent<EnvironmentBuilder>();
            var so = new SerializedObject(env);
            so.FindProperty("library").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ThemeLibrary>(LibraryPath);
            so.FindProperty("cam").objectReferenceValue = cam;
            so.FindProperty("sun").objectReferenceValue = sun;
            var arr = so.FindProperty("studioOnly");
            arr.arraySize = studioOnly.Length;
            for (int i = 0; i < studioOnly.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = studioOnly[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return env;
        }

        // ================================================================== import

        static void ImportKits()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            int changed = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var (folder, _) in Kits)
                {
                    foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { TP + folder }))
                    {
                        var path = AssetDatabase.GUIDToAssetPath(guid);
                        if (AssetImporter.GetAtPath(path) is not ModelImporter mi) continue;
                        if (mi.isReadable && !mi.importAnimation && !mi.importCameras && !mi.importLights && mi.animationType == ModelImporterAnimationType.None) continue;
                        mi.isReadable = true;           // runtime static batching
                        mi.importAnimation = false;
                        mi.animationType = ModelImporterAnimationType.None;
                        mi.importCameras = false;
                        mi.importLights = false;
                        mi.importBlendShapes = false;
                        mi.SaveAndReimport();
                        changed++;
                    }
                    foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TP + folder }))
                    {
                        var path = AssetDatabase.GUIDToAssetPath(guid);
                        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                        if (ti.filterMode == FilterMode.Point && !ti.mipmapEnabled) continue;
                        ti.filterMode = FilterMode.Point;   // Kenney colour atlas
                        ti.mipmapEnabled = false;
                        ti.SaveAndReimport();
                    }
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            Log.AppendLine($"kits: {changed} models reimported");
        }

        /// <summary>Decor prefab: the model scaled to 1 unit tall, standing on y=0, centred in x/z.</summary>
        static GameObject Decor(string tag, string model)
        {
            var kit = Kits.First(k => k.tag == tag).folder;
            string path = DecorDir + tag + "_" + model + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing;
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(TP + kit + "/Models/" + model + ".fbx");
            if (!fbx) { Log.AppendLine("  missing model " + kit + "/" + model); return null; }
            var root = new GameObject(tag + "_" + model);
            var m = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            m.transform.SetParent(root.transform, false);
            foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var rs = m.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) { Object.DestroyImmediate(root); Log.AppendLine("  no renderer " + model); return null; }
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float k = b.size.y > 0.001f ? 1f / b.size.y : 1f;
            m.transform.localScale = Vector3.one * k;
            m.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z) * k;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject[] D(string tag, params string[] models) =>
            models.Select(m => Decor(tag, m)).Where(g => g).ToArray();

        static string[] Seq(string prefix, string letters, string suffix = "") =>
            letters.Select(c => prefix + c + suffix).ToArray();

        // ================================================================== materials

        static Material Lit(string name, Color c, float smooth = 0.1f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = EditorUtil.LoadOrCreate(EnvMatDir + name + ".mat", () => new Material(shader));
            m.shader = shader;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Unlit, unfogged, alpha-blended (sky quad, weather particles).</summary>
        static Material Sprite(string name, Texture2D tex)
        {
            var shader = Shader.Find("Sprites/Default");
            var m = EditorUtil.LoadOrCreate(EnvMatDir + name + ".mat", () => new Material(shader));
            m.shader = shader;
            m.mainTexture = tex;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D SaveTex(string name, int w, int h, System.Func<int, int, Color> px, bool clamp = true)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) tex.SetPixel(x, y, px(x, y));
            tex.Apply();
            string path = EnvTexDir + name + ".png";
            File.WriteAllBytes(Path.GetFullPath(path), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Sky(string id, Color top, Color horizon)
        {
            var tex = SaveTex("sky_" + id, 4, 256, (x, y) =>
            {
                float t = y / 255f;
                return Color.Lerp(horizon, top, Mathf.SmoothStep(0f, 1f, Mathf.Pow(t, 0.8f)));
            });
            return Sprite("M_Sky_" + id, tex);
        }

        static Texture2D _dot, _leaf;

        static void WeatherTextures()
        {
            _dot = SaveTex("fx_dot", 64, 64, (x, y) =>
            {
                float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 32f;
                float a = Mathf.Clamp01(1f - d);
                return new Color(1, 1, 1, a * a * (3 - 2 * a));
            });
            _leaf = SaveTex("fx_leaf", 64, 64, (x, y) =>
            {
                // pointed oval with a centre vein
                float u = (x - 31.5f) / 32f, v = (y - 31.5f) / 32f;
                float w = 0.48f * (1f - v * v);
                float edge = Mathf.Clamp01((w - Mathf.Abs(u)) * 20f) * (Mathf.Abs(v) < 0.95f ? 1 : 0);
                float vein = Mathf.Abs(u) < 0.03f ? 0.75f : 1f;
                return new Color(vein, vein, vein, edge);
            });
        }

        // ================================================================== themes

        static TrackTheme Theme(string id, string display)
        {
            var t = EditorUtil.LoadOrCreate(ThemeDir + "Theme_" + id + ".asset", ScriptableObject.CreateInstance<TrackTheme>);
            t.id = id;
            t.displayName = display;
            t.decor = new List<DecorGroup>();
            t.stripes = new GroundStripe[0];
            t.water = null; t.waterFrom = -1f;
            t.mountain = t.mountainCap = t.cloud = null;
            t.mountains = t.clouds = 0;
            t.weather = WeatherKind.None;
            t.fogNear = 0.55f; t.fogFar = 1.5f;
            return t;
        }

        static void SkyLight(TrackTheme t, Color top, Color horizon, Color sun, float intensity, Vector3 euler, Color amb, Color eq, Color gr)
        {
            t.skyMaterial = Sky(t.id, top, horizon);
            t.horizon = horizon; t.fogColor = horizon;
            t.sunColor = sun; t.sunIntensity = intensity; t.sunEuler = euler;
            t.ambientSky = amb; t.ambientEquator = eq; t.ambientGround = gr;
        }

        static DecorGroup G(string name, GameObject[] prefabs, float density, float hMin, float hMax, float d0 = 0f, float d1 = 1f,
                            float spacing = 0.7f, bool front = false, bool shadows = true)
            => new DecorGroup { name = name, prefabs = prefabs, density = density, scale = new Vector2(hMin, hMax), depth = new Vector2(d0, d1),
                                minSpacing = spacing, front = front, castShadows = shadows };

        static DecorGroup Rows(string name, GameObject[] prefabs, float spacing, float hMin, float hMax, float d0, float d1, float rowGap, float footprint)
            => new DecorGroup { name = name, prefabs = prefabs, layout = DecorLayout.Rows, density = spacing, scale = new Vector2(hMin, hMax),
                                depth = new Vector2(d0, d1), rowGap = rowGap, minSpacing = footprint, yaw = 180f, randomYaw = false };

        static void BuildThemes()
        {
            WeatherTextures();
            var dotWhite = Sprite("M_Fx_Dot", _dot);
            var leaf = Sprite("M_Fx_Leaf", _leaf);
            var cloud = Lit("M_Cloud", new Color(1f, 1f, 1f), 0f);
            var cloudWarm = Lit("M_CloudWarm", new Color(1f, 0.88f, 0.84f), 0f);
            var snowCap = Lit("M_MountainSnow", new Color(0.97f, 0.98f, 1f), 0.2f);
            var themes = new List<TrackTheme>();

            // ---------------------------------------------------------- sunny meadow
            var t = Theme("meadow", "Güneşli Çayır");
            SkyLight(t, new Color(0.33f, 0.6f, 0.95f), new Color(0.8f, 0.9f, 0.98f), new Color(1f, 0.97f, 0.9f), 1.25f, new Vector3(50, -30, 0),
                     new Color(0.75f, 0.82f, 0.95f), new Color(0.62f, 0.7f, 0.62f), new Color(0.4f, 0.45f, 0.3f));
            t.ground = Lit("M_Ground_Meadow", new Color(0.47f, 0.72f, 0.33f));
            t.mountain = Lit("M_Mountain_Meadow", new Color(0.42f, 0.6f, 0.55f)); t.mountainCap = snowCap;
            t.mountains = 12; t.mountainHeight = new Vector2(3.5f, 6.5f);
            t.cloud = cloud; t.clouds = 10;
            t.decor.Add(G("trees", D("nat", "tree_default", "tree_oak", "tree_fat", "tree_detailed", "tree_tall", "tree_simple", "tree_small"), 0.35f, 1.8f, 3.0f, spacing: 0.7f));
            t.decor.Add(G("camp", D("nat", "tent_detailedOpen", "log_stack", "stump_round", "campfire_stones"), 0.04f, 0.6f, 1.1f, 0.1f, 0.8f, 1.2f));
            t.decor.Add(G("bushes", D("nat", "plant_bush", "plant_bushLarge", "plant_bushDetailed", "plant_bushSmall"), 0.6f, 0.5f, 0.9f, spacing: 0.8f));
            t.decor.Add(G("rocks", D("nat", "rock_smallA", "rock_smallB", "rock_smallC", "rock_largeA", "rock_largeB"), 0.2f, 0.3f, 0.8f, spacing: 1f));
            t.decor.Add(G("flowers", D("nat", Seq("flower_purple", "ABC").Concat(Seq("flower_red", "ABC")).Concat(Seq("flower_yellow", "ABC")).ToArray()), 2.2f, 0.3f, 0.5f, spacing: 0.6f, front: true, shadows: false));
            t.decor.Add(G("grass", D("nat", "grass", "grass_large", "grass_leafs", "grass_leafsLarge"), 2.4f, 0.25f, 0.45f, spacing: 0.6f, front: true, shadows: false));
            t.weather = WeatherKind.Pollen; t.weatherMaterial = dotWhite; t.weatherColor = new Color(1f, 0.95f, 0.6f, 0.85f); t.weatherRate = 22f;
            Done(t, themes);

            // ---------------------------------------------------------- snowy peak
            t = Theme("snow", "Karlı Zirve");
            SkyLight(t, new Color(0.5f, 0.64f, 0.84f), new Color(0.88f, 0.92f, 0.97f), new Color(1f, 0.97f, 0.95f), 1.15f, new Vector3(40, -40, 0),
                     new Color(0.82f, 0.87f, 0.97f), new Color(0.72f, 0.76f, 0.86f), new Color(0.6f, 0.62f, 0.72f));
            t.ground = Lit("M_Ground_Snow", new Color(0.93f, 0.95f, 0.99f), 0.25f);
            t.mountain = Lit("M_Mountain_Snow", new Color(0.52f, 0.58f, 0.72f)); t.mountainCap = snowCap;
            t.mountains = 12; t.mountainHeight = new Vector2(4.5f, 8f);
            t.cloud = cloud; t.clouds = 5;
            t.decor.Add(G("pines", D("hol", "tree-snow-a", "tree-snow-b", "tree-snow-c"), 0.5f, 2.0f, 3.6f, spacing: 0.6f));
            t.decor.Add(G("xmas", D("hol", "tree-decorated-snow"), 0.03f, 2.4f, 2.8f, 0.05f, 0.6f, 0.8f));
            t.decor.Add(G("snowmen", D("hol", "snowman", "snowman-hat", "reindeer", "sled", "lantern"), 0.08f, 0.6f, 1.1f, 0f, 0.6f, 1f));
            t.decor.Add(G("rocks", D("hol", "rocks-large", "rocks-medium", "rocks-small"), 0.15f, 0.4f, 0.9f, spacing: 1.2f));
            t.decor.Add(G("drifts", D("hol", "snow-pile", "snow-bunker", "snow-flat"), 0.3f, 0.3f, 0.6f, spacing: 1f, front: true, shadows: false));
            t.decor.Add(G("presents", D("hol", "present-a-cube", "present-b-cube", "present-a-round", "present-b-rectangle"), 0.06f, 0.25f, 0.4f, 0f, 0.4f, 0.6f, front: true));
            t.weather = WeatherKind.Snow; t.weatherMaterial = dotWhite; t.weatherColor = new Color(1f, 1f, 1f, 0.9f); t.weatherRate = 70f;
            Done(t, themes);

            // ---------------------------------------------------------- desert
            t = Theme("desert", "Çöl Vadisi");
            SkyLight(t, new Color(0.38f, 0.6f, 0.9f), new Color(0.98f, 0.86f, 0.66f), new Color(1f, 0.9f, 0.75f), 1.35f, new Vector3(55, -20, 0),
                     new Color(0.95f, 0.85f, 0.75f), new Color(0.85f, 0.7f, 0.55f), new Color(0.6f, 0.45f, 0.35f));
            t.ground = Lit("M_Ground_Desert", new Color(0.93f, 0.77f, 0.5f));
            t.mountain = Lit("M_Mountain_Desert", new Color(0.82f, 0.5f, 0.32f));
            t.mountains = 10; t.mountainHeight = new Vector2(2.5f, 5f);
            t.cloud = cloud; t.clouds = 2;
            t.decor.Add(G("cactus", D("nat", "cactus_tall", "cactus_short"), 0.3f, 1.1f, 2.3f, spacing: 0.8f));
            t.decor.Add(G("spires", D("nat", Seq("rock_tall", "ABCDEFGHIJ")), 0.1f, 1.4f, 3.2f, 0.15f, 1f, 1.4f));
            t.decor.Add(G("ruins", D("nat", "statue_obelisk", "statue_column", "statue_columnDamaged", "statue_head", "statue_block"), 0.02f, 1.2f, 2.6f, 0.1f, 0.9f, 1.4f));
            t.decor.Add(G("sandrocks", D("pir", "rocks-sand-a", "rocks-sand-b", "rocks-sand-c"), 0.25f, 0.4f, 0.9f, spacing: 1f, front: true));
            t.decor.Add(G("scrub", D("pir", "patch-sand-foliage", "grass-plant"), 0.4f, 0.25f, 0.45f, spacing: 0.8f, front: true, shadows: false));
            t.weather = WeatherKind.Dust; t.weatherMaterial = dotWhite; t.weatherColor = new Color(0.98f, 0.85f, 0.62f, 0.6f); t.weatherRate = 30f;
            Done(t, themes);

            // ---------------------------------------------------------- seaside
            t = Theme("seaside", "Sahil Koşusu");
            SkyLight(t, new Color(0.28f, 0.62f, 0.95f), new Color(0.85f, 0.94f, 0.99f), new Color(1f, 0.97f, 0.9f), 1.3f, new Vector3(50, -25, 0),
                     new Color(0.75f, 0.85f, 0.95f), new Color(0.65f, 0.75f, 0.75f), new Color(0.55f, 0.5f, 0.4f));
            t.ground = Lit("M_Ground_Sand", new Color(0.96f, 0.86f, 0.62f));
            t.water = Lit("M_Water", new Color(0.15f, 0.55f, 0.8f), 0.9f); t.waterFrom = 0.3f;
            t.mountain = Lit("M_Island", new Color(0.32f, 0.58f, 0.42f));
            t.mountains = 4; t.mountainHeight = new Vector2(1.8f, 3.2f);
            t.cloud = cloud; t.clouds = 9;
            t.decor.Add(G("palms", D("pir", "palm-straight", "palm-bend", "palm-detailed-straight", "palm-detailed-bend"), 0.3f, 2.2f, 3.4f, spacing: 0.7f));
            t.decor.Add(G("rocks", D("pir", "rocks-sand-a", "rocks-sand-b", "rocks-sand-c", "rocks-a", "rocks-b"), 0.25f, 0.4f, 1f, spacing: 1f, front: true));
            t.decor.Add(G("loot", D("pir", "chest", "barrel", "crate", "crate-bottles", "bottle-large"), 0.06f, 0.3f, 0.55f, spacing: 0.7f, front: true));
            t.decor.Add(G("grass", D("pir", "patch-grass-foliage", "grass-plant", "grass-patch"), 0.35f, 0.3f, 0.5f, spacing: 0.8f, shadows: false));
            var boats = G("boats", D("pir", "boat-row-small", "boat-row-large"), 0.03f, 0.6f, 1f, 0f, 1f, 1.5f); boats.onWater = true; t.decor.Add(boats);
            var ships = G("ships", D("pir", "ship-small", "ship-medium", "ship-large", "ship-pirate-small", "ship-wreck"), 0.012f, 2.6f, 4.5f, 0f, 1f, 4f); ships.onWater = true; t.decor.Add(ships);
            Done(t, themes);

            // ---------------------------------------------------------- city at sunset
            t = Theme("city", "Şehir Turu");
            SkyLight(t, new Color(0.36f, 0.42f, 0.76f), new Color(0.99f, 0.76f, 0.56f), new Color(1f, 0.82f, 0.62f), 1.2f, new Vector3(28, -50, 0),
                     new Color(0.75f, 0.7f, 0.88f), new Color(0.82f, 0.66f, 0.6f), new Color(0.4f, 0.38f, 0.42f));
            t.ground = Lit("M_Ground_City", new Color(0.46f, 0.55f, 0.42f));
            var road = Lit("M_Road", new Color(0.24f, 0.24f, 0.27f));
            var walk = Lit("M_Sidewalk", new Color(0.72f, 0.7f, 0.68f));
            t.stripes = new[]
            {
                new GroundStripe { depth = 0.0f, width = 2.6f, material = walk }, new GroundStripe { depth = 0.0f, width = 1.8f, material = road },
                new GroundStripe { depth = 0.3f, width = 2.6f, material = walk }, new GroundStripe { depth = 0.3f, width = 1.8f, material = road },
                new GroundStripe { depth = 0.58f, width = 2.6f, material = walk }, new GroundStripe { depth = 0.58f, width = 1.8f, material = road },
            };
            t.cloud = cloudWarm; t.clouds = 6;
            t.decor.Add(Rows("houses", D("sub", Seq("building-type-", "abcdefghijklmnopqrstu")), 2.4f, 1.5f, 2.1f, 0.1f, 0.22f, 2.6f, 1.6f));
            t.decor.Add(Rows("shops", D("com", Seq("building-", "abcdefghijklmn")), 2.3f, 2.4f, 3.8f, 0.38f, 0.5f, 2.6f, 1.6f));
            t.decor.Add(Rows("towers", D("com", Seq("building-skyscraper-", "abcde")), 2.5f, 5f, 9f, 0.68f, 0.8f, 2.8f, 1.6f));
            t.decor.Add(Rows("skyline", D("com", Seq("low-detail-building-", "abcdefghijklmn").Concat(new[] { "low-detail-building-wide-a", "low-detail-building-wide-b" }).ToArray()), 2.2f, 4f, 8f, 0.88f, 1f, 2.4f, 1.4f));
            t.decor.Add(G("trees", D("sub", "tree-large", "tree-small"), 0.25f, 1f, 1.8f, 0f, 0.6f, 0.8f));
            t.decor.Add(G("planters", D("sub", "planter"), 0.08f, 0.3f, 0.45f, 0f, 0.3f, 0.6f, front: true));
            var lamps = Rows("lamps", D("road", "light-square", "light-curved"), 3.2f, 1.2f, 1.4f, 0.04f, 0.04f, 10f, 0.4f); t.decor.Insert(0, lamps);
            Done(t, themes);

            // ---------------------------------------------------------- forest
            t = Theme("forest", "Orman Patikası");
            SkyLight(t, new Color(0.45f, 0.65f, 0.76f), new Color(0.74f, 0.84f, 0.78f), new Color(1f, 0.95f, 0.8f), 1.05f, new Vector3(45, -35, 0),
                     new Color(0.6f, 0.72f, 0.66f), new Color(0.45f, 0.56f, 0.45f), new Color(0.3f, 0.32f, 0.25f));
            t.fogNear = 0.42f; t.fogFar = 1.25f;
            t.ground = Lit("M_Ground_Forest", new Color(0.3f, 0.48f, 0.25f));
            t.mountain = Lit("M_Mountain_Forest", new Color(0.24f, 0.42f, 0.34f));
            t.mountains = 11; t.mountainHeight = new Vector2(3.5f, 6.5f);
            t.cloud = cloud; t.clouds = 4;
            t.decor.Add(G("pines", D("nat", new[] { "tree_pineTallA", "tree_pineTallB", "tree_pineTallC", "tree_pineTallD", "tree_pineTallA_detailed", "tree_pineTallB_detailed",
                                                     "tree_pineRoundA", "tree_pineRoundC", "tree_pineRoundE", "tree_pineDefaultA", "tree_pineDefaultB" }), 0.9f, 2.2f, 4.2f, spacing: 0.55f));
            t.decor.Add(G("dark", D("nat", "tree_detailed_dark", "tree_cone_dark", "tree_tall_dark", "tree_fat_fall", "tree_oak_fall"), 0.2f, 2.0f, 3.4f, spacing: 0.6f));
            t.decor.Add(G("camp", D("nat", "tent_smallOpen", "campfire_logs", "log_stack"), 0.03f, 0.6f, 1f, 0.05f, 0.5f, 1.2f));
            t.decor.Add(G("logs", D("nat", "stump_old", "stump_round", "log", "log_large", "stump_oldTall"), 0.15f, 0.35f, 0.7f, spacing: 0.9f, front: true));
            t.decor.Add(G("mushrooms", D("nat", "mushroom_red", "mushroom_redGroup", "mushroom_tan", "mushroom_tanGroup", "mushroom_redTall"), 0.45f, 0.25f, 0.45f, spacing: 0.5f, front: true, shadows: false));
            t.decor.Add(G("bushes", D("nat", "plant_bush", "plant_bushLarge", "plant_bushDetailed"), 0.5f, 0.5f, 0.9f, spacing: 0.8f));
            t.decor.Add(G("ferns", D("nat", "grass_leafs", "grass_leafsLarge", "plant_flatTall"), 1.2f, 0.3f, 0.5f, spacing: 0.6f, front: true, shadows: false));
            t.weather = WeatherKind.Leaves; t.weatherMaterial = leaf; t.weatherColor = new Color(0.55f, 0.78f, 0.3f, 1f); t.weatherRate = 16f;
            Done(t, themes);

            var lib = EditorUtil.LoadOrCreate(LibraryPath, ScriptableObject.CreateInstance<ThemeLibrary>);
            lib.themes = themes;
            EditorUtility.SetDirty(lib);
            Log.AppendLine($"themes: {themes.Count}");
        }

        static void Done(TrackTheme t, List<TrackTheme> list)
        {
            EditorUtility.SetDirty(t);
            list.Add(t);
            Log.AppendLine($"  {t.id}: " + string.Join(", ", t.decor.Select(g => $"{g.name}={g.prefabs.Length}")));
        }

        // ================================================================== tracks

        static float RX => P3.WallX - 0.05f;

        struct Pc
        {
            public string id; public float deg, scale;
            public Pc(string id, float deg = 0f, float scale = 1f) { this.id = id; this.deg = deg; this.scale = scale; }
        }

        /// <summary>One row from the wall on its high side, rolling in dir. Returns the low end.</summary>
        static Vector2 Row(int dir, float y, params Pc[] pieces)
        {
            Vector2 a = new Vector2(dir < 0 ? RX : -RX, y);
            foreach (var p in pieces) a = P3.Chain(p.id, a, dir, -dir * p.deg, p.scale);
            return a;
        }

        static Pc S(string id) => new Pc(id);
        static Pc T(string id, float deg, float scale = 1f) => new Pc(id, deg, scale);
        static void Bumper(Vector2 end, int dir) => P3.Put("bumper", new Vector2(end.x + dir * 0.7f, end.y - 0.65f));
        static void Spinner(Vector2 end, int dir, string id = "spinner-two") => P3.Put(id, new Vector2(end.x - dir * 0.25f, end.y - 0.75f));

        static void Start(float firstRowY) => P3.Put("spawn", new Vector2(1.05f, firstRowY + 1.85f), 0, 1.8f, 1.1f);

        static void Finish(Vector2 last, float top, string name, string file, string theme)
        {
            float basinY = last.y - 1.1f;
            // the basin spans the whole width so a drop at either wall lands in it
            Vector2 b = new Vector2(-1.72f, basinY);
            P3.Chain("end-rounded", b, +1, alignExit: true);
            for (int i = 0; i < 3; i++) b = P3.Chain("straight", b, +1);
            b = P3.Chain("straight", b, +1, 0f, 0.45f);
            P3.Chain("end-rounded", b, -1, alignExit: true);
            float bottom = basinY - 0.4f, h = top - bottom;
            // a wall piece is at most 12 tall (max scale 6): stack segments
            int n = Mathf.CeilToInt(h / 11.5f);
            float seg = h / n;
            for (int i = 0; i < n; i++)
            {
                float cy = bottom + seg * (i + 0.5f);
                P3.Put("wall", new Vector2(-P3.WallX - 0.1f, cy), 0, 1f, seg / 2f);
                P3.Put("wall", new Vector2(P3.WallX + 0.1f, cy), 0, 1f, seg / 2f);
            }
            P3.WriteTrack(name, P + "Resources/Tracks/" + file + ".json", theme);
            Log.AppendLine($"  track {name}: {P3._chainRoot.childCount} pieces, height {h:0.0}");
            TrackBuilder.Clear(P3._chainRoot);
        }

        static void BuildTracks()
        {
            P3._cat = AssetDatabase.LoadAssetAtPath<TrackPieceCatalog>(P + "ScriptableObjects/TrackPieceCatalog.asset");
            var stage = EditorSceneManager.NewPreviewScene();
            var rootGo = new GameObject("Track");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(rootGo, stage);
            P3._chainRoot = rootGo.transform;
            float y0 = 4.3f, top = y0 + 1.85f + 2.45f;
            Vector2 a;

            // ---------- 1. sunny meadow: an easy warm-up ----------
            Start(y0);
            a = Row(-1, y0, S("slant-long-b"), S("slant-long-a")); Bumper(a, -1);
            a = Row(+1, a.y - 1.6f, T("slant-a", 4), T("wave-a", 8, 0.75f)); Spinner(a, +1);
            a = Row(-1, a.y - 1.7f, S("slant-long-b"), T("straight", 5), S("slant-a"));
            a = Row(+1, a.y - 1.4f, T("boost", 4), S("slant-long-a"), S("slant-a")); Bumper(a, +1);
            a = Row(-1, a.y - 1.6f, S("slant-long-a"), T("gate", 6), S("slant-a"));
            a = Row(+1, a.y - 1.1f, T("wave-a", 8, 0.75f), T("finish", 6));
            Finish(a, top, "Güneşli Çayır", "a1-gunesli-cayir", "meadow");

            // ---------- 2. snowy peak: long and fast ----------
            Start(y0);
            a = Row(-1, y0, S("slant-long-c"), S("slant-long-b"));
            a = Row(+1, a.y - 1.5f, S("slant-long-a"), S("slant-long-a")); Bumper(a, +1);
            a = Row(-1, a.y - 1.6f, T("boost", 4), S("slant-long-b"), S("slant-a")); Spinner(a, -1, "spinner-four");
            a = Row(+1, a.y - 1.7f, T("slant-a", 4), T("wave-a", 8, 0.75f));
            a = Row(-1, a.y - 1.4f, S("slant-long-a"), S("slant-long-a")); Bumper(a, -1);
            a = Row(+1, a.y - 1.6f, S("slant-b"), T("straight-hole", 5), T("straight-hole", 5), S("slant-a"));
            a = Row(-1, a.y - 1.5f, S("slant-long-b"), T("gate", 6), S("slant-a"));
            a = Row(+1, a.y - 1.1f, T("wave-a", 8, 0.75f), T("finish", 6));
            Finish(a, top, "Karlı Zirve", "a2-karli-zirve", "snow");

            // ---------- 3. desert valley: bumpers everywhere ----------
            Start(y0);
            a = Row(-1, y0, S("slant-long-b"), S("slant-long-a")); Bumper(a, -1);
            a = Row(+1, a.y - 1.6f, S("slant-long-a"), S("slant-long-a")); Bumper(a, +1);
            a = Row(-1, a.y - 1.6f, T("boost", 4), S("slant-long-c"), S("slant-a")); Spinner(a, -1);
            a = Row(+1, a.y - 1.7f, S("slant-long-b"), T("straight-hole", 5), S("slant-a"));
            a = Row(-1, a.y - 1.5f, S("slant-long-a"), T("gate", 6), S("slant-a")); Bumper(a, -1);
            a = Row(+1, a.y - 1.6f, S("slant-long-b"), S("slant-long-a"));
            a = Row(-1, a.y - 1.1f, T("wave-a", 8, 0.75f), T("finish", 6));
            Finish(a, top, "Çöl Vadisi", "a3-col-vadisi", "desert");

            // ---------- 4. seaside: waves and boosts ----------
            Start(y0);
            a = Row(-1, y0, T("slant-a", 4), T("wave-a", 8, 0.75f));
            a = Row(+1, a.y - 1.5f, T("boost", 4), T("wave-a", 8, 0.75f)); Bumper(a, +1);
            a = Row(-1, a.y - 1.6f, S("slant-long-b"), T("boost", 4), S("slant-a")); Spinner(a, -1);
            a = Row(+1, a.y - 1.7f, T("slant-a", 4), T("wave-a", 8, 0.75f));
            a = Row(-1, a.y - 1.5f, T("boost", 4), S("slant-long-a"), S("slant-a"));
            a = Row(+1, a.y - 1.1f, T("wave-a", 8, 0.75f), T("finish", 6));
            Finish(a, top, "Sahil Koşusu", "a4-sahil-kosusu", "seaside");

            // ---------- 5. city: a tall zig-zag tower ----------
            Start(y0);
            a = Row(-1, y0, S("slant-long-b"), S("slant-a"));
            a = Row(+1, a.y - 1.4f, S("slant-long-a"), S("slant-a")); Spinner(a, +1, "spinner-four");
            a = Row(-1, a.y - 1.5f, S("slant-b"), S("slant-long-a"));
            a = Row(+1, a.y - 1.4f, T("boost", 4), S("slant-long-a")); Bumper(a, +1);
            a = Row(-1, a.y - 1.5f, S("slant-long-b"), S("slant-a")); Spinner(a, -1);
            a = Row(+1, a.y - 1.5f, S("slant-a"), T("gate", 6), S("slant-a"));
            a = Row(-1, a.y - 1.4f, S("slant-long-a"), S("slant-a")); Bumper(a, -1);
            a = Row(+1, a.y - 1.4f, S("slant-long-b"), S("slant-a"));
            a = Row(-1, a.y - 1.1f, T("wave-a", 8, 0.75f), T("finish", 6));
            Finish(a, top, "Şehir Turu", "a5-sehir-turu", "city");

            // ---------- 6. forest path: gates and holes ----------
            Start(y0);
            a = Row(-1, y0, S("slant-long-b"), T("gate", 6), S("slant-a"));
            a = Row(+1, a.y - 1.6f, T("slant-a", 4), T("wave-a", 8, 0.75f)); Spinner(a, +1);
            a = Row(-1, a.y - 1.6f, S("slant-long-a"), S("slant-long-a")); Bumper(a, -1);
            a = Row(+1, a.y - 1.6f, S("slant-long-b"), T("gate", 6), S("slant-a"));
            a = Row(-1, a.y - 1.5f, T("boost", 4), T("wave-a", 8, 0.75f));
            a = Row(+1, a.y - 1.6f, S("slant-long-a"), T("straight-hole", 5), S("slant-a")); Bumper(a, +1);
            a = Row(-1, a.y - 1.1f, T("wave-a", 8, 0.75f), T("finish", 6));
            Finish(a, top, "Orman Patikası", "a6-orman-patikasi", "forest");

            EditorSceneManager.ClosePreviewScene(stage);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }
    }
}
