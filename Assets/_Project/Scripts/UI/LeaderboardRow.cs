using MarbleRace.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarbleRace.UI
{
    /// <summary>One line of a standings list: place, marble badge, name, time or progress.</summary>
    public class LeaderboardRow : MonoBehaviour
    {
        [SerializeField] TMP_Text place;
        [SerializeField] MarbleBadge badge;
        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text right;
        [SerializeField] Image background;

        static readonly Color Gold = new Color(1f, 0.8f, 0.25f), Silver = new Color(0.82f, 0.85f, 0.92f), Bronze = new Color(0.86f, 0.55f, 0.32f);

        public void Show(int p, MarbleData data, string displayName, string rightText, bool finished)
        {
            place.text = p.ToString();
            place.color = p == 1 ? Gold : p == 2 ? Silver : p == 3 ? Bronze : new Color(1, 1, 1, 0.75f);
            badge.Show(data);
            nameText.text = displayName;
            right.text = rightText;
            right.color = finished ? new Color(0.55f, 1f, 0.6f) : new Color(1, 1, 1, 0.6f);
            if (background) background.color = finished ? new Color(0.35f, 0.9f, 0.45f, 0.14f) : new Color(1, 1, 1, 0.06f);
        }
    }
}
