using System.Collections;
using System.Collections.Generic;
using MarbleRace.Marbles;
using MarbleRace.Race;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarbleRace.UI
{
    /// <summary>End of race: podium for the top three, the full list, replay / new race / lobby.</summary>
    public class ResultsPanel : MonoBehaviour
    {
        [SerializeField] RaceManager race;
        [SerializeField] GameObject root;
        [SerializeField] CanvasGroup group;
        [SerializeField] MarbleBadge[] podiumBadges = new MarbleBadge[3];
        [SerializeField] TMP_Text[] podiumNames = new TMP_Text[3];
        [SerializeField] TMP_Text[] podiumTimes = new TMP_Text[3];
        [SerializeField] RectTransform[] podiumBlocks = new RectTransform[3];
        [SerializeField] RectTransform listContent;
        [SerializeField] LeaderboardRow rowTemplate;
        [SerializeField] TMP_Text subtitle;
        [SerializeField] Button replayButton, newRaceButton, lobbyButton;
        [SerializeField] float delay = 1.6f;

        readonly List<LeaderboardRow> _rows = new List<LeaderboardRow>();
        Coroutine _show;

        void Awake()
        {
            rowTemplate.gameObject.SetActive(false);
            replayButton.onClick.AddListener(() => { Hide(); race.StartReplay(); });
            newRaceButton.onClick.AddListener(() => { Hide(); race.StartRace(); });
            lobbyButton.onClick.AddListener(() => { Hide(); race.Abort(); });
            race.PhaseChanged += OnPhase;
            root.SetActive(false);
        }

        void OnPhase()
        {
            if (race.Phase == RacePhase.Finished)
            {
                if (_show == null && !root.activeSelf) _show = StartCoroutine(ShowAfterDelay());
            }
            else if (race.Phase != RacePhase.Finished) Hide();
        }

        public void Hide()
        {
            if (_show != null) { StopCoroutine(_show); _show = null; }
            root.SetActive(false);
        }

        IEnumerator ShowAfterDelay()
        {
            yield return new WaitForSecondsRealtime(delay);
            _show = null;
            ShowNow();
        }

        public void ShowNow()
        {
            root.SetActive(true);
            group.alpha = 0f;
            var st = race.Standings;
            int finished = race.FinishOrder.Count;
            subtitle.text = $"{race.Track?.name}  ·  {finished}/{st.Count} bitirdi";
            replayButton.interactable = race.CanReplay;
            for (int i = 0; i < 3; i++)
            {
                bool has = i < st.Count && race.HasFinished(st[i]);
                podiumBlocks[i].gameObject.SetActive(has);
                if (!has) continue;
                var m = st[i];
                podiumBadges[i].Show(m.Data);
                podiumNames[i].text = m.DisplayName;
                podiumTimes[i].text = RaceHud.FormatTime(race.FinishTimeOf(m)) + " sn";
            }
            while (_rows.Count < st.Count)
            {
                var r = Instantiate(rowTemplate, listContent);
                r.gameObject.SetActive(true);
                _rows.Add(r);
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                if (i >= st.Count) { _rows[i].gameObject.SetActive(false); continue; }
                var m = st[i];
                _rows[i].gameObject.SetActive(true);
                float t = race.FinishTimeOf(m);
                string right = t >= 0 ? RaceHud.FormatTime(t) + " sn" : "Bitiremedi";
                _rows[i].Show(i + 1, m.Data, m.DisplayName, right, t >= 0);
            }
            StartCoroutine(FadeIn());
        }

        IEnumerator FadeIn()
        {
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime) { group.alpha = t / 0.3f; yield return null; }
            group.alpha = 1f;
        }
    }
}
