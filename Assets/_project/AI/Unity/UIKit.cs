using TMPro;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>Small helpers for building UI in code, with the colours of the team's papyrus panels.</summary>
    internal static class UIKit
    {
        public static readonly Color Ink = new(0.20f, 0.11f, 0.07f);
        public static readonly Color Paper = new(0.95f, 0.87f, 0.68f);
        public static readonly Color Night = new(0.11f, 0.07f, 0.05f, 0.90f);
        public static readonly Color Teal = new(0.15f, 0.45f, 0.42f);
        public static readonly Color Red = new(0.75f, 0.38f, 0.28f);
        public static readonly Color Grey = new(0.60f, 0.57f, 0.52f);
        public static readonly Color Amber = new(0.90f, 0.55f, 0.15f);
        public static readonly Color Gold = new(0.83f, 0.65f, 0.30f);
        // Blue is for what villagers teach the player, and for what they think the player knows.
        public static readonly Color Blue = new(0.36f, 0.72f, 1.00f);
        public static readonly Color DimBlue = new(0.26f, 0.52f, 0.82f);
        public static readonly Color DeepBlue = new(0.03f, 0.12f, 0.30f, 0.97f);
        public static readonly Color TeachBlue = new(0.13f, 0.32f, 0.56f);

        private static TMP_FontAsset letters;

        /// <summary>
        /// The default font with every letter it has, such as the ones in Egyptian transliterations. It lives in
        /// memory: TextMesh Pro would otherwise add the letters to its shared font file in the project.
        /// </summary>
        public static TMP_FontAsset Letters
        {
            get
            {
                if (letters)
                    return letters;
                var source = TMP_Settings.defaultFontAsset.fallbackFontAssetTable
                    .Find(font => font && font.sourceFontFile);
                return letters = source ? TMP_FontAsset.CreateFontAsset(source.sourceFontFile)
                    : TMP_Settings.defaultFontAsset;
            }
        }

        public static Canvas Canvas(string name, Transform parent, int order, bool clickable)
        {
            var canvas = new GameObject(name).AddComponent<Canvas>();
            canvas.transform.SetParent(parent, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;
            Portrait.Watch(scaler);
            if (clickable)
                canvas.gameObject.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>A canvas in the world. It has no raycaster, so it never blocks click-to-walk.</summary>
        public static Canvas WorldCanvas(string name, Transform parent, Vector2 size, float metresPerPixel)
        {
            var canvas = new GameObject(name).AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            // Sharper text than the default of one texture pixel per unit.
            canvas.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3;
            var rect = (RectTransform)canvas.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.pivot = new Vector2(0.5f, 0);
            rect.localScale = Vector3.one * metresPerPixel;
            return canvas;
        }

        /// <summary>Turns a world canvas to the camera and brings it in front of nearby scenery.</summary>
        /// <param name="lift">Metres to move up on screen.</param>
        public static void FaceCamera(Canvas canvas, Camera view, Vector3 position, float lift = 0)
        {
            const float towardsCamera = 3;
            var facing = view.transform.rotation;
            // The village camera is orthographic, so moving along its axis changes nothing but the depth.
            if (view.orthographic)
                position -= facing * Vector3.forward * towardsCamera;
            canvas.transform.SetPositionAndRotation(position + facing * Vector3.up * lift, facing);
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>A rectangle measured in pixels from the parent's bottom left corner.</summary>
        public static RectTransform Box(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = Rect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static RectTransform Stretch(RectTransform rect, float inset = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
            return rect;
        }

        public static Image Fill(RectTransform rect, Color color, bool blocksClicks = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = blocksClicks;
            return image;
        }

        public static TMP_Text Text(RectTransform rect, float size, Color color, TextAlignmentOptions alignment)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        public static Button Button(RectTransform rect, string caption, Color color)
        {
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = Fill(rect, color, blocksClicks: true);
            // Keyboard focus would let Space or Enter press the button again while drawing.
            var colors = button.colors;
            colors.highlightedColor = new Color(1, 0.93f, 0.75f);
            colors.pressedColor = new Color(0.72f, 0.82f, 0.78f);
            colors.disabledColor = new Color(0.48f, 0.43f, 0.39f, 0.60f);
            button.colors = colors;
            var hover = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            hover.callback.AddListener(_ => { if (button.interactable && AIWorld.Instance) AIWorld.Instance.PlayHover(); });
            rect.gameObject.AddComponent<EventTrigger>().triggers.Add(hover);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (!string.IsNullOrEmpty(caption))
            {
                var label = Text(Stretch(Rect("Caption", rect)), 22, Paper, TextAlignmentOptions.Center);
                label.text = caption;
                label.fontStyle = FontStyles.Bold;
            }
            return button;
        }
    }
}
