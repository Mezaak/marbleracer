using System.Collections;
using TMPro;
using UnityEngine;

namespace MarbleRace.Builder.UI
{
    /// <summary>Top bar (name, new/open/save, undo/redo, snap toggles, test) and the toast line.</summary>
    public class EditorHud : MonoBehaviour
    {
        [SerializeField] TrackEditorController editor;
        [SerializeField] TrackFilePanel filePanel;
        [SerializeField] TMP_InputField nameField;
        [SerializeField] UnityEngine.UI.Button newButton, openButton, saveButton, undoButton, redoButton, gridButton, angleButton, testButton, fitButton, raceButton, themeButton;
        [SerializeField] TMP_Text testLabel;
        [SerializeField] UnityEngine.UI.Image testIcon;
        [SerializeField] Sprite playSprite, stopSprite;
        [SerializeField] CanvasGroup editOnlyGroup;
        [SerializeField] TMP_Text toastText;
        [SerializeField] CanvasGroup toastGroup;
        [SerializeField] Color toggleOn = new Color(1f, 0.76f, 0.25f, 1f);
        [SerializeField] Color toggleOff = new Color(1f, 1f, 1f, 0.12f);

        Coroutine _toast;

        void Awake()
        {
            newButton.onClick.AddListener(editor.NewTrack);
            openButton.onClick.AddListener(filePanel.Show);
            saveButton.onClick.AddListener(() => editor.Save());
            undoButton.onClick.AddListener(editor.Undo);
            redoButton.onClick.AddListener(editor.Redo);
            gridButton.onClick.AddListener(() => { editor.GridSnap = !editor.GridSnap; Toast(editor.GridSnap ? "Izgaraya yapışma açık" : "Izgaraya yapışma kapalı"); Refresh(); });
            angleButton.onClick.AddListener(() => { editor.AngleSnap = !editor.AngleSnap; Toast(editor.AngleSnap ? "15° açı adımı açık" : "Serbest açı"); Refresh(); });
            testButton.onClick.AddListener(editor.ToggleTest);
            fitButton.onClick.AddListener(editor.FrameTrack);
            if (raceButton) raceButton.onClick.AddListener(editor.GoRace);
            if (themeButton) themeButton.onClick.AddListener(editor.CycleTheme);
            nameField.onEndEdit.AddListener(editor.Rename);
            editor.StateChanged += Refresh;
            editor.Toast += Toast;
            if (toastGroup) toastGroup.alpha = 0f;
        }

        void Start() => Refresh();

        void Refresh()
        {
            if (!nameField.isFocused) nameField.SetTextWithoutNotify(editor.TrackName);
            undoButton.interactable = editor.CanUndo && !editor.Testing;
            redoButton.interactable = editor.CanRedo && !editor.Testing;
            saveButton.image.color = editor.Dirty ? toggleOn : toggleOff;
            gridButton.image.color = editor.GridSnap ? toggleOn : toggleOff;
            angleButton.image.color = editor.AngleSnap ? toggleOn : toggleOff;
            testLabel.text = editor.Testing ? "Durdur" : "Test";
            if (testIcon) testIcon.sprite = editor.Testing ? stopSprite : playSprite;
            if (editOnlyGroup)
            {
                editOnlyGroup.interactable = !editor.Testing;
                editOnlyGroup.alpha = editor.Testing ? 0.35f : 1f;
            }
        }

        public void Toast(string msg)
        {
            if (!toastText) return;
            toastText.text = msg;
            if (_toast != null) StopCoroutine(_toast);
            _toast = StartCoroutine(ToastRoutine());
        }

        IEnumerator ToastRoutine()
        {
            toastGroup.alpha = 1f;
            yield return new WaitForSeconds(2.2f);
            for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                toastGroup.alpha = 1f - t / 0.4f;
                yield return null;
            }
            toastGroup.alpha = 0f;
        }
    }
}
