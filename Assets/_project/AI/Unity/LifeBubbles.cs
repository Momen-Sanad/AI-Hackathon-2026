using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// What the people of the daily life say to each other, above their heads, one after the other. Only talks near the
    /// player can be read, and only a few at once. The words come from <see cref="LifeTalk"/>.
    /// </summary>
    internal sealed class LifeBubbles : MonoBehaviour
    {
        private const float MetresPerPixel = 0.0105f, Width = 270, Padding = 9, HeadHeight = 2.5f, LyingHeight = 1.3f;
        /// <summary>How far away the words can still be read, in metres.</summary>
        internal const float Near = 13;
        private const int MostTalks = 3;

        private sealed class Talk
        {
            public Person A, B;
            public Transform BodyA, BodyB;
            public List<TalkLine> Lines;
            public int Now;
            public float Until;
            public Bubble Bubble;
        }

        private sealed class Bubble
        {
            public Canvas Canvas;
            public TMP_Text Arabic, English;
            public TalkLine Shown;
        }

        private AIWorld world;
        private readonly List<Talk> talks = new();
        private readonly List<Bubble> bubbles = new();

        /// <summary>What can be read now, for the checks.</summary>
        internal IEnumerable<TalkLine> Visible => bubbles.Where(bubble => bubble.Canvas.gameObject.activeSelf).Select(bubble => bubble.Shown);

        public static LifeBubbles Create(AIWorld world, Transform parent)
        {
            var all = new GameObject("What people say").AddComponent<LifeBubbles>();
            all.transform.SetParent(parent, false);
            all.world = world;
            for (int i = 0; i < MostTalks; i++)
                all.bubbles.Add(all.Make());
            return all;
        }

        private Bubble Make()
        {
            var canvas = UIKit.WorldCanvas("Bubble", transform, new Vector2(Width, 80), MetresPerPixel);
            var tail = UIKit.Rect("Tail", canvas.transform);
            tail.anchorMin = tail.anchorMax = new Vector2(0.5f, 0);
            tail.sizeDelta = new Vector2(14, 14);
            tail.localRotation = Quaternion.Euler(0, 0, 45);
            UIKit.Fill(tail, UIKit.Paper);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Background", canvas.transform)), UIKit.Paper);
            var arabic = UIKit.Text(UIKit.Box("Arabic", canvas.transform, Padding, 0, Width - 2 * Padding, 0), 24, UIKit.Ink, TextAlignmentOptions.Center);
            arabic.lineSpacing = -30;
            arabic.richText = false;
            if (world.ArabicFont)
                arabic.font = world.ArabicFont;
            var english = UIKit.Text(UIKit.Box("English", canvas.transform, Padding, Padding, Width - 2 * Padding, 0), 15, UIKit.Ink, TextAlignmentOptions.Center);
            english.textWrappingMode = TextWrappingModes.Normal;
            english.richText = false;
            canvas.gameObject.SetActive(false);
            return new Bubble { Canvas = canvas, Arabic = arabic, English = english };
        }

        internal bool IsTalking(Person person) => talks.Any(talk => talk.A == person || talk.B == person);

        /// <summary>True when words stand above this person now, so that no other picture has to.</summary>
        internal bool HasWords(Person person) => bubbles.Any(bubble => bubble.Canvas.gameObject.activeSelf && bubble.Shown.Speaker == person);

        /// <summary>A new talk takes the place of whatever the two were saying.</summary>
        internal void Begin(List<TalkLine> lines, Person a, Transform bodyA, Person b, Transform bodyB)
        {
            if (lines == null || lines.Count == 0 || !bodyA)
                return;
            talks.RemoveAll(talk => talk.A == a || talk.B == a || b != null && (talk.A == b || talk.B == b));
            talks.Add(new Talk { A = a, B = b, BodyA = bodyA, BodyB = bodyB, Lines = lines, Until = Time.time + Seconds(lines[0]) });
        }

        /// <summary>Long lines stay a little longer.</summary>
        private static float Seconds(TalkLine line) => Mathf.Clamp(1.3f + 0.05f * line.Text.Arabic.Length, 2.1f, 3.6f);

        /// <param name="canShow">False while something else needs the screen. The talks go on all the same.</param>
        internal void Show(bool canShow)
        {
            for (int i = talks.Count - 1; i >= 0; i--)
            {
                var talk = talks[i];
                if (Time.time < talk.Until)
                    continue;
                talk.Now++;
                // Who has walked away is not answered any more.
                if (talk.Now >= talk.Lines.Count || talk.BodyB && Vector3.Distance(talk.BodyA.position, talk.BodyB.position) > 5)
                    talks.RemoveAt(i);
                else
                    talk.Until = Time.time + Seconds(talk.Lines[talk.Now]);
            }
            var player = world.Player.position;
            var shown = !canShow ? new List<Talk>() : talks.Where(talk => Vector3.Distance(BodyOf(talk).position, player) < Near)
                .OrderBy(talk => Vector3.Distance(BodyOf(talk).position, player)).Take(MostTalks).ToList();
            foreach (var talk in talks.Where(talk => talk.Bubble != null && !shown.Contains(talk)))
                talk.Bubble = null;
            foreach (var talk in shown)
            {
                talk.Bubble ??= bubbles.First(bubble => talks.All(other => other.Bubble != bubble));
                Write(talk.Bubble, talk.Lines[talk.Now]);
                talk.Bubble.Canvas.transform.localScale = Vector3.one * (MetresPerPixel * Portrait.WorldScale(world.View));
                UIKit.FaceCamera(talk.Bubble.Canvas, world.View, BodyOf(talk).position
                    + Vector3.up * (talk.Lines[talk.Now].Speaker.Doing == Doing.Down ? LyingHeight : HeadHeight));
                KeepBelowTheGoal((RectTransform)talk.Bubble.Canvas.transform, BodyOf(talk).position);
            }
            foreach (var bubble in bubbles)
            {
                bool on = talks.Any(talk => talk.Bubble == bubble);
                if (bubble.Canvas.gameObject.activeSelf != on)
                    bubble.Canvas.gameObject.SetActive(on);
            }
        }

        /// <summary>In the story the goal is at the top of the screen, and a line behind it could not be read.</summary>
        private void KeepBelowTheGoal(RectTransform box, Vector3 speaker)
        {
            if (!world.Story.IsRunning || !world.Story.Rising)
                return;
            float limit = world.Story.RoomBelowTheGoal, over = world.View.WorldToViewportPoint(box.TransformPoint(0, box.rect.yMax, 0)).y - limit;
            if (over > 0 && world.View.WorldToViewportPoint(speaker).y < limit)
                box.position -= world.View.transform.up * (over * 2 * world.View.orthographicSize);
        }

        private static Transform BodyOf(Talk talk) => talk.Lines[talk.Now].Speaker == talk.B && talk.BodyB ? talk.BodyB : talk.BodyA;

        private void Write(Bubble bubble, TalkLine line)
        {
            if (bubble.Shown == line)
                return;
            bubble.Shown = line;
            const float width = Width - 2 * Padding;
            bubble.Canvas.gameObject.SetActive(true);
            // Without the Arabic font every letter would be an empty box, so show the subtitle alone.
            bubble.Arabic.text = !world.ArabicFont ? "" : string.Join("\n",
                ArabicText.ToVisualLines(line.Text.Arabic, width, text => bubble.Arabic.GetPreferredValues(text).x));
            bubble.English.text = line.Text.English;
            float english = bubble.English.GetPreferredValues(line.Text.English, width, 0).y;
            float arabic = bubble.Arabic.text.Length == 0 ? 0 : bubble.Arabic.GetPreferredValues(bubble.Arabic.text).y;
            bubble.English.rectTransform.sizeDelta = new Vector2(width, english);
            bubble.Arabic.rectTransform.anchoredPosition = new Vector2(Padding, Padding + english);
            bubble.Arabic.rectTransform.sizeDelta = new Vector2(width, arabic);
            var box = (RectTransform)bubble.Canvas.transform;
            // It grows upwards, away from the head.
            box.pivot = new Vector2(0.5f, 0);
            box.sizeDelta = new Vector2(Width, english + arabic + 1.6f * Padding);
        }
    }
}
