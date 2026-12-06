using TMPro;
using UnityEngine;

namespace MarbleRace.Marbles
{
    public enum MarbleLabelMode { NumberAndName, NameOnly, NumberOnly, Hidden }

    /// <summary>
    /// Name tag floating above a marble. It is NOT parented to the marble (which rolls); it follows
    /// the marble's position and always faces the camera. Drawn on top of the track so it stays readable.
    /// </summary>
    public class MarbleLabel : MonoBehaviour
    {
        [SerializeField] TextMeshPro text;
        [SerializeField] float heightAboveMarble = 0.17f;

        Marble _target;
        Camera _cam;

        public void Bind(Marble target, MarbleLabelMode mode)
        {
            _target = target;
            if (!text) text = GetComponentInChildren<TextMeshPro>();
            string hex = ColorUtility.ToHtmlStringRGB(Color.Lerp(target.Color, Color.white, 0.25f));
            text.text = mode switch
            {
                MarbleLabelMode.NumberAndName => $"<color=#{hex}><b>{target.Number}</b></color> {target.DisplayName}",
                MarbleLabelMode.NameOnly => target.DisplayName,
                MarbleLabelMode.NumberOnly => $"<b>{target.Number}</b>",
                _ => "",
            };
            gameObject.SetActive(mode != MarbleLabelMode.Hidden);
            Follow();
        }

        void LateUpdate() => Follow();

        void Follow()
        {
            // hidden while packed in the hopper (they would only overlap), shown once racing
            bool show = _target && _target.gameObject.activeInHierarchy && _target.State != MarbleState.Waiting;
            if (text) text.enabled = show;
            if (!show) return;
            if (!_cam) _cam = Camera.main;
            Vector3 p = _target.transform.position;
            transform.position = new Vector3(p.x, p.y + _target.Radius + heightAboveMarble, p.z - 0.3f);
            if (_cam) transform.rotation = _cam.transform.rotation;
        }
    }
}
