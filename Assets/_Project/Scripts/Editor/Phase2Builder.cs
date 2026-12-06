using System.Collections.Generic;
using System.IO;
using System.Linq;
using MarbleRace.Data;
using MarbleRace.Marbles;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace MarbleRace.EditorTools
{
    /// <summary>
    /// Phase 2 assets: icon library + digit atlas, default roster, MarbleFace material on the marble
    /// prefab, a Turkish-ready label font and the label prefab.
    /// -executeMethod MarbleRace.EditorTools.Phase2Builder.BuildAssets
    /// </summary>
    public static class Phase2Builder
    {
        const string P = Phase1Builder.P;
        const string IconDir = P + "Sprites/MarbleIcons/";
        const string FontPath = P + "UI/Fonts/LabelFont SDF.asset";
        const string Charset = "ABCÇDEFGĞHIİJKLMNOÖPQRSŞTUÜVWXYZabcçdefgğhıijklmnoöpqrsştuüvwxyz0123456789 .,:;!?-_+*#&()'\"/@%";

        static readonly (string id, string name)[] Icons =
        {
            ("star", "Yıldız"), ("heart", "Kalp"), ("bolt", "Şimşek"), ("crown", "Taç"), ("moon", "Ay"), ("diamond", "Elmas"),
            ("sun", "Güneş"), ("drop", "Damla"), ("smile", "Gülen Yüz"), ("paw", "Pati"), ("flag", "Bayrak"), ("target", "Hedef"),
        };

        [MenuItem("MarbleRace/Phase 2/Build Assets")]
        public static void BuildAssets()
        {
            // ---------- textures ----------
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { IconDir.TrimEnd('/'), P + "Sprites/DemoPhotos" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                bool digits = path.EndsWith("digits.png");
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = !digits;
                ti.filterMode = FilterMode.Bilinear;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }

            // ---------- icon library ----------
            var lib = EditorUtil.LoadOrCreate(P + "ScriptableObjects/MarbleIconLibrary.asset", ScriptableObject.CreateInstance<MarbleIconLibrary>);
            lib.icons = Icons.Select(i => new MarbleIconLibrary.Icon
            {
                id = i.id, displayName = i.name,
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(IconDir + "icon_" + i.id + ".png"),
            }).ToList();
            lib.digitAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(IconDir + "digits.png");
            EditorUtility.SetDirty(lib);

            // ---------- default roster ----------
            var defaults = EditorUtil.LoadOrCreate(P + "ScriptableObjects/MarbleDefaults.asset", ScriptableObject.CreateInstance<MarbleDefaults>);
            var names = new[] { ("Ateş", ""), ("Şimşek", "bolt"), ("Limon", ""), ("Zümrüt", "diamond"), ("Okyanus", "drop"), ("Gece Mavisi", "moon"),
                                ("Kraliçe", "crown"), ("Pembiş", "heart"), ("Pamuk", ""), ("Kömür", "star"), ("Kestane", "paw"), ("Turkuaz", "") };
            defaults.marbles = names.Select((n, i) => new MarbleDefaults.Entry { name = n.Item1, color = MarblePalette.Get(i), iconId = n.Item2 }).ToList();
            EditorUtility.SetDirty(defaults);

            // ---------- marble material + prefab ----------
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(P + "Shaders/MarbleFace.shader");
            var mat = EditorUtil.LoadOrCreate(P + "Materials/M_Marble.mat", () => new Material(shader));
            mat.shader = shader;
            mat.SetTexture("_DigitTex", lib.digitAtlas);
            mat.SetFloat("_Smoothness", 0.82f);
            mat.SetFloat("_FaceAngle", 50f);       // leaves a coloured band so it still reads as a sphere
            mat.SetFloat("_FaceLightFloor", 0.72f);
            EditorUtility.SetDirty(mat);

            const string prefabPath = P + "Prefabs/Marbles/Marble.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            foreach (var r in root.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
            var vis = root.GetComponent<MarbleVisual>() ?? root.AddComponent<MarbleVisual>();
            var so = new SerializedObject(vis);
            so.FindProperty("digitAtlas").objectReferenceValue = lib.digitAtlas;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            PrefabUtility.UnloadPrefabContents(root);

            // ---------- label font + prefab ----------
            var font = BuildFont();
            BuildLabelPrefab(font);

            AssetDatabase.SaveAssets();
            Debug.Log($"PHASE2 BUILD icons={lib.icons.Count(i => i.texture)} digits={(lib.digitAtlas != null)} font={(font != null)} glyphs={font.characterTable.Count}");
        }

        static TMP_FontAsset BuildFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (existing) return existing;

            var ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
            var fa = TMP_FontAsset.CreateFontAsset(ttf, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = "LabelFont SDF";
            EditorUtil.EnsureFolder(P + "UI/Fonts");
            AssetDatabase.CreateAsset(fa, FontPath);
            fa.atlasTexture.name = "LabelFont Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
            fa.material.name = "LabelFont Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            fa.TryAddCharacters(Charset, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning("Label font missing: " + missing);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        static void BuildLabelPrefab(TMP_FontAsset font)
        {
            // overlay material: drawn on top of the track, with an outline for contrast
            const string matPath = P + "UI/Fonts/LabelFont Overlay.mat";
            var overlay = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!overlay)
            {
                overlay = new Material(font.material);
                AssetDatabase.CreateAsset(overlay, matPath);
            }
            overlay.shader = Shader.Find("TextMeshPro/Distance Field Overlay");
            overlay.SetTexture("_MainTex", font.atlasTexture);
            overlay.SetFloat("_OutlineWidth", 0.28f);
            overlay.SetColor("_OutlineColor", new Color(0.08f, 0.06f, 0.12f, 0.95f));
            overlay.SetFloat("_FaceDilate", 0.15f);
            overlay.EnableKeyword("OUTLINE_ON");
            EditorUtility.SetDirty(overlay);

            var go = new GameObject("MarbleLabel");
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.font = font;
            tmp.fontSharedMaterial = overlay;
            tmp.fontSize = 1.25f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.richText = true;
            tmp.color = Color.white;
            tmp.rectTransform.sizeDelta = new Vector2(3f, 0.4f);
            tmp.text = "7 İsim";
            var label = go.AddComponent<MarbleLabel>();
            var so = new SerializedObject(label);
            so.FindProperty("text").objectReferenceValue = tmp;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(go, P + "Prefabs/Marbles/MarbleLabel.prefab");
            Object.DestroyImmediate(go);
        }

        /// <summary>Round-trip check for the data layer: roster JSON save/load and picture import.</summary>
        public static void SelfTest()
        {
            var log = new List<string>();
            var roster = MarbleRosterStore.CreateDefault(AssetDatabase.LoadAssetAtPath<MarbleDefaults>(P + "ScriptableObjects/MarbleDefaults.asset"));
            log.Add($"default count={roster.Count} first={roster.marbles[0].name}#{roster.marbles[0].number} {roster.marbles[0].colorHex} icon={roster.marbles[1].iconId}");
            while (roster.CanAdd) roster.Add();
            log.Add($"filled to {roster.Count}, CanAdd={roster.CanAdd}, numbers unique={roster.marbles.Select(m => m.number).Distinct().Count() == roster.Count}");
            roster.marbles[3].number = roster.marbles[2].number;  // duplicate on purpose
            roster.marbles[4].name = "  ";
            roster.Validate();
            log.Add($"after validate: unique={roster.marbles.Select(m => m.number).Distinct().Count() == roster.Count} name4='{roster.marbles[4].name}'");

            string backup = File.Exists(MarbleRosterStore.FilePath) ? File.ReadAllText(MarbleRosterStore.FilePath) : null;
            var file = MarbleImageStore.ImportFile(Path.GetFullPath(P + "Sprites/DemoPhotos/demo_sample.png"));
            roster.marbles[0].face = MarbleFaceKind.Photo;
            roster.marbles[0].photoFile = file;
            roster.marbles[0].name = "Çağrı Şükrü";
            MarbleRosterStore.Save(roster);
            var loaded = MarbleRosterStore.Load();
            var tex = MarbleImageStore.Load(loaded.marbles[0].photoFile);
            log.Add($"json roundtrip count={loaded.Count} name0='{loaded.marbles[0].name}' face={loaded.marbles[0].face} photo={(tex ? tex.width + "x" + tex.height : "null")}");

            MarbleImageStore.Delete(file);
            if (backup != null) File.WriteAllText(MarbleRosterStore.FilePath, backup); else File.Delete(MarbleRosterStore.FilePath);
            log.Add("cleaned up test files");
            Debug.Log("PHASE2 SELFTEST\n" + string.Join("\n", log));
        }
    }
}
