using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EgyptianVillage
{
    [ExecuteAlways]
    [RequireComponent(typeof(CinemachineCamera), typeof(CinemachineFollow))]
    public sealed class VillageCameraControls : MonoBehaviour
    {
        [SerializeField] private Camera gameCamera;
        [SerializeField, Range(-180f, 180f)] private float yaw = 45f;
        [SerializeField, Range(28f, 72f)] private float pitch = 49f;
        [SerializeField, Range(2.8f, 7f)] private float zoom = 4.2f;
        [SerializeField, Min(1f)] private float followDistance = 10.7f;
        [SerializeField, Min(0f)] private float degreesPerPixel = 0.19f;
        [SerializeField, Min(0f)] private float zoomStep = 0.45f;

        private CinemachineCamera virtualCamera;
        private CinemachineFollow follow;
        private bool dragging;
        // How far the picture is moved up or down, as a share of the screen's height. Only upright.
        private float lift;

        private void OnEnable()
        {
            virtualCamera = GetComponent<CinemachineCamera>();
            follow = GetComponent<CinemachineFollow>();
            if (Application.IsPlaying(gameObject))
                ReleaseCursor();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!Application.IsPlaying(gameObject))
                return;

            dragging = false;
            if (focused)
                ReleaseCursor();
        }

        private void Update()
        {
            if (Application.IsPlaying(gameObject) && gameCamera != null)
            {
                if (Mouse.current is { } mouse)
                    ReadMouse(mouse);
                ReadTouch();
            }

            var rotation = Quaternion.Euler(pitch, yaw, 0);
            if (Application.IsPlaying(gameObject))
                rotation = Quaternion.Slerp(transform.rotation, rotation, 1 - Mathf.Exp(-12 * Time.deltaTime));
            // While playing, always turn: at a high frame rate one step is too small for Angle to see, and the camera
            // would stop short of where the player dragged it.
            if (Application.IsPlaying(gameObject) || Quaternion.Angle(transform.rotation, rotation) > 0.01f)
                transform.rotation = rotation;

            // An upright screen shows only a narrow strip, so the camera takes in more.
            float wider = Thoth.AI.Game.Portrait.IsOn ? 1.4f : 1;
            float size = zoom * wider;
            var offset = rotation * Vector3.back * (followDistance * wider);
            // There the lists are at the top and the bar at the bottom, and the player walks in the middle of what is left.
            var game = Application.IsPlaying(gameObject) && Thoth.AI.Game.Portrait.IsOn ? Thoth.AI.Game.AIWorld.Instance : null;
            float wanted = game && game.Bar ? 0.5f - game.Bar.PlayerHeight : 0;
            lift = Thoth.AI.Game.Portrait.IsOn ? Mathf.Lerp(lift, wanted, 1 - Mathf.Exp(-4 * Time.deltaTime)) : 0;
            if (lift != 0)
                offset += rotation * Vector3.up * (lift * 2 * size);
            if (follow.FollowOffset != offset)
                follow.FollowOffset = offset;

            var lens = virtualCamera.Lens;
            if (!Mathf.Approximately(lens.OrthographicSize, size))
            {
                lens.OrthographicSize = Application.IsPlaying(gameObject)
                    ? Mathf.Lerp(lens.OrthographicSize, size, 1 - Mathf.Exp(-12 * Time.deltaTime)) : size;
                virtualCamera.Lens = lens;
            }
        }

        private void ReadMouse(Mouse mouse)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (!dragging && !mouse.rightButton.wasPressedThisFrame && Mathf.Approximately(scroll, 0f))
                return;

            var pointer = mouse.position.ReadValue();
            bool overGame = !DictionaryController.IsAnyOpen && gameCamera.pixelRect.Contains(pointer)
                && !VillageInteractionUI.PointerOverUI(pointer);
            if (mouse.rightButton.wasPressedThisFrame)
                dragging = overGame;
            if (!mouse.rightButton.isPressed)
                dragging = false;

            if (dragging && overGame)
            {
                Thoth.AI.Game.AIWorld.Instance?.ReleaseMeetingFrame();
                var delta = mouse.delta.ReadValue();
                yaw = Mathf.Repeat(yaw + delta.x * degreesPerPixel + 180f, 360f) - 180f;
                pitch = Mathf.Clamp(pitch - delta.y * degreesPerPixel, 28f, 72f);
            }

            if (overGame && !Mathf.Approximately(scroll, 0f))
            {
                Thoth.AI.Game.AIWorld.Instance?.ReleaseMeetingFrame();
                float steps = Mathf.Sign(scroll) * Mathf.Max(1f, Mathf.Abs(scroll) / 120f);
                zoom = Mathf.Clamp(zoom - steps * zoomStep, 2.8f, 7f);
            }
        }

        /// <summary>One finger turns the camera, two fingers bring it nearer.</summary>
        private void ReadTouch()
        {
            if (!VillageTouch.Dragged(out var delta, out float pinch) || DictionaryController.IsAnyOpen)
                return;
            Thoth.AI.Game.AIWorld.Instance?.ReleaseMeetingFrame();
            // The same finger movement turns the village by the same angle on every screen.
            float across = Thoth.AI.Game.Portrait.IsOn ? Thoth.AI.Game.Portrait.ShortSide : Screen.height;
            float scale = 900f / Mathf.Max(1, across) * degreesPerPixel;
            yaw = Mathf.Repeat(yaw + delta.x * scale + 180f, 360f) - 180f;
            pitch = Mathf.Clamp(pitch - delta.y * scale, 28f, 72f);
            zoom = Mathf.Clamp(zoom / pinch, 2.8f, 7f);
        }

        public void RotateBy(float degrees)
        {
            Thoth.AI.Game.AIWorld.Instance?.ReleaseMeetingFrame();
            yaw = Mathf.Repeat(yaw + degrees + 180, 360) - 180;
        }

        public void TiltBy(float degrees)
        {
            Thoth.AI.Game.AIWorld.Instance?.ReleaseMeetingFrame();
            pitch = Mathf.Clamp(pitch + degrees, 28, 72);
        }

        public void ZoomBy(float steps)
        {
            Thoth.AI.Game.AIWorld.Instance?.ReleaseMeetingFrame();
            zoom = Mathf.Clamp(zoom - steps * zoomStep, 2.8f, 7f);
        }

        private static void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
