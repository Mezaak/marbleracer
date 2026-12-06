using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace MarbleRace.Builder
{
    public struct PointerState
    {
        public int id;
        public Vector2 position;
        public bool began, ended;
        /// <summary>True when this pointer went down on a UI element (the world ignores it).</summary>
        public bool overUI;
    }

    /// <summary>Touches (Input System EnhancedTouch) with a mouse fallback for the desktop Editor.</summary>
    public static class PointerInput
    {
        static readonly HashSet<int> UiPointers = new HashSet<int>();
        static readonly List<RaycastResult> Hits = new List<RaycastResult>();
        static PointerEventData _ped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            UiPointers.Clear();
            _ped = null;
        }

        public static void Enable()
        {
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
        }

        public static void Read(List<PointerState> list)
        {
            list.Clear();
            UnityEngine.InputSystem.Utilities.ReadOnlyArray<Touch> touches;
            try { touches = Touch.activeTouches; }
            catch (System.InvalidOperationException)
            {
                // with domain reload off, the support flag can survive a play session while the
                // touch state underneath was torn down: switch it off and on again
                if (EnhancedTouchSupport.enabled) EnhancedTouchSupport.Disable();
                EnhancedTouchSupport.Enable();
                touches = Touch.activeTouches;
            }
            foreach (var t in touches)
            {
                var s = new PointerState
                {
                    id = t.touchId,
                    position = t.screenPosition,
                    began = t.phase == TouchPhase.Began,
                    ended = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled,
                };
                list.Add(Tag(s));
            }
            if (list.Count == 0 && Mouse.current != null)
            {
                var m = Mouse.current;
                if (m.leftButton.isPressed || m.leftButton.wasReleasedThisFrame)
                    list.Add(Tag(new PointerState
                    {
                        id = -1,
                        position = m.position.ReadValue(),
                        began = m.leftButton.wasPressedThisFrame,
                        ended = m.leftButton.wasReleasedThisFrame,
                    }));
            }
        }

        static PointerState Tag(PointerState s)
        {
            if (s.began)
            {
                if (IsOverUI(s.position)) UiPointers.Add(s.id); else UiPointers.Remove(s.id);
            }
            s.overUI = UiPointers.Contains(s.id);
            if (s.ended) UiPointers.Remove(s.id);
            return s;
        }

        public static bool IsOverUI(Vector2 screen)
        {
            var es = EventSystem.current;
            if (!es) return false;
            _ped ??= new PointerEventData(es);
            _ped.position = screen;
            Hits.Clear();
            es.RaycastAll(_ped, Hits);
            return Hits.Count > 0;
        }

        public static float ScrollDelta => Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
        public static Vector2 MousePosition => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        public static bool RightOrMiddleHeld => Mouse.current != null && (Mouse.current.rightButton.isPressed || Mouse.current.middleButton.isPressed);
        public static Vector2 MouseDelta => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;

        public static bool KeyDown(Key key) => Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;
        public static bool Ctrl => Keyboard.current != null && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed);
    }
}
