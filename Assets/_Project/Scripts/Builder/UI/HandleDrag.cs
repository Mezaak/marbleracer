using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MarbleRace.Builder.UI
{
    /// <summary>Raises begin/drag/end events with the pointer's screen position (for rotate/scale handles).</summary>
    public class HandleDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerDownHandler
    {
        public event Action<Vector2> Began;
        public event Action<Vector2> Dragged;
        public event Action<Vector2> Ended;

        // pointer-down claims the gesture so the ScrollRect / world input underneath ignore it
        public void OnPointerDown(PointerEventData e) { }
        public void OnBeginDrag(PointerEventData e) => Began?.Invoke(e.position);
        public void OnDrag(PointerEventData e) => Dragged?.Invoke(e.position);
        public void OnEndDrag(PointerEventData e) => Ended?.Invoke(e.position);
    }
}
