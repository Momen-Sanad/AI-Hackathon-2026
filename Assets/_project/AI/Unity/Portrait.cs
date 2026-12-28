using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Thoth.AI.Game
{
    /// <summary>A phone held upright. When IsOn is false every value in the game is what it was before.</summary>
    internal static class Portrait
    {
        // Canvas units of a portrait canvas.
        public const float MinWidth = 640, MinHeight = 1040;
        public const float PageWidth = 624, PageHeight = 1040;   // a full page, in the middle of the screen
        public const float Edge = 8;
        public const float RowHeight = 84;                        // one row of the bottom bar
        public const float PadWidth = 624, PadHeight = 484;
        public const float PadTop = RowHeight + 4 + PadHeight;    // 572, from the bottom
        public const float TeamBand = 136;                        // from the top: day panel and book
        public const float GoalTop = 140, HintTop = 224, StripTop = 298, ListTop = 344;   // from the top
        public const float PadGoalTop = 88, PadGoalHeight = 80;   // the goal while the pad is open
        public const float LessonReserve = 176;                   // from the top, not free in a lesson

        /// <summary>For the checks: true or false overrides the screen. Null is the real rule.</summary>
        public static bool? Forced { get; set; }

        /// <summary>Forced, else Application.isMobilePlatform and Screen.height > 1.2 * Screen.width.</summary>
        public static bool IsOn => Forced ?? (Application.isMobilePlatform && Screen.height > 1.2f * Screen.width);

        /// <summary>min(Screen.width, Screen.height): what a finger's movement is measured in.</summary>
        public static float ShortSide => Mathf.Min(Screen.width, Screen.height);

        /// <summary>The portrait canvas in units: width = max(MinWidth, MinHeight * w / h), height = width * h / w.</summary>
        public static Vector2 Room
        {
            get
            {
                float w = Screen.width, h = Screen.height;
                float width = Mathf.Max(MinWidth, MinHeight * w / h);
                return new Vector2(width, width * h / w);
            }
        }

        /// <summary>IsOn or the screen's size changed. Raised one frame later, when the canvases have their new size.</summary>
        public static event Action Changed;

        // ---------------------------------------------------------------- Layouts

        private static readonly List<(Object Owner, Action Apply)> layouts = new();
        private static int pruneAt = 64;
        private static bool isAnnouncing;

        /// <summary>Runs apply now and after every Changed, until owner is destroyed. Works for inactive objects.</summary>
        public static void Layout(Object owner, Action apply)
        {
            if (!owner)
                return;
            // Pages that are built again leave many dead entries behind.
            if (!isAnnouncing && layouts.Count >= pruneAt)
                Prune();
            layouts.Add((owner, apply));
            apply();
        }

        private static void Prune()
        {
            layouts.RemoveAll(entry => !entry.Owner);
            pruneAt = Mathf.Max(64, layouts.Count * 2);
        }

        private static void Announce()
        {
            isAnnouncing = true;
            // What is registered meanwhile has run already.
            for (int i = 0, count = layouts.Count; i < count; i++)
            {
                if (!layouts[i].Owner)
                    continue;
                try
                {
                    layouts[i].Apply();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
            isAnnouncing = false;
            Prune();
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- Canvas scalers

        private sealed class Scaled
        {
            public CanvasScaler Scaler;
            public bool IsUpright;
            public CanvasScaler.ScaleMode Mode;
            public CanvasScaler.ScreenMatchMode Match;
            public Vector2 Reference;
            public float WidthOrHeight;

            public void Apply()
            {
                if (IsOn)
                {
                    if (!IsUpright)
                        (Mode, Match, Reference, WidthOrHeight, IsUpright) =
                            (Scaler.uiScaleMode, Scaler.screenMatchMode, Scaler.referenceResolution, Scaler.matchWidthOrHeight, true);
                    Scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    Scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    Scaler.referenceResolution = Room;
                    Scaler.matchWidthOrHeight = 0;
                }
                else if (IsUpright)
                {
                    (Scaler.uiScaleMode, Scaler.screenMatchMode, Scaler.referenceResolution, Scaler.matchWidthOrHeight) =
                        (Mode, Match, Reference, WidthOrHeight);
                    IsUpright = false;
                }
            }
        }

        private static readonly List<Scaled> scalers = new();

        /// <summary>
        /// Portrait: match width, reference Room.x. Otherwise the scaler's own values, which are remembered.
        /// Calling it twice for one scaler does nothing.
        /// </summary>
        public static void Watch(CanvasScaler scaler)
        {
            scalers.RemoveAll(entry => !entry.Scaler);
            if (!scaler || scalers.Any(entry => entry.Scaler == scaler))
                return;
            var scaled = new Scaled { Scaler = scaler };
            scalers.Add(scaled);
            scaled.Apply();
        }

        // ---------------------------------------------------------------- Boxes and pages

        /// <summary>A box as it was before portrait changed it. It is forgotten when it is put back.</summary>
        private sealed class Original
        {
            public Vector2 AnchorMin, AnchorMax, Pivot, Position, SizeDelta;
            public Vector3 Scale;
            public Vector2 Size, Parent;   // as measured, for the insets of a child
            public Vector2 Lines;          // of a text in two languages
            public bool IsPlaced, IsScaled;
        }

        private static readonly Dictionary<RectTransform, Original> originals = new();
        private static int forgetAt = 128;

        private static Vector2 SizeOf(RectTransform rect) =>
            !rect ? Vector2.zero : rect.anchorMin == rect.anchorMax ? rect.sizeDelta : rect.rect.size;

        private static Original Remember(RectTransform rect)
        {
            if (originals.TryGetValue(rect, out var was))
                return was;
            if (originals.Count >= forgetAt)
            {
                foreach (var gone in originals.Keys.Where(key => !key).ToList())
                    originals.Remove(gone);
                forgetAt = Mathf.Max(128, originals.Count * 2);
            }
            was = new Original
            {
                AnchorMin = rect.anchorMin, AnchorMax = rect.anchorMax, Pivot = rect.pivot, Position = rect.anchoredPosition,
                SizeDelta = rect.sizeDelta, Scale = rect.localScale, Size = SizeOf(rect), Parent = SizeOf(rect.parent as RectTransform)
            };
            if (rect.TryGetComponent<TwoLanguages>(out var text))
                was.Lines = text.Extent;
            originals.Add(rect, was);
            return was;
        }

        private static void Restore(RectTransform rect)
        {
            if (!originals.Remove(rect, out var was))
                return;
            if (rect.TryGetComponent<TwoLanguages>(out var text))
            {
                text.Widen(was.Lines.x);
                text.Raise(was.Lines.y);
            }
            (rect.anchorMin, rect.anchorMax, rect.pivot) = (was.AnchorMin, was.AnchorMax, was.Pivot);
            rect.sizeDelta = was.SizeDelta;
            rect.anchoredPosition = was.Position;
            if (was.IsScaled)
                rect.localScale = was.Scale;
        }

        /// <summary>A text in two languages has lines of its own, which follow neither anchors nor the box's size.</summary>
        private static void Resize(RectTransform rect, Vector2 size)
        {
            if (!rect.TryGetComponent<TwoLanguages>(out var text))
                return;
            // Widen first: Raise writes the width into the box.
            text.Widen(size.x);
            text.Raise(size.y);
            rect.sizeDelta = size;
        }

        private static IEnumerable<RectTransform> Texts(RectTransform box) =>
            box.Cast<Transform>().Where(child => child.TryGetComponent<TwoLanguages>(out _)).Cast<RectTransform>().ToList();

        /// <summary>
        /// Portrait: this box from its parent's bottom left corner. Otherwise as it was at the first call.
        /// Also widens and raises TwoLanguages on the box and on its direct children.
        /// </summary>
        public static void Place(RectTransform box, float x, float y, float width, float height)
        {
            if (!box)
                return;
            if (!IsOn)
            {
                foreach (var child in Texts(box))
                    Restore(child);
                Restore(box);
                return;
            }
            // Everything is remembered before anything changes.
            var was = Remember(box);
            was.IsPlaced = true;
            var children = Texts(box).Select(child => (child, was: Remember(child))).ToList();
            var size = new Vector2(width, height);
            box.anchorMin = box.anchorMax = box.pivot = Vector2.zero;
            box.anchoredPosition = new Vector2(x, y);
            box.sizeDelta = size;
            Resize(box, size);
            foreach (var (child, before) in children)
            {
                // One that has a place of its own keeps it. A stretched one follows by itself, but not its lines.
                if (before.IsPlaced)
                    continue;
                if (child.anchorMin != child.anchorMax)
                {
                    var stretched = Vector2.Scale(size, child.anchorMax - child.anchorMin) + child.sizeDelta;
                    var keep = child.sizeDelta;
                    Resize(child, stretched);
                    child.sizeDelta = keep;
                    continue;
                }
                // A text that fills most of the box keeps its distances to the edges. A small one only has to fit.
                // Never larger than the box: a stretched box is measured after its canvas already changed.
                float Fit(float own, float parent, float now) =>
                    Mathf.Clamp(own >= parent / 2 ? now - (parent - own) : own, 1, Mathf.Max(1, now));
                var fitted = new Vector2(Fit(before.Size.x, before.Parent.x, width), Fit(before.Size.y, before.Parent.y, height));
                Resize(child, fitted);
                if (child.anchorMin == Vector2.zero && child.pivot == Vector2.zero)
                    child.anchoredPosition = new Vector2(Mathf.Clamp(before.Position.x, 0, Mathf.Max(0, width - fitted.x)),
                        Mathf.Clamp(before.Position.y, 0, Mathf.Max(0, height - fitted.y)));
            }
        }

        /// <summary>A 1600 by 900 page becomes PageWidth by PageHeight, centred, at scale 1.</summary>
        public static void Page(RectTransform page)
        {
            if (!page)
                return;
            if (!IsOn)
            {
                Restore(page);
                return;
            }
            Remember(page).IsScaled = true;
            page.anchorMin = page.anchorMax = page.pivot = Vector2.one / 2;
            page.anchoredPosition = Vector2.zero;
            page.sizeDelta = new Vector2(PageWidth, PageHeight);
            page.localScale = Vector3.one;
        }

        /// <summary>For pages that are not rebuilt: portrait puts the page, at this scale, in a viewport that drags both ways.</summary>
        public static void Pannable(RectTransform page, float scale)
        {
            PanView view = null;
            Transform home = null;
            Layout(page, () =>
            {
                if (IsOn)
                {
                    if (!view)
                    {
                        home = page.parent;
                        view = PanView.Around(page);
                    }
                    Remember(page).IsScaled = true;
                    page.anchorMin = page.anchorMax = page.pivot = Vector2.one / 2;
                    page.localScale = Vector3.one * scale;
                    // It begins with the upper left corner of the page.
                    var over = page.sizeDelta * scale - Room;
                    page.anchoredPosition = new Vector2(Mathf.Max(0, over.x), -Mathf.Max(0, over.y)) / 2;
                }
                else if (view)
                {
                    int place = view.transform.GetSiblingIndex();
                    view.gameObject.SetActive(false);
                    page.SetParent(home, false);
                    page.SetSiblingIndex(place);
                    Object.Destroy(view.gameObject);
                    view = null;
                    Restore(page);
                }
            });
        }

        /// <summary>Upright: this button of a Pannable page stays in the upper right corner while the page is dragged.</summary>
        public static void KeepOnScreen(RectTransform button, RectTransform page)
        {
            var canvas = page.GetComponentInParent<Canvas>(true).transform;
            Layout(button, () =>
            {
                button.SetParent(IsOn ? canvas : page, false);
                Place(button, Room.x - Edge - 84, Room.y - Edge - 84, 84, 84);
            });
        }

        /// <summary>The window around a page that is larger than the screen. A click that is no drag goes on behind it.</summary>
        private sealed class PanView : MonoBehaviour, IPointerClickHandler
        {
            private RectTransform page;
            private Graphic catcher;

            public static PanView Around(RectTransform page)
            {
                var window = UIKit.Stretch(UIKit.Rect("Pan", page.parent));
                window.SetSiblingIndex(page.GetSiblingIndex());
                var view = window.gameObject.AddComponent<PanView>();
                view.page = page;
                view.catcher = UIKit.Fill(window, Color.clear, true);
                page.SetParent(window, false);
                var scroll = window.gameObject.AddComponent<ScrollRect>();
                scroll.viewport = window;
                scroll.content = page;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                return view;
            }

            private void Update()
            {
                if (!page)
                    Destroy(gameObject);
                else
                    catcher.raycastTarget = page.gameObject.activeSelf;
            }

            public void OnPointerClick(PointerEventData data)
            {
                if (data.dragging)
                    return;
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(data, hits);
                int own = hits.FindIndex(hit => hit.gameObject == gameObject);
                if (own >= 0 && own + 1 < hits.Count)
                    ExecuteEvents.ExecuteHierarchy(hits[own + 1].gameObject, data, ExecuteEvents.pointerClickHandler);
            }
        }

        /// <summary>Portrait: Mathf.Clamp(view.orthographicSize / 6.5f, 1, 2.2f) for world canvases. Otherwise 1.</summary>
        public static float WorldScale(Camera view) =>
            IsOn && view ? Mathf.Clamp(view.orthographicSize / 6.5f, 1, 2.2f) : 1;

        // ---------------------------------------------------------------- The screen

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Start()
        {
            var poll = new GameObject("Portrait") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(poll);
            poll.AddComponent<Poll>();
        }

        [DefaultExecutionOrder(-1000)]
        private sealed class Poll : MonoBehaviour
        {
            private (bool, int, int) seen;
            private bool isDue;

            private static (bool, int, int) Now => (IsOn, Screen.width, Screen.height);

            private void Awake() => seen = Now;

            private void Update()
            {
                // The canvases took their new scale at the end of the last frame.
                if (isDue)
                {
                    isDue = false;
                    Announce();
                }
                var now = Now;
                if (now == seen)
                    return;
                seen = now;
                scalers.RemoveAll(entry => !entry.Scaler);
                foreach (var scaled in scalers)
                    scaled.Apply();
                isDue = true;
            }
        }
    }
}
