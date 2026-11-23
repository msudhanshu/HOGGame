using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Game.Unity
{
    /// <summary>A tap on the sky this frame (touch or mouse), ignoring taps that land on UI.</summary>
    public static class SkyTapInput
    {
        static readonly List<RaycastResult> Hits = new List<RaycastResult>();

        public static bool TryGetTap(out Vector2 screenPosition)
        {
            screenPosition = default;
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return false;
            screenPosition = pointer.position.ReadValue();
            return !OverUi(screenPosition);
        }

        static bool OverUi(Vector2 position)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            Hits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = position }, Hits);
            return Hits.Count > 0;
        }
    }
}
