using MarbleRace.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarbleRace.UI
{
    public class RosterRow : MonoBehaviour
    {
        [SerializeField] MarbleBadge badge;
        [SerializeField] Button badgeButton;
        [SerializeField] TMP_InputField nameField;
        [SerializeField] TMP_InputField numberField;
        [SerializeField] Button faceButton;
        [SerializeField] TMP_Text faceLabel;
        [SerializeField] Button deleteButton;

        RosterPanel _panel;
        MarbleData _data;

        public void Init(RosterPanel panel)
        {
            _panel = panel;
            badgeButton.onClick.AddListener(() => { _panel.NextColor(_data); Refresh(); });
            faceButton.onClick.AddListener(() => { _panel.NextFace(_data); Refresh(); });
            nameField.onEndEdit.AddListener(s => { _panel.SetName(_data, s); Refresh(); });
            numberField.onEndEdit.AddListener(s => _panel.SetNumber(_data, s));
            deleteButton.onClick.AddListener(() => _panel.Remove(_data));
        }

        public void Bind(MarbleData d)
        {
            _data = d;
            Refresh();
        }

        public void SetCanDelete(bool can) => deleteButton.interactable = can;

        void Refresh()
        {
            badge.Show(_data);
            nameField.SetTextWithoutNotify(_data.name);
            numberField.SetTextWithoutNotify(_data.number.ToString());
            faceLabel.text = _data.face switch
            {
                MarbleFaceKind.Icon => "İkon",
                MarbleFaceKind.Photo => "Foto",
                _ => "Numara",
            };
        }
    }
}
