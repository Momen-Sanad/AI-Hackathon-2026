using System.Collections.Generic;
using System.Linq;
using Thoth.AI.Game;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace EgyptianVillage
{
    [DefaultExecutionOrder(210)]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class VillageInteractionUI : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Texture2D parchment;

        private static readonly Color Ink = new(0.18f, 0.10f, 0.06f);
        private static readonly Color Paper = new(0.95f, 0.87f, 0.68f);
        private static readonly Color Gold = new(0.71f, 0.46f, 0.20f);
        private static readonly List<RaycastResult> PointerHits = new();
        private static PointerEventData pointerEvent;
        private static EventSystem pointerEventSystem;

        private readonly Dictionary<IsInteractable, RectTransform> labels = new();
        private NavMeshAgent agent;
        private Collider probe;
        private RectTransform canvas;
        private RectTransform nameLabels;
        private RectTransform reader;
        private RectTransform panel;
        private TextMeshProUGUI title;
        private TextMeshProUGUI body;
        private ScrollRect scroll;
        private RectTransform close;
        private bool isLongForm;
        public bool IsReading => reader && reader.gameObject.activeSelf;

        /// <summary>The names on the screen now, for what has to keep clear of them.</summary>
        public IEnumerable<RectTransform> ShownNames => labels.Values.Where(label => label.gameObject.activeInHierarchy);

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (!viewCamera)
                viewCamera = Camera.main;

            var sensor = new GameObject("Interaction Probe");
            sensor.transform.SetParent(transform, false);
            var rigidbody = sensor.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;
            // Asleep, it would not notice who it stands beside.
            rigidbody.sleepThreshold = 0f;
            var capsule = sensor.AddComponent<CapsuleCollider>();
            capsule.isTrigger = true;
            capsule.radius = 0.24f;
            capsule.height = 1.6f;
            capsule.center = new Vector3(0f, 0.8f, 0f);
            probe = capsule;

            canvas = Rect("Village Interaction", transform);
            var overlay = canvas.gameObject.AddComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder = 10;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = 0.5f;
            Portrait.Watch(scaler);
            canvas.gameObject.AddComponent<GraphicRaycaster>();

            nameLabels = Rect("Nearby Names", canvas);
            Stretch(nameLabels, Vector2.zero, Vector2.zero);
            BuildReader();
            Portrait.Layout(this, Arrange);
        }

        private static Vector2 LabelSize =>
            Portrait.IsOn ? new Vector2(244f, 78f) : new Vector2(244f, Application.isMobilePlatform ? 64f : 42f);

        /// <summary>What differs on a phone held upright, and back again.</summary>
        private void Arrange()
        {
            // At the upper right corner of the parchment. Upright it is high enough for a finger.
            close.offsetMin = Portrait.IsOn ? new Vector2(-134f, -84f) : new Vector2(-134f, -71f);
            close.offsetMax = Portrait.IsOn ? new Vector2(-34f, -8f) : new Vector2(-34f, -26f);
            foreach (var label in labels.Values)
                label.sizeDelta = LabelSize;
            if (IsReading)
                SizeReader();
        }

        private void SizeReader()
        {
            panel.anchorMin = isLongForm ? new Vector2(0.12f, 0.10f) : new Vector2(0.23f, 0.29f);
            panel.anchorMax = isLongForm ? new Vector2(0.88f, 0.90f) : new Vector2(0.77f, 0.71f);
            if (!Portrait.IsOn)
                return;
            // Across almost the whole width. The height stays.
            panel.anchorMin = new Vector2(0.02f, panel.anchorMin.y);
            panel.anchorMax = new Vector2(0.98f, panel.anchorMax.y);
        }

        private void OnEnable()
        {
            probe.enabled = true;
            canvas.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            if (probe)
                probe.enabled = false;
            if (!canvas)
                return;

            CloseReader();
            foreach (var label in labels.Values)
                Destroy(label.gameObject);
            labels.Clear();
            canvas.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (reader.gameObject.activeSelf && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                CloseReader();
        }

        private void LateUpdate()
        {
            if (!viewCamera)
                return;

            foreach (var entry in labels)
            {
                var label = entry.Value;
                var screen = viewCamera.WorldToScreenPoint(entry.Key.LabelPosition);
                bool visible = screen.z >= viewCamera.nearClipPlane && viewCamera.pixelRect.Contains(screen);
                label.gameObject.SetActive(visible);
                if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(nameLabels, screen,
                        null, out var position))
                    label.anchoredPosition = position;
            }
        }

        internal bool TryInteractAt(RaycastHit hit)
        {
            if (!isActiveAndEnabled || IsReading)
                return false;
            foreach (var target in labels.Keys)
            {
                if (!target || Vector3.Distance(hit.point, target.transform.position) > 1.3f)
                    continue;
                var root = target.transform.parent;
                if (hit.collider.transform == target.transform || root && hit.collider.transform.IsChildOf(root))
                {
                    target.TryInteract(this);
                    return true;
                }
            }
            return false;
        }

        internal bool IsProximityProbe(Collider other) => isActiveAndEnabled && other == probe;

        internal void ShowLabel(IsInteractable target)
        {
            if (labels.ContainsKey(target))
                return;

            var button = Button(target.DisplayName, nameLabels, target.DisplayName, Paper, Ink);
            var label = (RectTransform)button.transform;
            label.sizeDelta = LabelSize;
            label.localScale = Vector3.one;
            button.onClick.AddListener(() => target.TryInteract(this));
            labels.Add(target, label);
        }

        internal void HideLabel(IsInteractable target)
        {
            if (labels.Remove(target, out var label))
            {
                label.gameObject.SetActive(false);
                Destroy(label.gameObject);
            }
        }

        internal void ShowText(string heading, string text, bool longForm)
        {
            if (agent.isOnNavMesh)
                agent.ResetPath();

            isLongForm = longForm;
            SizeReader();
            title.text = heading;
            body.text = text;
            nameLabels.gameObject.SetActive(false);
            reader.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }

        private void CloseReader()
        {
            reader.gameObject.SetActive(false);
            nameLabels.gameObject.SetActive(true);
        }

        internal static bool PointerOverUI(Vector2 position)
        {
            var system = EventSystem.current;
            if (!system)
                return false;

            // Read the current hit rather than the Input System's cached hover from the previous frame.
            if (pointerEventSystem != system)
            {
                pointerEvent = new PointerEventData(system);
                pointerEventSystem = system;
            }
            pointerEvent.position = position;
            system.RaycastAll(pointerEvent, PointerHits);
            bool hit = PointerHits.Exists(result => result.module is GraphicRaycaster);
            PointerHits.Clear();
            return hit;
        }

        private void BuildReader()
        {
            reader = Rect("Reading Overlay", canvas);
            Stretch(reader, Vector2.zero, Vector2.zero);
            Fill(reader, new Color(0.07f, 0.05f, 0.03f, 0.73f));

            panel = Rect("Parchment", reader);
            Fill(panel, Gold);
            var lining = Rect("Paper", panel);
            Stretch(lining, Vector2.one * 5f, Vector2.one * -5f);
            if (parchment)
            {
                var background = lining.gameObject.AddComponent<RawImage>();
                background.texture = parchment;
                // Sample the undecorated interior of the dictionary art below its baked-in title.
                background.uvRect = new Rect(0.13f, 0.15f, 0.74f, 0.61f);
                background.raycastTarget = false;
            }
            else
                Fill(lining, Paper).raycastTarget = false;

            title = Text("Heading", panel, 35f, Ink, TextAlignmentOptions.MidlineLeft);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(36f, -82f);
            title.rectTransform.offsetMax = new Vector2(-150f, -18f);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true;
            title.fontSizeMin = 20f;
            title.fontSizeMax = 35f;

            close = (RectTransform)Button("Close", panel, "Close", Ink, Paper).transform;
            close.anchorMin = Vector2.one;
            close.anchorMax = Vector2.one;
            close.offsetMin = new Vector2(-134f, -71f);
            close.offsetMax = new Vector2(-34f, -26f);
            close.GetComponent<Button>().onClick.AddListener(CloseReader);

            var divider = Rect("Rule", panel);
            divider.anchorMin = new Vector2(0, 1);
            divider.anchorMax = Vector2.one;
            divider.offsetMin = new Vector2(36f, -88f);
            divider.offsetMax = new Vector2(-36f, -86f);
            Fill(divider, Gold).raycastTarget = false;

            var scrollArea = Rect("Text Scroll", panel);
            Stretch(scrollArea, new Vector2(36f, 26f), new Vector2(-34f, -103f));
            scroll = scrollArea.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 12f;

            var viewport = Rect("Viewport", scrollArea);
            Stretch(viewport, Vector2.zero, new Vector2(-28f, 0));
            Fill(viewport, Color.clear);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = viewport;

            body = Text("Text", viewport, 24f, Ink, TextAlignmentOptions.TopLeft);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.richText = false;
            body.lineSpacing = 8f;
            body.paragraphSpacing = 12f;
            body.rectTransform.anchorMin = new Vector2(0f, 1f);
            body.rectTransform.anchorMax = Vector2.one;
            body.rectTransform.pivot = new Vector2(0.5f, 1f);
            body.rectTransform.offsetMin = new Vector2(0f, 0f);
            body.rectTransform.offsetMax = new Vector2(-8f, 0f);
            var fitter = body.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = body.rectTransform;

            var track = Rect("Scrollbar", scrollArea);
            track.anchorMin = new Vector2(1f, 0f);
            track.anchorMax = Vector2.one;
            track.offsetMin = new Vector2(-15f, 0f);
            track.offsetMax = Vector2.zero;
            Fill(track, new Color(0.35f, 0.21f, 0.11f, 0.22f));
            var slide = Rect("Sliding Area", track);
            Stretch(slide, Vector2.one * 2f, Vector2.one * -2f);
            var handle = Rect("Handle", slide);
            Stretch(handle, Vector2.zero, Vector2.zero);
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.targetGraphic = Fill(handle, Gold);
            scrollbar.handleRect = handle;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            reader.gameObject.SetActive(false);
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Stretch(RectTransform rect, Vector2 insetMin, Vector2 insetMax)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = insetMin;
            rect.offsetMax = insetMax;
        }

        private static Image Fill(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, float size, Color color,
            TextAlignmentOptions alignment)
        {
            var text = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        private static Button Button(string name, Transform parent, string caption, Color background, Color foreground)
        {
            var rect = Rect(name, parent);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = Fill(rect, background);
            var label = Text("Caption", rect, 21f, foreground, TextAlignmentOptions.Center);
            Stretch(label.rectTransform, new Vector2(10f, 2f), new Vector2(-10f, -2f));
            label.text = caption;
            label.fontStyle = FontStyles.Bold;
            label.enableAutoSizing = true;
            label.fontSizeMin = 13f;
            label.fontSizeMax = 21f;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return button;
        }
    }
}
