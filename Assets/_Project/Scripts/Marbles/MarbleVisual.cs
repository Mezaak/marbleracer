using MarbleRace.Data;
using UnityEngine;

namespace MarbleRace.Marbles
{
    /// <summary>
    /// Drives the MarbleFace shader through a MaterialPropertyBlock (no material copies, so 50 marbles
    /// stay cheap): base colour, and a face showing a photo, a built-in icon or the number.
    /// </summary>
    [ExecuteAlways]
    public class MarbleVisual : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int FaceModeId = Shader.PropertyToID("_FaceMode");
        static readonly int FaceTexId = Shader.PropertyToID("_FaceTex");
        static readonly int DigitTexId = Shader.PropertyToID("_DigitTex");
        static readonly int NumberId = Shader.PropertyToID("_Number");
        static readonly int RingColorId = Shader.PropertyToID("_RingColor");
        static readonly int GlyphColorId = Shader.PropertyToID("_GlyphColor");
        static readonly int FaceBgId = Shader.PropertyToID("_FaceBgColor");
        static readonly int CenterId = Shader.PropertyToID("_CenterOS");

        [SerializeField] Color color = Color.white;
        [SerializeField] MarbleFaceKind face = MarbleFaceKind.Number;
        [SerializeField] int number = 1;
        [SerializeField] Texture faceTexture;
        [SerializeField] Texture digitAtlas;

        public Color Color { get => color; set { color = value; Apply(); } }

        MaterialPropertyBlock _mpb;

        void OnEnable() => Apply();
        void OnValidate() => Apply();

        /// <summary>Shows a marble's data. Photo/icon textures are resolved by the caller.</summary>
        public void Show(MarbleData data, Texture faceTex, Texture digits)
        {
            color = data.Color;
            number = data.number;
            digitAtlas = digits ? digits : digitAtlas;
            face = data.face;
            faceTexture = faceTex;
            if (face != MarbleFaceKind.Number && faceTexture == null) face = MarbleFaceKind.Number; // missing picture -> number
            Apply();
        }

        public void Apply()
        {
            _mpb ??= new MaterialPropertyBlock();
            float lum = color.r * 0.299f + color.g * 0.587f + color.b * 0.114f;
            bool light = lum > 0.62f;
            Color glyph = light ? new Color(0.12f, 0.12f, 0.14f) : Color.white;
            Color faceBg = light ? new Color(1f, 1f, 1f, 0.35f) : new Color(0f, 0f, 0f, 0.22f);
            Color ring = light ? Color.Lerp(color, Color.black, 0.35f) : Color.white;

            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, color);
                _mpb.SetFloat(FaceModeId, (float)face);
                _mpb.SetFloat(NumberId, number);
                _mpb.SetColor(RingColorId, ring);
                _mpb.SetColor(GlyphColorId, glyph);
                _mpb.SetColor(FaceBgId, faceBg);
                var mf = r.GetComponent<MeshFilter>();
                if (mf && mf.sharedMesh) _mpb.SetVector(CenterId, mf.sharedMesh.bounds.center);
                if (faceTexture) _mpb.SetTexture(FaceTexId, faceTexture);
                if (digitAtlas) _mpb.SetTexture(DigitTexId, digitAtlas);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
