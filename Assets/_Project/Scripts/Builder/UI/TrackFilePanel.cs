using System.Collections.Generic;
using MarbleRace.Data;
using TMPro;
using UnityEngine;

namespace MarbleRace.Builder.UI
{
    /// <summary>"Parkurlarım" list: open a saved or sample track, delete a saved one (tap Sil twice).</summary>
    public class TrackFilePanel : MonoBehaviour
    {
        [SerializeField] TrackEditorController editor;
        [SerializeField] GameObject root;
        [SerializeField] RectTransform listContent;
        [SerializeField] GameObject rowTemplate;
        [SerializeField] UnityEngine.UI.Button closeButton;
        [SerializeField] TMP_Text emptyLabel;

        readonly List<GameObject> _rows = new List<GameObject>();

        void Awake()
        {
            rowTemplate.SetActive(false);
            closeButton.onClick.AddListener(Hide);
            root.SetActive(false);
        }

        public void Show()
        {
            if (editor.Testing) return;
            root.SetActive(true);
            Refresh();
        }

        public void Hide() => root.SetActive(false);

        void Refresh()
        {
            foreach (var r in _rows) Destroy(r);
            _rows.Clear();
            var files = TrackStore.List();
            if (emptyLabel) emptyLabel.gameObject.SetActive(files.Count == 0);
            foreach (var f in files)
            {
                var row = Instantiate(rowTemplate, listContent);
                row.SetActive(true);
                _rows.Add(row);
                var texts = row.GetComponentsInChildren<TMP_Text>(true);
                texts[0].text = f.name + (f.builtIn ? "  <size=70%><color=#FFC23F>ÖRNEK</color></size>" : "");
                var buttons = row.GetComponentsInChildren<UnityEngine.UI.Button>(true);
                var info = f;
                buttons[0].onClick.AddListener(() => { editor.Open(info); Hide(); });
                var del = buttons[1];
                del.gameObject.SetActive(!f.builtIn);
                var delLabel = del.GetComponentInChildren<TMP_Text>();
                bool armed = false;
                del.onClick.AddListener(() =>
                {
                    if (!armed) { armed = true; delLabel.text = "Emin misin?"; return; }
                    TrackStore.Delete(info);
                    Refresh();
                });
            }
        }
    }
}
