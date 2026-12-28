using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace EgyptianVillage
{
    /// <summary>
    /// Fingers in the village. A short tap is a click. A finger that slides turns the camera, and two fingers zoom.
    /// Fingers that begin on a button or a panel belong to that. It reads the screen once in each frame.
    /// </summary>
    internal static class VillageTouch
    {
        /// <summary>How far a finger may move in a tap, as a part of the screen's height, or of an upright screen's width.</summary>
        private const float Slack = 0.035f;

        private static int frame = -1;
        private static bool isTouching, onPanel, isDrag, tapped;
        private static Vector2 start, last, moved;
        private static float spread, pinch = 1;

        public static bool IsTouching
        {
            get
            {
                Read();
                return isTouching;
            }
        }

        public static bool Tapped(out Vector2 at)
        {
            Read();
            at = start;
            return tapped;
        }

        /// <param name="pinched">Above 1 when two fingers move apart.</param>
        public static bool Dragged(out Vector2 delta, out float pinched)
        {
            Read();
            delta = moved;
            pinched = pinch;
            return moved != Vector2.zero || pinch != 1;
        }

        private static void Read()
        {
            if (frame == Time.frameCount)
                return;
            frame = Time.frameCount;
            tapped = false;
            moved = Vector2.zero;
            pinch = 1;
            if (Touchscreen.current is not { } screen)
                return;

            TouchControl first = null, second = null;
            foreach (var touch in screen.touches)
            {
                if (!touch.press.isPressed && !touch.press.wasPressedThisFrame)
                    continue;
                if (first == null)
                    first = touch;
                else
                    second ??= touch;
            }
            // A quick tap can begin and end within one frame, so the beginning is looked at first.
            if (first != null && !isTouching)
            {
                isTouching = true;
                isDrag = false;
                spread = 0;
                start = last = first.startPosition.ReadValue();
                onPanel = VillageInteractionUI.PointerOverUI(start);
            }
            if (!isTouching)
                return;
            if (first == null || !first.press.isPressed && second == null)
            {
                isTouching = false;
                tapped = !isDrag && !onPanel;
                return;
            }

            var at = first.position.ReadValue();
            if (second != null)
            {
                isDrag = true;
                float now = Vector2.Distance(at, second.position.ReadValue());
                if (spread > 0 && now > 0 && !onPanel)
                    pinch = now / spread;
                spread = now;
            }
            else
            {
                // When one of two fingers leaves, the other one goes on from where it is.
                if (spread > 0)
                    last = at;
                spread = 0;
                isDrag |= Vector2.Distance(at, start)
                    > Slack * (Thoth.AI.Game.Portrait.IsOn ? Thoth.AI.Game.Portrait.ShortSide : Screen.height);
                if (isDrag && !onPanel)
                    moved = at - last;
            }
            if (isDrag || spread > 0)
                last = at;
        }
    }
}
