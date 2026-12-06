using System;
using System.Collections.Generic;
using MarbleRace.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarbleRace.UI
{
    /// <summary>
    /// "Bilyeler": edit the roster (2–50 marbles). Tap the badge for the next colour, the face button
    /// to cycle number / icons / photo, type name and number. Saved to marbles.json on close.
    /// </summary>
    public class RosterPanel : MonoBehaviour
    {
        [SerializeField] MarbleDefaults defaults;
        [SerializeField] MarbleIconLibrary icons;
        [SerializeField] GameObject root;
        [SerializeField] RectTransform listContent;
        [SerializeField] RosterRow rowTemplate;
        [SerializeField] TMP_Text countText;
        [SerializeField] Button addButton, closeButton, resetButton;

        public event Action Closed;
        public MarbleRoster Roster { get; private set; }

        readonly List<RosterRow> _rows = new List<RosterRow>();
        bool _resetArmed;

        void Awake()
        {
            if (icons) MarbleBadge.Icons = icons;
            rowTemplate.gameObject.SetActive(false);
            addButton.onClick.AddListener(Add);
            closeButton.onClick.AddListener(Close);
            resetButton.onClick.AddListener(ResetToDefaults);
            root.SetActive(false);
        }

        public void Show()
        {
            Roster = MarbleRosterStore.Load(defaults);
            _resetArmed = false;
            resetButton.GetComponentInChildren<TMP_Text>().text = "Varsayılan";
            root.SetActive(true);
            Rebuild();
        }

        public void Close()
        {
            Roster.Validate();
            MarbleRosterStore.Save(Roster);
            MarbleImageStore.DeleteUnused(Roster);
            root.SetActive(false);
            Closed?.Invoke();
        }

        void Add()
        {
            var m = Roster.Add();
            if (m == null) return;
            Rebuild();
            var sr = listContent.GetComponentInParent<ScrollRect>();
            if (sr) { Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = 0f; }
        }

        void ResetToDefaults()
        {
            if (!_resetArmed)
            {
                _resetArmed = true;
                resetButton.GetComponentInChildren<TMP_Text>().text = "Emin misin?";
                return;
            }
            Roster = MarbleRosterStore.CreateDefault(defaults);
            _resetArmed = false;
            resetButton.GetComponentInChildren<TMP_Text>().text = "Varsayılan";
            Rebuild();
        }

        void Rebuild()
        {
            while (_rows.Count < Roster.Count)
            {
                var r = Instantiate(rowTemplate, listContent);
                r.Init(this);
                _rows.Add(r);
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                bool on = i < Roster.Count;
                _rows[i].gameObject.SetActive(on);
                if (on) _rows[i].Bind(Roster.marbles[i]);
            }
            countText.text = $"{Roster.Count} bilye  <size=70%><color=#FFFFFF88>(en az {MarbleRoster.MinMarbles}, en çok {MarbleRoster.MaxMarbles})</color></size>";
            addButton.interactable = Roster.CanAdd;
            foreach (var r in _rows) r.SetCanDelete(Roster.CanRemove);
        }

        // ---- row callbacks

        internal void NextColor(MarbleData d)
        {
            int idx = 0;
            for (int i = 0; i < MarblePalette.Count; i++)
                if (ColorUtility.ToHtmlStringRGB(MarblePalette.Get(i)) == ColorUtility.ToHtmlStringRGB(d.Color)) { idx = i + 1; break; }
            d.Color = MarblePalette.Get(idx % MarblePalette.Count);
        }

        internal void NextFace(MarbleData d)
        {
            var list = icons ? icons.icons : new List<MarbleIconLibrary.Icon>();
            switch (d.face)
            {
                case MarbleFaceKind.Number:
                    if (list.Count > 0) { d.face = MarbleFaceKind.Icon; d.iconId = list[0].id; }
                    break;
                case MarbleFaceKind.Icon:
                    int i = list.FindIndex(x => x.id == d.iconId);
                    if (i >= 0 && i + 1 < list.Count) d.iconId = list[i + 1].id;
                    else d.face = string.IsNullOrEmpty(d.photoFile) ? MarbleFaceKind.Number : MarbleFaceKind.Photo;
                    break;
                default:
                    d.face = MarbleFaceKind.Number;
                    break;
            }
        }

        internal void SetName(MarbleData d, string s)
        {
            s = (s ?? "").Trim();
            if (s.Length > 0) d.name = s.Length > 16 ? s.Substring(0, 16) : s;
        }

        /// <summary>Numbers stay unique: taking a used number swaps it with that marble.</summary>
        internal void SetNumber(MarbleData d, string s)
        {
            if (!int.TryParse(s, out int n)) return;
            n = Mathf.Clamp(n, 1, MarbleRoster.MaxNumber);
            var other = Roster.marbles.Find(m => m != d && m.number == n);
            if (other != null) other.number = d.number;
            d.number = n;
            Rebuild();
        }

        internal void Remove(MarbleData d)
        {
            if (Roster.Remove(d.id)) Rebuild();
        }
    }
}
