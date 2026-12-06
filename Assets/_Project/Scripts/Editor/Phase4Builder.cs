using MarbleRace.Builder.UI;
using MarbleRace.Data;
using MarbleRace.Marbles;
using MarbleRace.Race;
using MarbleRace.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;
using P3 = MarbleRace.EditorTools.Phase3Builder;

namespace MarbleRace.EditorTools
{
    /// <summary>
    /// Phase 4: the Race scene (lobby, marble roster editor, race HUD with live standings, results
    /// with podium) and the build settings. MarbleRace.EditorTools.Phase4Builder.BuildScene
    /// </summary>
    public static class Phase4Builder
    {
        const string P = Phase1Builder.P;
        public const string ScenePath = P + "Scenes/Race.unity";
        static readonly Color Panel = new Color(0.1f, 0.09f, 0.15f, 0.94f);
        static readonly Color Soft = new Color(1f, 1f, 1f, 0.1f);
        static readonly Color Accent = new Color(1f, 0.76f, 0.25f);
        static readonly Color Ink = new Color(0.12f, 0.1f, 0.18f);
        static readonly Color Red = new Color(0.9f, 0.25f, 0.3f, 0.92f);

        [MenuItem("MarbleRace/Phase 4/Build Race Scene")]
        public static void BuildScene()
        {
            AgentBridge.EnsureSceneSafe();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ImportNewIcons();
            P3.InitUi();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------- light + camera ----------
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

            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.13f, 0.12f, 0.18f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 80f;
            cam.transform.rotation = Quaternion.Euler(Phase1SceneBuilder.CameraPitch, 0, 0);
            cam.transform.position = -cam.transform.forward * 25f;
            cam.orthographicSize = 7f;
            cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().antialiasing =
                UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var back = GameObject.CreatePrimitive(PrimitiveType.Quad);
            back.name = "Backdrop";
            Object.DestroyImmediate(back.GetComponent<Collider>());
            back.transform.position = new Vector3(0, 0, 0.75f);
            back.transform.localScale = new Vector3(300f, 300f, 1f);
            back.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(P + "Materials/M_Backdrop.mat");
            var grid = GameObject.CreatePrimitive(PrimitiveType.Quad);
            grid.name = "Grid";
            Object.DestroyImmediate(grid.GetComponent<Collider>());
            grid.transform.position = new Vector3(0, 0, 0.7f);
            grid.transform.localScale = new Vector3(200f, 200f, 1f);
            var gr = grid.GetComponent<Renderer>();
            var gridMat = EditorUtil.LoadOrCreate(P + "Materials/M_GridFaint.mat", () => new Material(AssetDatabase.LoadAssetAtPath<Material>(P + "Materials/M_Grid.mat")));
            gridMat.SetColor("_BaseColor", new Color(1, 1, 1, 0.18f));
            gr.sharedMaterial = gridMat;
            gr.shadowCastingMode = ShadowCastingMode.Off;
            Phase5Builder.AddEnvironment(cam, sun, back, grid);

            // ---------- race systems ----------
            var trackRoot = new GameObject("Track").transform;
            var spawner = new GameObject("MarbleSpawner").AddComponent<MarbleSpawner>();
            var marblesRoot = new GameObject("Marbles").transform;
            var spSo = new SerializedObject(spawner);
            spSo.FindProperty("marblePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Marble>(P + "Prefabs/Marbles/Marble.prefab");
            spSo.FindProperty("labelPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MarbleLabel>(P + "Prefabs/Marbles/MarbleLabel.prefab");
            spSo.FindProperty("icons").objectReferenceValue = Icons;
            spSo.FindProperty("container").objectReferenceValue = marblesRoot;
            spSo.ApplyModifiedPropertiesWithoutUndo();

            var race = new GameObject("RaceManager").AddComponent<RaceManager>();
            Set(race, ("catalog", AssetDatabase.LoadAssetAtPath<TrackPieceCatalog>(P + "ScriptableObjects/TrackPieceCatalog.asset")),
                ("trackRoot", trackRoot), ("spawner", spawner), ("defaults", Defaults));
            var rc = cam.gameObject.AddComponent<RaceCamera>();
            Set(rc, ("race", race));

            BuildUi(race, rc);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(Phase3Builder.ScenePath, true),
                new EditorBuildSettingsScene(Phase1SceneBuilder.ScenePath, true),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("RACE SCENE BUILT " + ScenePath);
        }

        static MarbleIconLibrary Icons => AssetDatabase.LoadAssetAtPath<MarbleIconLibrary>(P + "ScriptableObjects/MarbleIconLibrary.asset");
        static MarbleDefaults Defaults => AssetDatabase.LoadAssetAtPath<MarbleDefaults>(P + "ScriptableObjects/MarbleDefaults.asset");

        internal static void ImportNewIcons()
        {
            foreach (var guid in AssetDatabase.FindAssets("ui_ t:Texture2D", new[] { P + "Sprites/UI" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti.textureType == TextureImporterType.Sprite) continue;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
        }

        static void Set(Object comp, params (string prop, Object value)[] values)
        {
            var so = new SerializedObject(comp);
            foreach (var (prop, value) in values)
            {
                var p = so.FindProperty(prop);
                if (p == null) throw new System.Exception($"{comp.GetType().Name}.{prop} not found");
                p.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetArray(Object comp, string prop, Object[] values)
        {
            var so = new SerializedObject(comp);
            var p = so.FindProperty(prop);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ================================================================== UI

        static void BuildUi(RaceManager race, RaceCamera rc)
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
            var safe = P3.R("SafeArea", canvasGo.transform);
            P3.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            var roster = BuildRoster(canvasGo.transform);
            BuildLobby(safe, race, rc, roster);
            BuildHud(safe, race, rc);
            BuildResults(canvasGo.transform, race);
            canvasGo.transform.Find("Roster").SetAsLastSibling();
        }

        // ---------------------------------------------------------------- shared bits

        static MarbleBadge Badge(Transform parent, string name, float size)
        {
            var rt = P3.R(name, parent);
            rt.sizeDelta = new Vector2(size, size);
            var disc = P3.Img(rt, Color.white, P3.Spr("ui_circle"));
            disc.preserveAspect = true;
            disc.raycastTarget = false;
            rt.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var face = P3.R("Face", rt).gameObject.AddComponent<RawImage>();
            face.raycastTarget = false;
            P3.Stretch(face.rectTransform);
            var num = P3.Text(rt, "1", size * 0.5f, Color.white, TextAlignmentOptions.Center);
            P3.Stretch(num.rectTransform);
            num.fontStyle = FontStyles.Bold;
            num.enableAutoSizing = true; num.fontSizeMin = 8; num.fontSizeMax = size * 0.52f;
            num.margin = new Vector4(size * 0.12f, size * 0.12f, size * 0.12f, size * 0.12f);
            var b = rt.gameObject.AddComponent<MarbleBadge>();
            Set(b, ("disc", disc), ("face", face), ("number", num));
            return b;
        }

        static LeaderboardRow Row(Transform parent, string name, float h, float fontSize)
        {
            var rt = P3.R(name, parent);
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = h;
            var bg = P3.Img(rt, new Color(1, 1, 1, 0.06f));
            bg.raycastTarget = false;
            var place = P3.Text(rt, "1", fontSize, Color.white, TextAlignmentOptions.Center);
            P3.Anchor(place.rectTransform, 0, 0, 0, 1, new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(h * 0.9f, 0));
            place.fontStyle = FontStyles.Bold;
            var badge = Badge(rt, "Badge", h - 12);
            P3.Anchor((RectTransform)badge.transform, 0, 0.5f, 0, 0.5f, new Vector2(0, 0.5f), new Vector2(h * 0.9f + 6, 0), new Vector2(h - 12, h - 12));
            var nm = P3.Text(rt, "Bilye", fontSize, Color.white, TextAlignmentOptions.Left);
            P3.Anchor(nm.rectTransform, 0, 0, 1, 1, new Vector2(0, 0.5f), new Vector2(h * 1.9f + 6, 0), new Vector2(-(h * 1.9f + 6) - h * 2.3f, 0));
            nm.textWrappingMode = TextWrappingModes.NoWrap;
            nm.overflowMode = TextOverflowModes.Truncate;
            var right = P3.Text(rt, "0.0", fontSize * 0.85f, Color.white, TextAlignmentOptions.Right);
            P3.Anchor(right.rectTransform, 1, 0, 1, 1, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(h * 2.2f, 0));
            var row = rt.gameObject.AddComponent<LeaderboardRow>();
            Set(row, ("place", place), ("badge", badge), ("nameText", nm), ("right", right), ("background", bg));
            return row;
        }

        /// <summary>Wide button: icon on the left, label filling the rest.</summary>
        static Button WideButton(Transform parent, string name, string icon, string label, Color bg, Color fg, float fontSize = 40)
        {
            var b = P3.Button(parent, name, bg);
            var ic = P3.Img(P3.R("Icon", b.transform), fg, P3.Spr(icon));
            ic.raycastTarget = false;
            P3.Anchor(ic.rectTransform, 0, 0.5f, 0, 0.5f, new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(fontSize * 1.3f, fontSize * 1.3f));
            var t = P3.Text(b.transform, label, fontSize, fg, TextAlignmentOptions.Center);
            P3.Anchor(t.rectTransform, 0, 0, 1, 1, new Vector2(0.5f, 0.5f), new Vector2(fontSize * 0.7f, 0), new Vector2(-fontSize * 1.6f - 40, 0));
            t.fontStyle = FontStyles.Bold;
            t.enableAutoSizing = true; t.fontSizeMin = 18; t.fontSizeMax = fontSize;
            return b;
        }

        static TextMeshProUGUI Label(Transform parent, string s, float size, Color c, TextAlignmentOptions a, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 sizeDelta, bool bold = false)
        {
            var t = P3.Text(parent, s, size, c, a);
            P3.Anchor(t.rectTransform, aMin.x, aMin.y, aMax.x, aMax.y, pivot, pos, sizeDelta);
            if (bold) t.fontStyle = FontStyles.Bold;
            return t;
        }

        // ---------------------------------------------------------------- lobby

        static void BuildLobby(RectTransform safe, RaceManager race, RaceCamera rc, RosterPanel roster)
        {
            var root = P3.R("Lobby", safe);
            P3.Stretch(root);

            var title = P3.R("Title", root);
            P3.Anchor(title, 0, 1, 1, 1, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(-32, 170));
            P3.Img(title, Panel);
            Label(title, "BİLYE YARIŞI", 78, Accent, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0, 14), Vector2.zero, true)
                .characterSpacing = 6;
            Label(title, "parkurunu seç, bilyelerini hazırla, yarışı başlat", 28, new Color(1, 1, 1, 0.6f), TextAlignmentOptions.Center,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(0, 40));

            var panel = P3.R("Panel", root);
            P3.Anchor(panel, 0, 0, 1, 0, new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(-32, 1180));
            P3.Img(panel, Panel);

            // track list
            Label(panel, "Parkur", 38, Color.white, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(34, -26), new Vector2(-68, 50), true);
            var list = P3.ScrollArea(panel, "Tracks", false, out var content);
            P3.Anchor((RectTransform)list.transform, 0, 1, 1, 1, new Vector2(0.5f, 1), new Vector2(0, -88), new Vector2(-48, 420));
            content.GetComponent<VerticalLayoutGroup>().spacing = 10;
            var tpl = P3.Button(content, "TrackTemplate", Soft);
            tpl.gameObject.AddComponent<LayoutElement>().preferredHeight = 100;
            var tn = Label(tpl.transform, "Parkur", 38, Color.white, TextAlignmentOptions.Left, Vector2.zero, Vector2.one, new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(-260, 0), true);
            tn.textWrappingMode = TextWrappingModes.NoWrap; tn.overflowMode = TextOverflowModes.Truncate;
            Label(tpl.transform, "örnek", 26, Color.white, TextAlignmentOptions.Right, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-30, 0), new Vector2(220, 0));

            // marbles card
            var card = P3.R("Marbles", panel);
            P3.Anchor(card, 0, 1, 1, 1, new Vector2(0.5f, 1), new Vector2(0, -540), new Vector2(-48, 330));
            P3.Img(card, Soft);
            var rosterText = Label(card, "12 bilye yarışacak", 38, Color.white, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(30, -22), new Vector2(-60, 56), true);
            var strip = P3.R("Strip", card);
            P3.Anchor(strip, 0, 1, 1, 1, new Vector2(0.5f, 1), new Vector2(0, -96), new Vector2(-60, 66));
            var hl = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 6; hl.childControlWidth = hl.childControlHeight = false; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            hl.childAlignment = TextAnchor.MiddleLeft;
            var badgeT = Badge(strip, "BadgeTemplate", 62);
            var marblesBtn = WideButton(card, "EditMarbles", "ui_marbles", "Bilyeleri Düzenle", new Color(0.35f, 0.6f, 1f, 0.9f), Color.white, 38);
            P3.Anchor((RectTransform)marblesBtn.transform, 0, 0, 1, 0, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(-60, 110));

            // actions
            var start = WideButton(panel, "Start", "ui_flag", "YARIŞI BAŞLAT", Accent, Ink, 50);
            P3.Anchor((RectTransform)start.transform, 0, 0, 1, 0, new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(-48, 150));
            var editor = WideButton(panel, "Editor", "ui_edit", "Parkur Editörü", Soft, Color.white, 38);
            P3.Anchor((RectTransform)editor.transform, 0, 0, 1, 0, new Vector2(0.5f, 0), new Vector2(0, 226), new Vector2(-48, 110));
            var msg = Label(panel, "", 30, new Color(1f, 0.6f, 0.55f), TextAlignmentOptions.Center, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(-48, 40));

            var lobby = root.gameObject.AddComponent<LobbyPanel>();
            Set(lobby, ("race", race), ("raceCam", rc), ("roster", roster), ("defaults", Defaults), ("root", root.gameObject),
                ("trackList", content), ("trackTemplate", tpl), ("badgeStrip", strip), ("badgeTemplate", badgeT), ("rosterText", rosterText),
                ("marblesButton", marblesBtn), ("editorButton", editor), ("startButton", start), ("message", msg));
            // the lobby hides its own root, so the component lives on a holder that stays active
            MoveToHolder(lobby, safe, "LobbyController");
        }

        /// <summary>Panels toggle their root GameObject; keep the controller on an always-active object.</summary>
        static void MoveToHolder(Component c, Transform parent, string name)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            var copy = holder.AddComponent(c.GetType());
            EditorUtility.CopySerialized(c, copy);
            Object.DestroyImmediate(c);
        }

        // ---------------------------------------------------------------- HUD

        static void BuildHud(RectTransform safe, RaceManager race, RaceCamera rc)
        {
            var root = P3.R("Hud", safe);
            P3.Stretch(root);
            var group = root.gameObject.AddComponent<CanvasGroup>();

            var top = P3.R("TopBar", root);
            P3.Anchor(top, 0, 1, 1, 1, new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(-32, 130));
            P3.Img(top, Panel);
            var exit = P3.IconButton(top, "Exit", "ui_home", null);
            P3.Place(exit, 0, 0.5f, new Vector2(14, 0), new Vector2(104, 104));
            var trackName = Label(top, "Parkur", 26, new Color(1, 1, 1, 0.65f), TextAlignmentOptions.Left, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(136, 26), new Vector2(-500, 36));
            trackName.textWrappingMode = TextWrappingModes.NoWrap; trackName.overflowMode = TextOverflowModes.Truncate;
            var timer = Label(top, "0.0", 56, Color.white, TextAlignmentOptions.Left, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(136, -16), new Vector2(300, 66), true);
            var cameraB = P3.Button(top, "Camera", Soft);
            P3.Place(cameraB, 1, 0.5f, new Vector2(-14 - 2 * 116, 0), new Vector2(160, 104));
            var camIcon = P3.Img(P3.R("Icon", cameraB.transform), Color.white, P3.Spr("ui_camera"));
            camIcon.raycastTarget = false;
            P3.Anchor(camIcon.rectTransform, 0.5f, 1, 0.5f, 1, new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(46, 46));
            var camLabel = Label(cameraB.transform, "Lider", 24, Color.white, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(0, 34));
            var speed = P3.Button(top, "Speed", Soft);
            P3.Place(speed, 1, 0.5f, new Vector2(-14 - 116, 0), new Vector2(104, 104));
            var speedLabel = Label(speed.transform, "1x", 40, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);
            var pause = P3.IconButton(top, "Pause", "ui_pause", null);
            P3.Place(pause, 1, 0.5f, new Vector2(-14, 0), new Vector2(104, 104));
            var pauseIcon = pause.transform.Find("Icon").GetComponent<Image>();

            // leaderboard
            var board = P3.R("Leaderboard", root);
            P3.Anchor(board, 0, 1, 0, 1, new Vector2(0, 1), new Vector2(16, -160), new Vector2(430, 0));
            P3.Img(board, new Color(0.08f, 0.07f, 0.12f, 0.8f)).raycastTarget = false;
            var vl = board.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(10, 10, 62, 10); vl.spacing = 5;
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            board.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var boardTitle = Label(board, "Sıralama", 30, Color.white, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(18, -12), new Vector2(-36, 40), true);
            boardTitle.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var rowT = Row(board, "RowTemplate", 56, 28);

            // countdown + pause + callout
            var count = Label(root, "3", 300, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(1000, 400), true);
            count.outlineWidth = 0.18f; count.outlineColor = new Color32(30, 20, 50, 255);
            var paused = P3.R("Paused", root);
            P3.Stretch(paused);
            P3.Img(paused, new Color(0, 0, 0, 0.45f)).raycastTarget = false;
            Label(paused, "DURAKLATILDI", 70, Color.white, TextAlignmentOptions.Center, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 120), true);
            paused.SetSiblingIndex(0);
            var callout = P3.R("Callout", root);
            P3.Anchor(callout, 0.5f, 0, 0.5f, 0, new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(900, 110));
            P3.Img(callout, new Color(0.05f, 0.05f, 0.08f, 0.9f)).raycastTarget = false;
            var cg = callout.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            var calloutText = Label(callout, "", 44, Accent, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-30, 0), true);
            calloutText.enableAutoSizing = true; calloutText.fontSizeMin = 20; calloutText.fontSizeMax = 44;

            var hud = root.gameObject.AddComponent<RaceHud>();
            Set(hud, ("race", race), ("raceCam", rc), ("group", group), ("timer", timer), ("trackName", trackName),
                ("pauseButton", pause), ("speedButton", speed), ("cameraButton", cameraB), ("exitButton", exit),
                ("pauseIcon", pauseIcon), ("pauseSprite", P3.Spr("ui_pause")), ("playSprite", P3.Spr("ui_play")),
                ("speedLabel", speedLabel), ("cameraLabel", camLabel), ("countdown", count), ("pausedOverlay", paused.gameObject),
                ("board", board), ("rowTemplate", rowT), ("callout", calloutText), ("calloutGroup", cg), ("boardTitle", boardTitle));
        }

        // ---------------------------------------------------------------- results

        static void BuildResults(Transform canvas, RaceManager race)
        {
            var root = P3.R("Results", canvas);
            P3.Stretch(root);
            P3.Img(root, new Color(0.04f, 0.03f, 0.07f, 0.95f));
            var group = root.gameObject.AddComponent<CanvasGroup>();
            var safe = P3.R("Safe", root);
            P3.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            Label(safe, "SONUÇLAR", 84, Accent, TextAlignmentOptions.Center, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(0, 110), true).characterSpacing = 6;
            var sub = Label(safe, "", 28, new Color(1, 1, 1, 0.6f), TextAlignmentOptions.Center, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -160), new Vector2(-60, 40));

            // podium: 2nd | 1st | 3rd
            var podium = P3.R("Podium", safe);
            P3.Anchor(podium, 0, 1, 1, 1, new Vector2(0.5f, 1), new Vector2(0, -220), new Vector2(-60, 500));
            float[] heights = { 250, 190, 140 };
            float[] xs = { 0.5f, 0.17f, 0.83f };
            Color[] cols = { new Color(1f, 0.78f, 0.25f), new Color(0.78f, 0.82f, 0.9f), new Color(0.85f, 0.52f, 0.3f) };
            var badges = new Object[3]; var names = new Object[3]; var times = new Object[3]; var blocks = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                var col = P3.R("Place" + (i + 1), podium);
                P3.Anchor(col, xs[i], 0, xs[i], 0, new Vector2(0.5f, 0), Vector2.zero, new Vector2(310, 500));
                var block = P3.R("Block", col);
                P3.Anchor(block, 0, 0, 1, 0, new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, heights[i]));
                P3.Img(block, cols[i]);
                Label(block, (i + 1).ToString(), 120, new Color(0, 0, 0, 0.35f), TextAlignmentOptions.Center, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, 4), new Vector2(0, 120), true).fontSize = 96;
                var tm = Label(block, "0.0 sn", 32, Ink, TextAlignmentOptions.Center, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(0, 44), true);
                float badgeSize = i == 0 ? 170 : 140;
                var b = Badge(col, "Badge", badgeSize);
                P3.Anchor((RectTransform)b.transform, 0.5f, 0, 0.5f, 0, new Vector2(0.5f, 0), new Vector2(0, heights[i] + 70), new Vector2(badgeSize, badgeSize));
                var nm = Label(col, "Bilye", i == 0 ? 40 : 34, Color.white, TextAlignmentOptions.Center, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, heights[i] + 12), new Vector2(0, 52), true);
                nm.enableAutoSizing = true; nm.fontSizeMin = 18; nm.fontSizeMax = i == 0 ? 40 : 34;
                badges[i] = b; names[i] = nm; times[i] = tm; blocks[i] = col;
            }

            var list = P3.ScrollArea(safe, "List", false, out var content);
            P3.Anchor((RectTransform)list.transform, 0, 0, 1, 1, new Vector2(0.5f, 0.5f), new Vector2(0, -215), new Vector2(-60, -1070));
            content.GetComponent<VerticalLayoutGroup>().spacing = 6;
            var rowT = Row(content, "RowTemplate", 72, 32);

            var replay = WideButton(safe, "Replay", "ui_replay", "Tekrar İzle", new Color(0.35f, 0.6f, 1f, 0.9f), Color.white, 36);
            P3.Anchor((RectTransform)replay.transform, 0, 0, 0.5f, 0, new Vector2(0, 0), new Vector2(30, 180), new Vector2(-40, 120));
            var again = WideButton(safe, "NewRace", "ui_dice", "Yeni Yarış", Accent, Ink, 36);
            P3.Anchor((RectTransform)again.transform, 0.5f, 0, 1, 0, new Vector2(1, 0), new Vector2(-30, 180), new Vector2(-40, 120));
            var lobby = WideButton(safe, "Lobby", "ui_home", "Lobiye Dön", Soft, Color.white, 36);
            P3.Anchor((RectTransform)lobby.transform, 0, 0, 1, 0, new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(-60, 110));

            var rp = root.gameObject.AddComponent<ResultsPanel>();
            Set(rp, ("race", race), ("root", root.gameObject), ("group", group), ("listContent", content), ("rowTemplate", rowT),
                ("subtitle", sub), ("replayButton", replay), ("newRaceButton", again), ("lobbyButton", lobby));
            SetArray(rp, "podiumBadges", badges);
            SetArray(rp, "podiumNames", names);
            SetArray(rp, "podiumTimes", times);
            SetArray(rp, "podiumBlocks", blocks);
            MoveToHolder(rp, canvas, "ResultsController");
        }

        // ---------------------------------------------------------------- roster editor

        static RosterPanel BuildRoster(Transform canvas)
        {
            var root = P3.R("Roster", canvas);
            P3.Stretch(root);
            P3.Img(root, new Color(0, 0, 0, 0.6f));
            var safe = P3.R("Safe", root);
            P3.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            var box = P3.R("Box", safe);
            P3.Anchor(box, 0, 0, 1, 1, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-40, -60));
            P3.Img(box, new Color(0.13f, 0.12f, 0.19f, 1f));

            Label(box, "Bilyeler", 56, Color.white, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(36, -28), new Vector2(-72, 70), true);
            var count = Label(box, "12 bilye", 30, new Color(1, 1, 1, 0.8f), TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(36, -100), new Vector2(-72, 44));
            Label(box, "Renge dokun: sonraki renk  ·  Yüz: numara / ikon / foto", 24, new Color(1, 1, 1, 0.45f), TextAlignmentOptions.Left,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(36, -146), new Vector2(-72, 36));

            var list = P3.ScrollArea(box, "List", false, out var content);
            P3.Anchor((RectTransform)list.transform, 0, 0, 1, 1, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(-48, -420));
            content.GetComponent<VerticalLayoutGroup>().spacing = 10;

            // row template
            var row = P3.R("RowTemplate", content);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 120;
            P3.Img(row, Soft).raycastTarget = false;
            var badge = Badge(row, "Badge", 96);
            P3.Anchor((RectTransform)badge.transform, 0, 0.5f, 0, 0.5f, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(96, 96));
            var badgeBtn = badge.gameObject.AddComponent<Button>();
            badgeBtn.targetGraphic = badge.GetComponent<Image>();
            var nameRt = P3.InputField(row, "Name");
            P3.Anchor(nameRt, 0, 0.5f, 1, 0.5f, new Vector2(0, 0.5f), new Vector2(124, 0), new Vector2(-124 - 400, 92));
            Tune(nameRt, "İsim", 16, TMP_InputField.ContentType.Standard);
            var numRt = P3.InputField(row, "Number");
            P3.Anchor(numRt, 1, 0.5f, 1, 0.5f, new Vector2(1, 0.5f), new Vector2(-280, 0), new Vector2(110, 92));
            Tune(numRt, "No", 2, TMP_InputField.ContentType.IntegerNumber);
            var face = P3.Button(row, "Face", new Color(1, 1, 1, 0.14f));
            P3.Place(face, 1, 0.5f, new Vector2(-114, 0), new Vector2(156, 92));
            var faceLabel = Label(face.transform, "Numara", 28, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10, 0), true);
            faceLabel.enableAutoSizing = true; faceLabel.fontSizeMin = 16; faceLabel.fontSizeMax = 28;
            var del = P3.IconButton(row, "Delete", "ui_trash", null);
            del.image.color = Red;
            P3.Place(del, 1, 0.5f, new Vector2(-12, 0), new Vector2(92, 92));
            var rr = row.gameObject.AddComponent<RosterRow>();
            Set(rr, ("badge", badge), ("badgeButton", badgeBtn), ("nameField", nameRt.GetComponent<TMP_InputField>()), ("numberField", numRt.GetComponent<TMP_InputField>()),
                ("faceButton", face), ("faceLabel", faceLabel), ("deleteButton", del));

            var add = WideButton(box, "Add", "ui_new", "Bilye Ekle", new Color(0.35f, 0.6f, 1f, 0.9f), Color.white, 36);
            P3.Anchor((RectTransform)add.transform, 0, 0, 0.5f, 0, new Vector2(0, 0), new Vector2(24, 160), new Vector2(-34, 110));
            var reset = WideButton(box, "Reset", "ui_replay", "Varsayılan", Soft, Color.white, 34);
            P3.Anchor((RectTransform)reset.transform, 0.5f, 0, 1, 0, new Vector2(1, 0), new Vector2(-24, 160), new Vector2(-34, 110));
            var close = WideButton(box, "Close", "ui_save", "Kaydet ve Kapat", Accent, Ink, 40);
            P3.Anchor((RectTransform)close.transform, 0, 0, 1, 0, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(-48, 120));

            var holder = new GameObject("RosterController");
            holder.transform.SetParent(canvas, false);
            var panel = holder.AddComponent<RosterPanel>();
            Set(panel, ("defaults", Defaults), ("icons", Icons), ("root", root.gameObject), ("listContent", content), ("rowTemplate", rr),
                ("countText", count), ("addButton", add), ("closeButton", close), ("resetButton", reset));
            return panel;
        }

        static void Tune(RectTransform field, string placeholder, int limit, TMP_InputField.ContentType type)
        {
            var f = field.GetComponent<TMP_InputField>();
            f.characterLimit = limit;
            f.contentType = type;
            f.pointSize = 36;
            ((TMP_Text)f.placeholder).text = placeholder;
            f.textComponent.fontSize = 36;
            ((TMP_Text)f.placeholder).fontSize = 36;
            if (type == TMP_InputField.ContentType.IntegerNumber) f.textComponent.alignment = TextAlignmentOptions.Center;
        }
    }
}
