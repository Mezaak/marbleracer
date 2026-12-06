using MarbleRace.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarbleRace.UI
{
    /// <summary>A marble drawn in the UI: coloured disc with its number, icon or photo (round-masked).</summary>
    public class MarbleBadge : MonoBehaviour
    {
        [SerializeField] Image disc;
        [SerializeField] RawImage face;
        [SerializeField] TMP_Text number;

        public static MarbleIconLibrary Icons;   // set once by whoever owns the library

        public void Show(MarbleData d)
        {
            if (d == null) { gameObject.SetActive(false); return; }
            gameObject.SetActive(true);
            var c = d.Color;
            disc.color = c;
            float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            var glyph = lum > 0.62f ? new Color(0.1f, 0.09f, 0.14f) : Color.white;

            Texture tex = null;
            bool photo = false;
            if (d.face == MarbleFaceKind.Icon && Icons) tex = Icons.Get(d.iconId);
            else if (d.face == MarbleFaceKind.Photo) { tex = MarbleImageStore.Load(d.photoFile); photo = tex; }

            face.gameObject.SetActive(tex);
            number.gameObject.SetActive(!tex);
            if (tex)
            {
                face.texture = tex;
                face.color = photo ? Color.white : glyph;
                var rt = face.rectTransform;
                float s = photo ? 1f : 0.62f;
                rt.anchorMin = new Vector2(0.5f - s * 0.5f, 0.5f - s * 0.5f);
                rt.anchorMax = new Vector2(0.5f + s * 0.5f, 0.5f + s * 0.5f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            else
            {
                number.text = d.number.ToString();
                number.color = glyph;
            }
        }
    }
}
