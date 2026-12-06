using System.Collections;
using System.Collections.Generic;
using MarbleRace.Marbles;
using MarbleRace.Race;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarbleRace.UI
{
    /// <summary>In-race screen: timer, pause, 1x/2x, camera mode, countdown, live leaderboard, finish callouts.</summary>
    public class RaceHud : MonoBehaviour
    {
        [SerializeField] RaceManager race;
        [SerializeField] RaceCamera raceCam;
        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text timer;
        [SerializeField] TMP_Text trackName;
        [SerializeField] Button pauseButton, speedButton, cameraButton, exitButton;
        [SerializeField] Image pauseIcon;
        [SerializeField] Sprite pauseSprite, playSprite;
        [SerializeField] TMP_Text speedLabel, cameraLabel;
        [SerializeField] TMP_Text countdown;
        [SerializeField] GameObject pausedOverlay;
        [SerializeField] RectTransform board;
        [SerializeField] LeaderboardRow rowTemplate;
        [SerializeField] int rows = 8;
        [SerializeField] TMP_Text callout;
        [SerializeField] CanvasGroup calloutGroup;
        [SerializeField] TMP_Text boardTitle;

        readonly List<LeaderboardRow> _rows = new List<LeaderboardRow>();
        Coroutine _countAnim, _calloutAnim;
        float _boardRefresh;

        void Awake()
        {
            rowTemplate.gameObject.SetActive(false);
            for (int i = 0; i < rows; i++)
            {
                var r = Instantiate(rowTemplate, board);
                r.name = "Row" + (i + 1);
                _rows.Add(r);
            }
            pauseButton.onClick.AddListener(race.TogglePause);
            speedButton.onClick.AddListener(race.ToggleSpeed);
            cameraButton.onClick.AddListener(() => { raceCam.ToggleMode(); Refresh(); });
            exitButton.onClick.AddListener(race.Abort);
            race.PhaseChanged += Refresh;
            race.CountdownTick += OnCountdown;
            race.MarbleFinished += OnFinished;
            race.MarbleRescued += m => Callout($"{m.DisplayName} pistten çıktı, başa alındı");
            countdown.gameObject.SetActive(false);
            calloutGroup.alpha = 0f;
        }

        void Start() => Refresh();

        void Refresh()
        {
            bool show = race.Phase == RacePhase.Countdown || race.Phase == RacePhase.Racing || race.Phase == RacePhase.Replay;
            group.alpha = show ? 1f : 0f;
            group.blocksRaycasts = show;
            group.interactable = show;
            pauseIcon.sprite = race.Paused ? playSprite : pauseSprite;
            speedLabel.text = race.Speed > 1.5f ? "2x" : "1x";
            speedButton.image.color = race.Speed > 1.5f ? new Color(1f, 0.76f, 0.25f) : new Color(1, 1, 1, 0.12f);
            speedLabel.color = race.Speed > 1.5f ? new Color(0.12f, 0.1f, 0.18f) : Color.white;
            cameraLabel.text = raceCam.Mode == RaceCameraMode.Leader ? "Lider" : "Genel";
            pausedOverlay.SetActive(race.Paused && show);
            if (race.Track != null) trackName.text = race.IsReplaying ? $"<color=#FFC23F>TEKRAR</color>  {race.Track.name}" : race.Track.name;
            if (race.Phase != RacePhase.Countdown) countdown.gameObject.SetActive(false);
            UpdateBoard();
        }

        void Update()
        {
            if (race.Phase == RacePhase.Idle) return;
            timer.text = FormatTime(race.RaceTime);
            _boardRefresh -= Time.unscaledDeltaTime;
            if (_boardRefresh <= 0f) { _boardRefresh = 0.2f; UpdateBoard(); }
        }

        public static string FormatTime(float t)
        {
            int m = Mathf.FloorToInt(t / 60f);
            float s = t - m * 60;
            return m > 0 ? $"{m}:{s:00.0}" : $"{s:0.0}";
        }

        void UpdateBoard()
        {
            var st = race.Standings;
            int n = Mathf.Min(_rows.Count, st.Count);
            boardTitle.text = $"Sıralama  <size=75%><color=#FFFFFF99>{race.FinishedCount}/{race.Marbles.Count}</color></size>";
            for (int i = 0; i < _rows.Count; i++)
            {
                if (i >= n) { _rows[i].gameObject.SetActive(false); continue; }
                var m = st[i];
                _rows[i].gameObject.SetActive(true);
                float ft = race.FinishTimeOf(m);
                string right = ft >= 0 ? FormatTime(ft) : $"%{Mathf.RoundToInt(race.ProgressOf(m) * 100)}";
                _rows[i].Show(i + 1, m.Data, m.DisplayName, right, ft >= 0);
            }
        }

        void OnCountdown(int v)
        {
            if (_countAnim != null) StopCoroutine(_countAnim);
            _countAnim = StartCoroutine(Pop(v > 0 ? v.ToString() : "BAŞLA!", v > 0 ? Color.white : new Color(1f, 0.8f, 0.25f)));
        }

        IEnumerator Pop(string text, Color c)
        {
            countdown.gameObject.SetActive(true);
            countdown.text = text;
            countdown.color = c;
            var rt = countdown.rectTransform;
            for (float t = 0; t < 0.9f; t += Time.unscaledDeltaTime)
            {
                if (race.Paused) { yield return null; continue; }
                float k = t / 0.9f;
                rt.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, Mathf.SmoothStep(0, 1, Mathf.Min(1, k * 3f)));
                countdown.alpha = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
                yield return null;
            }
            countdown.gameObject.SetActive(false);
        }

        void OnFinished(Marble m, int place, float time)
        {
            if (place <= 3) Callout($"{place}. {m.DisplayName}  <size=80%>{FormatTime(time)} sn</size>");
            UpdateBoard();
        }

        void Callout(string msg)
        {
            callout.text = msg;
            if (_calloutAnim != null) StopCoroutine(_calloutAnim);
            _calloutAnim = StartCoroutine(CalloutRoutine());
        }

        IEnumerator CalloutRoutine()
        {
            calloutGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(1.8f);
            for (float t = 0; t < 0.35f; t += Time.unscaledDeltaTime) { calloutGroup.alpha = 1f - t / 0.35f; yield return null; }
            calloutGroup.alpha = 0f;
        }
    }
}
