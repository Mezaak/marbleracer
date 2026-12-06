using System.Collections;
using System.Collections.Generic;
using MarbleRace.Data;
using MarbleRace.Race;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MarbleRace.UI
{
    /// <summary>Before a race: pick a track, see/edit the marbles, open the editor, start.</summary>
    public class LobbyPanel : MonoBehaviour
    {
        [SerializeField] RaceManager race;
        [SerializeField] RaceCamera raceCam;
        [SerializeField] RosterPanel roster;
        [SerializeField] MarbleDefaults defaults;
        [SerializeField] GameObject root;
        [SerializeField] RectTransform trackList;
        [SerializeField] Button trackTemplate;
        [SerializeField] RectTransform badgeStrip;
        [SerializeField] MarbleBadge badgeTemplate;
        [SerializeField] TMP_Text rosterText;
        [SerializeField] Button marblesButton, editorButton, startButton;
        [SerializeField] TMP_Text message;

        readonly List<Button> _tracks = new List<Button>();
        readonly List<MarbleBadge> _badges = new List<MarbleBadge>();
        readonly List<(TrackData data, string path)> _entries = new List<(TrackData, string)>();
        int _selected = -1;
        Coroutine _msg;

        static readonly Color On = new Color(1f, 0.76f, 0.25f), Off = new Color(1f, 1f, 1f, 0.1f);

        void Awake()
        {
            trackTemplate.gameObject.SetActive(false);
            badgeTemplate.gameObject.SetActive(false);
            marblesButton.onClick.AddListener(roster.Show);
            roster.Closed += RefreshRoster;
            editorButton.onClick.AddListener(OpenEditor);
            startButton.onClick.AddListener(StartRace);
            race.PhaseChanged += () => root.SetActive(race.Phase == RacePhase.Idle);
            if (message) message.text = "";
        }

        void Start()
        {
            RefreshTracks();
            RefreshRoster();
            root.SetActive(race.Phase == RacePhase.Idle);
        }

        public void RefreshTracks()
        {
            foreach (var b in _tracks) Destroy(b.gameObject);
            _tracks.Clear();
            _entries.Clear();
            int select = 0;
            if (RaceSession.Track != null && RaceSession.FromEditor)
                _entries.Add((RaceSession.Track, RaceSession.TrackPath));
            foreach (var f in TrackStore.List())
            {
                if (RaceSession.FromEditor && RaceSession.TrackPath != null && f.file == RaceSession.TrackPath) continue;
                var t = TrackStore.Load(f);
                if (t != null) _entries.Add((t, f.builtIn ? null : f.file));
            }
            for (int i = 0; i < _entries.Count; i++)
            {
                var b = Instantiate(trackTemplate, trackList);
                b.gameObject.SetActive(true);
                var texts = b.GetComponentsInChildren<TMP_Text>(true);
                var e = _entries[i];
                bool fromEditor = i == 0 && RaceSession.FromEditor && RaceSession.Track != null;
                texts[0].text = e.data.name;
                var env = MarbleRace.Scenery.EnvironmentBuilder.Current;
                string theme = env && env.Library ? env.Library.DisplayName(e.data.theme) : "";
                if (theme == e.data.name) theme = "";
                texts[1].text = fromEditor ? (theme == "" ? "editörden" : $"editörden · {theme}") : theme;
                int idx = i;
                b.onClick.AddListener(() => Select(idx));
                _tracks.Add(b);
            }
            if (_entries.Count > 0) Select(Mathf.Clamp(select, 0, _entries.Count - 1));
        }

        void Select(int i)
        {
            _selected = i;
            for (int k = 0; k < _tracks.Count; k++)
            {
                _tracks[k].image.color = k == i ? On : Off;
                foreach (var t in _tracks[k].GetComponentsInChildren<TMP_Text>(true))
                    t.color = k == i ? new Color(0.12f, 0.1f, 0.18f) : Color.white;
            }
            race.LoadTrack(_entries[i].data);
            raceCam.Snap();
        }

        void RefreshRoster()
        {
            var r = MarbleRosterStore.Load(defaults);
            rosterText.text = $"{r.Count} bilye yarışacak";
            int show = Mathf.Min(r.Count, 14);
            while (_badges.Count < show)
            {
                var b = Instantiate(badgeTemplate, badgeStrip);
                _badges.Add(b);
            }
            for (int i = 0; i < _badges.Count; i++)
            {
                if (i < show) _badges[i].Show(r.marbles[i]);
                else _badges[i].gameObject.SetActive(false);
            }
        }

        void StartRace()
        {
            if (_selected < 0) { Say("Önce bir parkur seç."); return; }
            if (!race.StartRace()) Say("Bu parkurda Başlangıç alanı ve Bitiş çizgisi olmalı.");
        }

        void OpenEditor()
        {
            if (_selected >= 0)
            {
                RaceSession.Track = _entries[_selected].data;
                RaceSession.TrackPath = _entries[_selected].path;
            }
            RaceSession.FromEditor = false;
            SceneManager.LoadScene(RaceSession.EditorScene);
        }

        void Say(string s)
        {
            if (!message) return;
            if (_msg != null) StopCoroutine(_msg);
            _msg = StartCoroutine(SayRoutine(s));
        }

        IEnumerator SayRoutine(string s)
        {
            message.text = s;
            yield return new WaitForSecondsRealtime(2.5f);
            message.text = "";
        }
    }
}
