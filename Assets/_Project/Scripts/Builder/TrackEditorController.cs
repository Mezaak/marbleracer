using System;
using System.Collections;
using System.Collections.Generic;
using MarbleRace.Core;
using MarbleRace.Data;
using MarbleRace.Marbles;
using MarbleRace.Track;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MarbleRace.Builder
{
    /// <summary>
    /// Touch-first track builder.
    ///   1 finger on a piece: select + drag       1 finger on empty space: pan (tap = deselect)
    ///   2 fingers: rotate + scale the selected piece, or pan + zoom the view when nothing is selected
    ///   Desktop: mouse wheel zoom, right/middle drag pan, Del, R/Shift+R, F, Ctrl+D, Ctrl+Z/Y
    /// Ends snap together magnetically; optional grid and 15° angle snapping.
    /// </summary>
    public class TrackEditorController : MonoBehaviour
    {
        [Header("Scene")]
        [SerializeField] TrackPieceCatalog catalog;
        [SerializeField] Transform trackRoot;
        [SerializeField] Camera cam;
        [SerializeField] LineRenderer selectionOutline;

        [Header("Test race")]
        [SerializeField] MarbleSpawner spawner;
        [SerializeField] MarbleDefaults defaults;
        [SerializeField] float settleTime = 1f;

        [Header("New track")]
        [SerializeField] TextAsset newTrackTemplate;

        [Header("Snapping")]
        [SerializeField] float gridStep = 0.25f;
        [SerializeField] float angleStep = 15f;
        [SerializeField] float magnetRadius = 0.3f;
        [SerializeField] float dragThresholdPx = 14f;

        [Header("View")]
        [SerializeField] float minZoom = 2f;
        [SerializeField] float maxZoom = 24f;

        public TrackPieceCatalog Catalog => catalog;
        public TrackPiece Selected { get; private set; }
        public bool Testing { get; private set; }
        public bool GridSnap { get; set; }
        public bool AngleSnap { get; set; } = true;
        public string TrackName { get; private set; } = "Yeni Parkur";
        public string CurrentPath { get; private set; }
        public bool Dirty { get; private set; }
        public bool CanUndo => _undo.CanUndo;
        public bool CanRedo => _undo.CanRedo;
        public Camera Camera => cam;

        /// <summary>Anything the UI shows changed (selection, name, undo, mode...).</summary>
        public event Action StateChanged;
        public event Action<string> Toast;

        readonly UndoStack _undo = new UndoStack();
        readonly List<PointerState> _ptrs = new List<PointerState>();
        readonly List<PointerState> _world = new List<PointerState>();

        enum Gesture { None, PendingTap, DragPiece, Pan, PinchPiece, PinchView }
        Gesture _gesture;
        Vector2 _downScreen, _grabOffset, _lastScreen;
        string _before;
        int _lastCount;
        // pinch baseline
        float _pinchDist0, _pinchAngle0, _rot0, _ortho0;
        Vector2 _scale0, _pinchMid0World;
        Vector3 _savedCamPos;
        float _savedOrtho;

        // ------------------------------------------------------------------ lifecycle

        void Awake()
        {
            if (!cam) cam = Camera.main;
            PointerInput.Enable();
        }

        void Start()
        {
            // coming back from the race screen: reopen the track that was raced
            if (MarbleRace.Race.RaceSession.Track != null)
            {
                LoadTrack(MarbleRace.Race.RaceSession.Track, MarbleRace.Race.RaceSession.TrackPath);
                if (MarbleRace.Race.RaceSession.TrackPath == null) { Dirty = true; NotifyState(); }
            }
            else NewTrack();
        }

        /// <summary>Hands the current track to the race scene (unsaved changes included).</summary>
        public void GoRace()
        {
            if (Testing) StopTest();
            var problem = Validate();
            if (problem != null) { Toast?.Invoke(problem); return; }
            MarbleRace.Race.RaceSession.Track = CurrentTrack();
            MarbleRace.Race.RaceSession.TrackPath = Dirty ? null : CurrentPath;
            MarbleRace.Race.RaceSession.FromEditor = true;
            UnityEngine.SceneManagement.SceneManager.LoadScene(MarbleRace.Race.RaceSession.RaceScene);
        }

        void Update()
        {
            ReadPointers();
            HandleViewInput();
            if (!Testing)
            {
                HandleEditGestures();
                HandleKeys();
            }
            UpdateOutline();
        }

        // ------------------------------------------------------------------ input

        void ReadPointers()
        {
            PointerInput.Read(_ptrs);
            _world.Clear();
            foreach (var p in _ptrs) if (!p.overUI) _world.Add(p);
        }

        void HandleViewInput()
        {
            float scroll = PointerInput.ScrollDelta;
            if (Mathf.Abs(scroll) > 0.01f && !PointerInput.IsOverUI(PointerInput.MousePosition))
                ZoomAt(PointerInput.MousePosition, scroll > 0 ? 0.88f : 1.14f);
            if (PointerInput.RightOrMiddleHeld)
                PanByScreenDelta(PointerInput.MouseDelta);
            // while testing, one/two fingers only move the view
            if (Testing) ViewOnlyGestures();
        }

        void ViewOnlyGestures()
        {
            if (_world.Count == 1)
            {
                var p = _world[0];
                if (p.began || _lastCount != 1) _lastScreen = p.position;
                PanByScreenDelta(p.position - _lastScreen);
                _lastScreen = p.position;
            }
            else if (_world.Count == 2) PinchViewStep();
            _lastCount = _world.Count;
        }

        void HandleEditGestures()
        {
            int count = _world.Count;
            if (count != _lastCount)
            {
                // finger count changed: finish the old gesture, start a fresh one so nothing jumps
                if (_lastCount >= 2 || count >= 2) EndGesture(false);
                if (count == 2) BeginPinch();
                _lastCount = count;
            }

            if (count == 1) OneFinger(_world[0]);
            else if (count == 2) PinchStep();
            else if (count == 0 && _gesture != Gesture.None) EndGesture(true);
        }

        void OneFinger(PointerState p)
        {
            Vector2 world = ScreenToWorld(p.position);
            if (p.began)
            {
                _downScreen = p.position;
                _lastScreen = p.position;
                var hit = Pick(world);
                if (hit)
                {
                    if (hit != Selected) Select(hit);
                    _grabOffset = (Vector2)hit.transform.position - world;
                    _before = Snapshot();
                    _gesture = Gesture.PendingTap;
                }
                else _gesture = Gesture.Pan;
                return;
            }

            bool moved = (p.position - _downScreen).magnitude > dragThresholdPx * ScreenScale;
            switch (_gesture)
            {
                case Gesture.PendingTap:
                    if (moved && Selected) _gesture = Gesture.DragPiece;
                    break;
                case Gesture.DragPiece:
                    if (Selected) MoveSelected(world + _grabOffset);
                    break;
                case Gesture.Pan:
                    if (moved) PanByScreenDelta(p.position - _lastScreen);
                    break;
            }
            _lastScreen = p.position;

            if (p.ended)
            {
                if (_gesture == Gesture.Pan && !moved) Select(null);   // tap on empty space
                EndGesture(true);
            }
        }

        void BeginPinch()
        {
            var a = _world[0].position; var b = _world[1].position;
            _pinchDist0 = Mathf.Max(1f, (a - b).magnitude);
            _pinchAngle0 = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            _ortho0 = cam.orthographicSize;
            _pinchMid0World = ScreenToWorld((a + b) * 0.5f);
            if (Selected)
            {
                _gesture = Gesture.PinchPiece;
                _before = Snapshot();
                _rot0 = Selected.Rotation;
                _scale0 = Selected.Scale;
            }
            else _gesture = Gesture.PinchView;
        }

        void PinchStep()
        {
            if (_gesture == Gesture.PinchView) { PinchViewStep(); return; }
            if (_gesture != Gesture.PinchPiece || !Selected) return;
            var a = _world[0].position; var b = _world[1].position;
            float ratio = (a - b).magnitude / _pinchDist0;
            float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            float rot = _rot0 + Mathf.DeltaAngle(_pinchAngle0, angle);
            Selected.Place(Selected.transform.position, rot, _scale0 * ratio, Selected.Flipped);
            NotifyState();
        }

        void PinchViewStep()
        {
            if (_world.Count < 2) return;
            var a = _world[0].position; var b = _world[1].position;
            if (_gesture != Gesture.PinchView || _pinchDist0 <= 0f) { BeginPinchView(a, b); return; }
            float ratio = _pinchDist0 / Mathf.Max(1f, (a - b).magnitude);
            cam.orthographicSize = Mathf.Clamp(_ortho0 * ratio, minZoom, maxZoom);
            // keep the world point that started under the fingers' midpoint under it
            Vector2 now = ScreenToWorld((a + b) * 0.5f);
            MoveCamera(_pinchMid0World - now);
        }

        void BeginPinchView(Vector2 a, Vector2 b)
        {
            _gesture = Gesture.PinchView;
            _pinchDist0 = Mathf.Max(1f, (a - b).magnitude);
            _ortho0 = cam.orthographicSize;
            _pinchMid0World = ScreenToWorld((a + b) * 0.5f);
        }

        void EndGesture(bool commit)
        {
            if (Selected && (_gesture == Gesture.DragPiece || _gesture == Gesture.PinchPiece))
            {
                FinishTransform();
                Commit(_before);   // also when a second finger interrupts a drag
            }
            _gesture = Gesture.None;
            _pinchDist0 = 0f;
        }

        void HandleKeys()
        {
            if (Keyboard.current == null) return;
            bool ctrl = PointerInput.Ctrl;
            if (ctrl && PointerInput.KeyDown(Key.Z)) Undo();
            else if (ctrl && PointerInput.KeyDown(Key.Y)) Redo();
            else if (ctrl && PointerInput.KeyDown(Key.D)) DuplicateSelected();
            else if (ctrl && PointerInput.KeyDown(Key.S)) Save();
            if (!Selected) return;
            if (PointerInput.KeyDown(Key.Delete) || PointerInput.KeyDown(Key.Backspace)) DeleteSelected();
            else if (PointerInput.KeyDown(Key.R)) RotateSelectedBy(Keyboard.current.shiftKey.isPressed ? -angleStep : angleStep);
            else if (PointerInput.KeyDown(Key.F)) FlipSelected();
        }

        // ------------------------------------------------------------------ view

        float ScreenScale => Screen.dpi > 0 ? Screen.dpi / 160f : 1f;

        public Vector2 ScreenToWorld(Vector2 screen)
        {
            var ray = cam.ScreenPointToRay(screen);
            if (Mathf.Abs(ray.direction.z) < 1e-5f) return ray.origin;
            float t = -ray.origin.z / ray.direction.z;
            return ray.origin + ray.direction * t;
        }

        public Vector2 WorldToScreen(Vector3 world) => cam.WorldToScreenPoint(world);

        void PanByScreenDelta(Vector2 screenDelta)
        {
            if (screenDelta.sqrMagnitude < 1e-4f) return;
            Vector2 a = ScreenToWorld(Vector2.zero), b = ScreenToWorld(screenDelta);
            MoveCamera(a - b);
        }

        void MoveCamera(Vector2 worldDelta)
        {
            cam.transform.position += new Vector3(worldDelta.x, worldDelta.y, 0f);
        }

        void ZoomAt(Vector2 screen, float factor)
        {
            Vector2 before = ScreenToWorld(screen);
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * factor, minZoom, maxZoom);
            MoveCamera(before - ScreenToWorld(screen));
        }

        /// <summary>Puts the whole box on screen (the camera looks down at a fixed pitch).</summary>
        public void Frame(Bounds b, float margin = 0.6f)
        {
            float pitch = cam.transform.eulerAngles.x * Mathf.Deg2Rad;
            Vector3 center = new Vector3(b.center.x, b.center.y, 0f);
            cam.transform.position = center - cam.transform.forward * 25f;
            float byH = b.size.y * Mathf.Cos(pitch) * 0.5f + margin;
            float byW = (b.size.x * 0.5f + margin) / Mathf.Max(0.1f, cam.aspect);
            cam.orthographicSize = Mathf.Clamp(Mathf.Max(byH, byW), minZoom, maxZoom);
        }

        public void FrameTrack()
        {
            var b = TrackBuilder.WorldBounds(trackRoot);
            if (b.size.sqrMagnitude > 0.01f) Frame(b);
        }

        // ------------------------------------------------------------------ picking + selection

        TrackPiece Pick(Vector2 world)
        {
            TrackPiece best = null;
            float bestArea = float.MaxValue;
            foreach (Transform child in trackRoot)
            {
                if (!child.gameObject.activeSelf) continue;
                var p = child.GetComponent<TrackPiece>();
                if (!p || !p.Contains(world)) continue;
                // the smallest box wins, so small parts on top of big ones stay reachable
                float area = p.PickArea;
                if (p == Selected) area *= 0.5f;
                if (area < bestArea) { bestArea = area; best = p; }
            }
            return best;
        }

        public void Select(TrackPiece p)
        {
            Selected = p;
            NotifyState();
        }

        void UpdateOutline()
        {
            if (!selectionOutline) return;
            bool show = Selected && !Testing;
            selectionOutline.enabled = show;
            if (!show) return;
            var c = Selected.WorldCorners();
            Vector3 toCam = -cam.transform.forward * 2f;
            selectionOutline.positionCount = 4;
            for (int i = 0; i < 4; i++) selectionOutline.SetPosition(i, c[i] + toCam);
            selectionOutline.loop = true;
            selectionOutline.widthMultiplier = cam.orthographicSize * 0.008f;
        }

        // ------------------------------------------------------------------ editing

        void MoveSelected(Vector2 pos)
        {
            if (GridSnap) pos = new Vector2(Mathf.Round(pos.x / gridStep) * gridStep, Mathf.Round(pos.y / gridStep) * gridStep);
            Selected.Place(pos, Selected.Rotation, Selected.Scale, Selected.Flipped);
            NotifyState();
        }

        /// <summary>End of a drag/pinch: angle snap, then pull loose ends onto nearby ends.</summary>
        void FinishTransform()
        {
            if (!Selected) return;
            float rot = Selected.Rotation;
            if (AngleSnap) rot = Mathf.Round(rot / angleStep) * angleStep;
            Selected.Place(Selected.transform.position, rot, Selected.Scale, Selected.Flipped);
            Magnet(Selected);
            NotifyState();
        }

        void Magnet(TrackPiece p)
        {
            if (!p.HasEndpoints) return;
            Vector2[] mine = { p.WorldEntry, p.WorldExit };
            float best = magnetRadius;
            Vector2 offset = Vector2.zero;
            foreach (Transform child in trackRoot)
            {
                var o = child.GetComponent<TrackPiece>();
                if (!o || o == p || !o.HasEndpoints || !child.gameObject.activeSelf) continue;
                Vector2[] theirs = { o.WorldEntry, o.WorldExit };
                foreach (var a in mine)
                foreach (var b in theirs)
                {
                    float d = Vector2.Distance(a, b);
                    if (d < best) { best = d; offset = b - a; }
                }
            }
            if (offset != Vector2.zero)
                p.Place((Vector2)p.transform.position + offset, p.Rotation, p.Scale, p.Flipped);
        }

        public TrackPiece AddPiece(TrackPieceDefinition def)
        {
            if (Testing || def == null) return null;
            if (def.unique)
            {
                foreach (Transform child in trackRoot)
                {
                    var existing = child.GetComponent<TrackPiece>();
                    if (existing && existing.Definition == def && child.gameObject.activeSelf)
                    {
                        Select(existing);
                        Toast?.Invoke($"Parkurda zaten bir {def.displayName} var.");
                        return existing;
                    }
                }
            }
            string before = Snapshot();
            var p = TrackBuilder.Spawn(def, trackRoot);
            Vector2 pos = ScreenToWorld(new Vector2(Screen.width * 0.5f, Screen.height * 0.55f));
            p.Place(pos, 0f, Vector2.one, false);

            // building a chain: if the selected piece has a free exit, attach the new piece's entry to it
            if (Selected && Selected.HasEndpoints && p.HasEndpoints)
            {
                bool goingLeft = Selected.WorldExit.x < Selected.WorldEntry.x;
                bool newGoesLeft = p.WorldExit.x < p.WorldEntry.x;
                bool flip = goingLeft != newGoesLeft && def.flipMode == PieceFlipMode.Mirror;
                float rot = Selected.Rotation;
                p.Place(pos, rot, Vector2.one, flip);
                Vector2 delta = Selected.WorldExit - p.WorldEntry;
                p.Place(pos + delta, rot, Vector2.one, flip);
            }
            Select(p);
            Commit(before);
            return p;
        }

        public void DeleteSelected()
        {
            if (!Selected || Testing) return;
            string before = Snapshot();
            var go = Selected.gameObject;
            Selected = null;
            go.SetActive(false);
            Destroy(go);
            Commit(before);
        }

        public void DuplicateSelected()
        {
            if (!Selected || Testing || Selected.Definition == null) return;
            if (Selected.Definition.unique) { Toast?.Invoke($"{Selected.Definition.displayName} parkurda tek olabilir."); return; }
            string before = Snapshot();
            var src = Selected;
            var p = TrackBuilder.Spawn(src.Definition, trackRoot);
            p.Place((Vector2)src.transform.position + new Vector2(0.4f, -0.4f), src.Rotation, src.Scale, src.Flipped);
            Select(p);
            Commit(before);
        }

        public void FlipSelected()
        {
            if (!Selected || Testing) return;
            if (Selected.Definition && Selected.Definition.flipMode == PieceFlipMode.None) { Toast?.Invoke("Bu parça simetrik."); return; }
            string before = Snapshot();
            Selected.Place(Selected.transform.position, Selected.Rotation, Selected.Scale, !Selected.Flipped);
            Commit(before);
        }

        public void RotateSelectedBy(float deg)
        {
            if (!Selected || Testing) return;
            string before = Snapshot();
            Selected.Place(Selected.transform.position, Selected.Rotation + deg, Selected.Scale, Selected.Flipped);
            Magnet(Selected);
            Commit(before);
        }

        // --- handle drags (called by the on-screen rotate/scale handles) ---
        public void BeginHandleEdit()
        {
            if (!Selected) return;
            _before = Snapshot();
            _rot0 = Selected.Rotation;
            _scale0 = Selected.Scale;
        }

        public void HandleRotate(float deltaDeg)
        {
            if (!Selected) return;
            float rot = _rot0 + deltaDeg;
            if (AngleSnap) rot = Mathf.Round(rot / angleStep) * angleStep;
            Selected.Place(Selected.transform.position, rot, Selected.Scale, Selected.Flipped);
            NotifyState();
        }

        public void HandleScale(Vector2 ratio)
        {
            if (!Selected) return;
            var s = Selected.Definition && Selected.Definition.freeAspect ? Vector2.Scale(_scale0, ratio) : _scale0 * ratio.x;
            Selected.Place(Selected.transform.position, Selected.Rotation, s, Selected.Flipped);
            NotifyState();
        }

        public void EndHandleEdit()
        {
            if (!Selected) return;
            Magnet(Selected);
            Commit(_before);
        }

        // ------------------------------------------------------------------ undo / files

        string Snapshot() => TrackBuilder.Capture(trackRoot, TrackName, Theme).ToJson(false);

        void Commit(string before)
        {
            if (before == null) return;
            if (before == Snapshot()) { NotifyState(); return; }
            _undo.Push(before);
            Dirty = true;
            NotifyState();
        }

        public void Undo() => Restore(_undo.Undo(Snapshot()));
        public void Redo() => Restore(_undo.Redo(Snapshot()));

        void Restore(string json)
        {
            if (json == null || Testing) return;
            int sel = Selected ? Selected.transform.GetSiblingIndex() : -1;
            var t = TrackData.FromJson(json);
            TrackBuilder.Build(t, catalog, trackRoot);
            if ((t.theme ?? "") != Theme) { Theme = t.theme ?? ""; ApplyTheme(); }
            StartCoroutine(ReselectNextFrame(sel));
            Dirty = true;
            NotifyState();
        }

        IEnumerator ReselectNextFrame(int index)
        {
            Selected = null;
            yield return null;   // destroyed pieces are gone after this frame
            if (index >= 0 && index < trackRoot.childCount) Selected = trackRoot.GetChild(index).GetComponent<TrackPiece>();
            NotifyState();
        }

        /// <summary>Scenery theme id of the open track ("" = studio).</summary>
        public string Theme { get; private set; } = "";

        public string ThemeName
        {
            get
            {
                var env = MarbleRace.Scenery.EnvironmentBuilder.Current;
                return env && env.Library ? env.Library.DisplayName(Theme) : MarbleRace.Scenery.ThemeLibrary.StudioName;
            }
        }

        /// <summary>Next scenery theme (undoable).</summary>
        public void CycleTheme()
        {
            var env = MarbleRace.Scenery.EnvironmentBuilder.Current;
            if (Testing || !env || !env.Library) return;
            string before = Snapshot();
            Theme = env.Library.NextId(Theme);
            ApplyTheme();
            Commit(before);
            Toast?.Invoke("Tema: " + ThemeName);
        }

        void ApplyTheme()
        {
            var env = MarbleRace.Scenery.EnvironmentBuilder.Current;
            if (!env) return;
            // a roomy area: the track grows while it is edited
            var b = TrackBuilder.WorldBounds(trackRoot);
            if (b.size.sqrMagnitude < 0.01f) b = new Bounds(new Vector3(0, 2, 0), Vector3.zero);
            b.Encapsulate(new Vector3(-4f, -6f, 0f));
            b.Encapsulate(new Vector3(4f, 10f, 0f));
            env.Apply(Theme, b, "editor");
        }

        public void Rename(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0 || name == TrackName) { NotifyState(); return; }
            if (name.Length > 32) name = name.Substring(0, 32);
            TrackName = name;
            Dirty = true;
            NotifyState();
        }

        public void NewTrack()
        {
            if (Testing) StopTest();
            var t = newTrackTemplate ? TrackData.FromJson(newTrackTemplate.text) : new TrackData();
            t.name = "Yeni Parkur";
            LoadTrack(t, null);
        }

        public void Open(TrackFileInfo info)
        {
            var t = TrackStore.Load(info);
            if (t == null) { Toast?.Invoke("Parkur açılamadı."); return; }
            // a built-in sample is read-only: it opens as an unsaved copy
            LoadTrack(t, info.builtIn ? null : info.file);
            if (info.builtIn) { Dirty = true; Toast?.Invoke("Örnek parkur kopya olarak açıldı."); }
        }

        void LoadTrack(TrackData t, string path)
        {
            if (Testing) StopTest();
            Selected = null;
            TrackBuilder.Build(t, catalog, trackRoot);
            TrackName = t.name;
            Theme = t.theme ?? "";
            ApplyTheme();
            CurrentPath = path;
            Dirty = false;
            _undo.Clear();
            StartCoroutine(FrameNextFrame());
            NotifyState();
        }

        IEnumerator FrameNextFrame()
        {
            yield return null;
            FrameTrack();
        }

        public bool Save()
        {
            if (Testing) return false;
            if (TrackStore.NameTaken(TrackName, CurrentPath))
            {
                Toast?.Invoke($"\"{TrackName}\" adında bir parkur zaten var. Başka bir ad ver.");
                return false;
            }
            var t = TrackBuilder.Capture(trackRoot, TrackName, Theme);
            var problems = Validate();
            CurrentPath = TrackStore.Save(t, CurrentPath);
            Dirty = false;
            Toast?.Invoke(problems == null ? "Kaydedildi." : "Kaydedildi. " + problems);
            NotifyState();
            return true;
        }

        /// <summary>Null if the track can be raced, otherwise what is missing.</summary>
        public string Validate()
        {
            bool spawn = TrackBuilder.FindInTrack<SpawnArea>(trackRoot);
            bool finish = TrackBuilder.FindInTrack<FinishLine>(trackRoot);
            if (!spawn && !finish) return "Başlangıç alanı ve bitiş çizgisi eksik.";
            if (!spawn) return "Başlangıç alanı eksik.";
            if (!finish) return "Bitiş çizgisi eksik.";
            return null;
        }

        public TrackData CurrentTrack() => TrackBuilder.Capture(trackRoot, TrackName, Theme);

        // ------------------------------------------------------------------ test race

        public void ToggleTest()
        {
            if (Testing) StopTest(); else StartTest();
        }

        public void StartTest()
        {
            if (Testing) return;
            var spawn = TrackBuilder.FindInTrack<SpawnArea>(trackRoot);
            if (!spawn) { Toast?.Invoke("Test için bir Başlangıç alanı ekle."); return; }
            Select(null);
            _savedCamPos = cam.transform.position;
            _savedOrtho = cam.orthographicSize;
            Testing = true;
            _gesture = Gesture.None;

            var roster = MarbleRosterStore.Load(defaults);
            var marbles = new List<Marble>(spawner.Spawn(roster));
            int seed = RaceRandom.BeginRace();
            RaceRandom.RandomizeScene();
            spawn.CloseGate();
            spawn.Arrange(marbles);
            if (marbles.Count > spawn.Capacity(marbles[0].Radius))
                Toast?.Invoke("Başlangıç alanı küçük; büyüt ki bilyeler sığsın.");
            FrameTrack();
            StartCoroutine(Release(spawn, marbles));
            Debug.Log($"[TrackEditor] Test race, seed {seed}, {marbles.Count} marbles");
            NotifyState();
        }

        IEnumerator Release(SpawnArea spawn, List<Marble> marbles)
        {
            yield return new WaitForSeconds(settleTime);
            spawn.OpenGate();
            RaceSimulation.Start();
            foreach (var m in marbles) m.Release();

            // safety net: a marble that leaves the track is dropped back in at the start
            var b = TrackBuilder.WorldBounds(trackRoot);
            float floor = b.min.y - 3f;
            var wait = new WaitForSeconds(0.25f);
            while (Testing)
            {
                foreach (var m in marbles)
                {
                    if (!m || !m.IsRacing) continue;
                    var p = m.Body.position;
                    if (p.y < floor || p.x < b.min.x - 3f || p.x > b.max.x + 3f)
                    {
                        m.Body.position = spawn.Center + new Vector2(RaceRandom.Signed(spawn.Size.x * 0.3f), -spawn.Size.y * 0.5f - 0.3f);
                        m.Body.linearVelocity = Vector2.zero;
                        Toast?.Invoke($"{m.DisplayName} pistten çıktı, başa alındı.");
                    }
                }
                yield return wait;
            }
        }

        public void StopTest()
        {
            if (!Testing) return;
            StopAllCoroutines();
            RaceSimulation.Stop();
            spawner.Clear();
            var spawn = TrackBuilder.FindInTrack<SpawnArea>(trackRoot);
            if (spawn) spawn.CloseGate();
            Testing = false;
            cam.transform.position = _savedCamPos;
            cam.orthographicSize = _savedOrtho;
            NotifyState();
        }

        void NotifyState() => StateChanged?.Invoke();

        void OnDisable()
        {
            if (Testing) RaceSimulation.Stop();
        }
    }
}
