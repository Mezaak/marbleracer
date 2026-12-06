using System.Collections.Generic;
using MarbleRace.Data;
using TMPro;
using UnityEngine;

namespace MarbleRace.Builder.UI
{
    /// <summary>Bottom drawer: category tabs + a horizontal strip of piece buttons. Tap a piece to add it.</summary>
    public class PiecePalette : MonoBehaviour
    {
        [SerializeField] TrackEditorController editor;
        [SerializeField] RectTransform tabRow;
        [SerializeField] RectTransform itemContent;
        [SerializeField] UnityEngine.UI.ScrollRect scroll;
        [SerializeField] UnityEngine.UI.Button tabTemplate;
        [SerializeField] UnityEngine.UI.Button itemTemplate;
        [SerializeField] Color tabOn = new Color(1f, 0.76f, 0.25f);
        [SerializeField] Color tabOff = new Color(1f, 1f, 1f, 0.12f);

        readonly List<(PieceCategory cat, UnityEngine.UI.Button btn)> _tabs = new List<(PieceCategory, UnityEngine.UI.Button)>();
        readonly List<GameObject> _items = new List<GameObject>();
        CanvasGroup _group;

        void Start()
        {
            _group = GetComponent<CanvasGroup>();
            tabTemplate.gameObject.SetActive(false);
            itemTemplate.gameObject.SetActive(false);
            var used = new List<PieceCategory>();
            foreach (var d in editor.Catalog.pieces) if (d && !used.Contains(d.category)) used.Add(d.category);
            used.Sort();
            foreach (var cat in used)
            {
                var b = Instantiate(tabTemplate, tabRow);
                b.gameObject.SetActive(true);
                b.name = "Tab_" + cat;
                b.GetComponentInChildren<TMP_Text>().text = TrackPieceCatalog.CategoryName(cat);
                var c = cat;
                b.onClick.AddListener(() => Show(c));
                _tabs.Add((cat, b));
            }
            if (used.Count > 0) Show(used[0]);
            editor.StateChanged += () => { if (_group) { _group.alpha = editor.Testing ? 0f : 1f; _group.blocksRaycasts = !editor.Testing; } };
        }

        public void Show(PieceCategory cat)
        {
            foreach (var (c, b) in _tabs)
            {
                b.image.color = c == cat ? tabOn : tabOff;
                b.GetComponentInChildren<TMP_Text>().color = c == cat ? new Color(0.12f, 0.1f, 0.18f) : Color.white;
            }
            foreach (var go in _items) Destroy(go);
            _items.Clear();
            foreach (var def in editor.Catalog.pieces)
            {
                if (!def || def.category != cat) continue;
                var b = Instantiate(itemTemplate, itemContent);
                b.gameObject.SetActive(true);
                b.name = "Item_" + def.id;
                b.GetComponentInChildren<TMP_Text>().text = def.displayName;
                var raw = b.GetComponentInChildren<UnityEngine.UI.RawImage>();
                if (raw) raw.texture = def.icon;
                var d = def;
                b.onClick.AddListener(() => editor.AddPiece(d));
                _items.Add(b.gameObject);
            }
            if (scroll) scroll.horizontalNormalizedPosition = 0f;
        }
    }
}
