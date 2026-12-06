using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MarbleRace.Data
{
    /// <summary>
    /// Player pictures for marbles. Imported images are centre-cropped to a square, resized to
    /// 256×256 and stored as PNG under persistentDataPath/marble_images. Loaded textures are cached.
    /// </summary>
    public static class MarbleImageStore
    {
        public const int Size = 256;
        public static string Folder => Path.Combine(Application.persistentDataPath, "marble_images");

        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        /// <summary>Imports a PNG/JPG file (e.g. from a gallery picker). Returns the stored file name, or null.</summary>
        public static string ImportFile(string sourcePath)
        {
            try { return ImportBytes(File.ReadAllBytes(sourcePath)); }
            catch (Exception e) { Debug.LogWarning($"[MarbleImageStore] Import failed: {e.Message}"); return null; }
        }

        /// <summary>Imports encoded PNG/JPG bytes. Returns the stored file name, or null.</summary>
        public static string ImportBytes(byte[] bytes)
        {
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!src.LoadImage(bytes)) { Kill(src); return null; }
            var square = CropResize(src, Size);
            Kill(src);

            Directory.CreateDirectory(Folder);
            string file = Guid.NewGuid().ToString("N") + ".png";
            File.WriteAllBytes(Path.Combine(Folder, file), square.EncodeToPNG());
            square.name = file;
            Cache[file] = square;
            return file;
        }

        public static Texture2D Load(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            if (Cache.TryGetValue(file, out var t) && t) return t;
            string path = Path.Combine(Folder, file);
            if (!File.Exists(path)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = file, wrapMode = TextureWrapMode.Clamp };
            if (!tex.LoadImage(File.ReadAllBytes(path))) { Kill(tex); return null; }
            tex.anisoLevel = 2;
            Cache[file] = tex;
            return tex;
        }

        public static void Delete(string file)
        {
            if (string.IsNullOrEmpty(file)) return;
            if (Cache.TryGetValue(file, out var t) && t) Kill(t);
            Cache.Remove(file);
            string path = Path.Combine(Folder, file);
            if (File.Exists(path)) File.Delete(path);
        }

        /// <summary>Deletes stored pictures that no marble in the roster uses any more.</summary>
        public static void DeleteUnused(MarbleRoster roster)
        {
            if (!Directory.Exists(Folder)) return;
            var used = new HashSet<string>();
            foreach (var m in roster.marbles) if (!string.IsNullOrEmpty(m.photoFile)) used.Add(m.photoFile);
            foreach (var path in Directory.GetFiles(Folder, "*.png"))
                if (!used.Contains(Path.GetFileName(path))) Delete(Path.GetFileName(path));
        }

        static void Kill(UnityEngine.Object o)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o);
        }

        /// <summary>Centre square crop + resize on the GPU (fast on phones, no CPU pixel loops).</summary>
        static Texture2D CropResize(Texture2D src, int size)
        {
            int side = Mathf.Min(src.width, src.height);
            var scale = new Vector2(side / (float)src.width, side / (float)src.height);
            var offset = new Vector2((1f - scale.x) * 0.5f, (1f - scale.y) * 0.5f);

            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            src.filterMode = FilterMode.Bilinear;
            Graphics.Blit(src, rt, scale, offset);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var dst = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            dst.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            dst.Apply(true);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return dst;
        }
    }
}
