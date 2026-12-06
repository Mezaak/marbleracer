using UnityEngine;

namespace MarbleRace.Builder.UI
{
    /// <summary>
    /// Small toolbar that follows the selected piece: drag-to-rotate, drag-to-scale, flip, copy, delete.
    /// Sits just above the piece on screen and stays inside the safe area.
    /// </summary>
    public class SelectionHandles : MonoBehaviour
    {
        [SerializeField] TrackEditorController editor;
        [SerializeField] RectTransform bar;
        [SerializeField] HandleDrag rotateHandle;
        [SerializeField] HandleDrag scaleHandle;
        [SerializeField] UnityEngine.UI.Button flipButton;
        [SerializeField] UnityEngine.UI.Button copyButton;
        [SerializeField] UnityEngine.UI.Button deleteButton;
        [SerializeField] float gap = 24f;
        [Tooltip("Canvas units kept free at the top (top bar) and bottom (palette).")]
        [SerializeField] float topReserve = 270f;
        [SerializeField] float bottomReserve = 430f;

        Canvas _canvas;
        Vector2 _centerScreen, _startDir;
        float _startDist;

        void Awake()
        {
            _canvas = GetComponentInParent<Canvas>();
            flipButton.onClick.AddListener(editor.FlipSelected);
            copyButton.onClick.AddListener(editor.DuplicateSelected);
            deleteButton.onClick.AddListener(editor.DeleteSelected);

            rotateHandle.Began += p => { Center(); _startDir = p - _centerScreen; editor.BeginHandleEdit(); };
            rotateHandle.Dragged += p => editor.HandleRotate(Vector2.SignedAngle(_startDir, p - _centerScreen));
            rotateHandle.Ended += _ => editor.EndHandleEdit();

            scaleHandle.Began += p => { Center(); _startDist = Mathf.Max(20f, (p - _centerScreen).magnitude); _startDir = p - _centerScreen; editor.BeginHandleEdit(); };
            scaleHandle.Dragged += p =>
            {
                var d = p - _centerScreen;
                float uniform = d.magnitude / _startDist;
                // free-aspect pieces (walls, start area) stretch per axis
                var ratio = new Vector2(
                    Mathf.Abs(_startDir.x) > 20f ? Mathf.Abs(d.x / _startDir.x) : uniform,
                    Mathf.Abs(_startDir.y) > 20f ? Mathf.Abs(d.y / _startDir.y) : uniform);
                editor.HandleScale(editor.Selected && editor.Selected.Definition && editor.Selected.Definition.freeAspect ? ratio : new Vector2(uniform, uniform));
            };
            scaleHandle.Ended += _ => editor.EndHandleEdit();
        }

        void Center()
        {
            if (editor.Selected) _centerScreen = editor.WorldToScreen(editor.Selected.transform.position);
        }

        void LateUpdate()
        {
            var sel = editor.Selected;
            bool show = sel && !editor.Testing;
            if (bar.gameObject.activeSelf != show) bar.gameObject.SetActive(show);
            if (!show) return;

            // the piece's box in the parent's local (canvas) space
            var parent = (RectTransform)bar.parent;
            Camera uiCam = _canvas && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            float top = float.MinValue, minX = float.MaxValue, maxX = float.MinValue, bottom = float.MaxValue;
            foreach (var c in sel.WorldCorners())
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, editor.WorldToScreen(c), uiCam, out var l);
                top = Mathf.Max(top, l.y); bottom = Mathf.Min(bottom, l.y);
                minX = Mathf.Min(minX, l.x); maxX = Mathf.Max(maxX, l.x);
            }
            Rect r = parent.rect;
            Vector2 size = bar.rect.size;
            float hiLimit = r.yMax - topReserve, loLimit = r.yMin + bottomReserve;
            float x = Mathf.Clamp((minX + maxX) * 0.5f, r.xMin + size.x * 0.5f + 8f, r.xMax - size.x * 0.5f - 8f);
            float y = top + gap + size.y * 0.5f;
            if (y + size.y * 0.5f > hiLimit) y = bottom - gap - size.y * 0.5f;   // no room above: go below
            y = Mathf.Clamp(y, loLimit + size.y * 0.5f, hiLimit - size.y * 0.5f);
            bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0.5f);
            bar.anchoredPosition = new Vector2(x, y) - r.center;   // anchors sit at the parent centre
        }
    }
}
