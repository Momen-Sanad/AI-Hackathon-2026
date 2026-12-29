using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The end of a chapter: the picture goes dark, a page says what really happened, and a few shots of the village look
    /// ahead. The player, the clock and the people rest meanwhile, and everything is put back before the next card. A
    /// trailer that cannot be shown is left out, so the story always goes on.
    /// </summary>
    internal sealed class ChapterEndScreen : MonoBehaviour
    {
        internal enum Phase { None, Dark, Summary, Trailer }

        private const float FadeSeconds = 0.6f, DipSeconds = 0.35f, Distance = 32;
        private const int TopOfAll = 95;

        private AIWorld world;
        private StoryScript script;
        private Canvas canvas;
        private Image sheet;
        private Transform page;
        private TwoLanguages caption;
        private bool isContinued, isSkipped;
        private CinemachineCamera shot;
        private CinemachineBrain brain;
        private CinemachineBlendDefinition blend;
        private readonly List<Canvas> hushed = new();
        private Action wake;

        /// <summary>For the check: the trailers cannot be shown.</summary>
        internal static bool FailsOnPurpose { get; set; }

        internal Phase Now { get; private set; }
        internal ChapterSummary Shown { get; private set; }
        internal Button ContinueButton { get; private set; }
        internal Button SkipButton { get; private set; }
        /// <summary>The line of the trailer that is on the screen.</summary>
        internal string Caption => Now == Phase.Trailer && caption ? caption.English : "";
        internal int ShotsShown { get; private set; }
        /// <summary>Why the last trailer was left out, or null.</summary>
        internal string Problem { get; private set; }
        internal float TrailerSeconds { get; private set; }

        public static ChapterEndScreen Create(AIWorld world, Transform parent, StoryScript script)
        {
            var screen = new GameObject("Chapter end").AddComponent<ChapterEndScreen>();
            screen.transform.SetParent(parent, false);
            screen.world = world;
            screen.script = script;
            screen.canvas = UIKit.Canvas("Chapter end", screen.transform, TopOfAll, true);
            screen.sheet = UIKit.Fill(UIKit.Stretch(UIKit.Rect("Sheet", screen.canvas.transform)), Color.clear, true);
            screen.canvas.gameObject.SetActive(false);
            return screen;
        }

        /// <param name="skip">The presenter's shortcut. It goes past all of it.</param>
        /// <param name="ahead">Called when the trailer begins, for the music.</param>
        public IEnumerator Play(ChapterSummary summary, Trailer trailer, Func<bool> skip, Action ahead)
        {
            StopAllCoroutines();
            isSkipped = false;
            ShotsShown = 0;
            TrailerSeconds = 0;
            Problem = null;
            Now = Phase.Dark;
            Rest();
            canvas.gameObject.SetActive(true);
            sheet.raycastTarget = true;
            yield return Fade(0, 1, FadeSeconds, skip);
            Hush();
            Shown = summary;
            ShowSummary();
            Now = Phase.Summary;
            while (!isContinued && !isSkipped && !skip())
                yield return null;
            ClearPage();
            if (!isSkipped && !skip() && trailer != null && Prepare(trailer.Shots, trailer.Chapter))
            {
                Now = Phase.Trailer;
                ahead();
                yield return ShowTrailer(trailer.Shots, skip);
            }
            yield return PutBack();
        }

        /// <summary>Behind the dark sheet everything goes back to its place.</summary>
        private IEnumerator PutBack()
        {
            Now = Phase.Dark;
            ClearPage();
            sheet.color = Color.black;
            if (shot)
            {
                Destroy(shot.gameObject);
                shot = null;
                yield return null;
                yield return null;
                brain.DefaultBlend = blend;
            }
            WakeUp();
            Now = Phase.None;
            // The next card comes up under the sheet.
            StartCoroutine(Open());
        }

        /// <summary>Only a look at the village, without a page before it. It ends in the dark, and the next picture comes up under it.</summary>
        public IEnumerator Look(IReadOnlyList<TrailerShot> shots, Func<bool> skip)
        {
            StopAllCoroutines();
            isSkipped = false;
            ShotsShown = 0;
            TrailerSeconds = 0;
            Problem = null;
            Now = Phase.Dark;
            Rest();
            canvas.gameObject.SetActive(true);
            sheet.raycastTarget = true;
            yield return Fade(0, 1, FadeSeconds, skip);
            Hush();
            if (!skip() && Prepare(shots, null))
            {
                Now = Phase.Trailer;
                yield return ShowTrailer(shots, skip);
            }
            yield return PutBack();
        }

        private IEnumerator Open()
        {
            sheet.raycastTarget = false;
            yield return Fade(1, 0, FadeSeconds, () => false);
            canvas.gameObject.SetActive(false);
        }

        private IEnumerator Fade(float from, float to, float seconds, Func<bool> skip)
        {
            for (float t = 0; t < 1 && !isSkipped && !skip(); t += Time.unscaledDeltaTime / seconds)
            {
                sheet.color = new Color(0, 0, 0, Mathf.Lerp(from, to, t));
                yield return null;
            }
            sheet.color = new Color(0, 0, 0, to);
        }

        // ---------------------------------------------------------------- The village rests

        private void Rest()
        {
            var agent = world.Player.GetComponent<NavMeshAgent>();
            bool stood = !agent || agent.isStopped;
            if (agent)
                agent.isStopped = true;
            var clock = FindFirstObjectByType<DayTimeHudController>();
            bool ran = clock && clock.enabled;
            if (clock)
                clock.enabled = false;
            wake = () =>
            {
                if (agent && agent.isOnNavMesh)
                    agent.isStopped = stood;
                if (clock)
                    clock.enabled = ran;
            };
        }

        /// <summary>Names, bubbles and panels are not part of the picture.</summary>
        private void Hush()
        {
            hushed.Clear();
            // What the presenter has hidden has to come back afterwards, too.
            if (world.Presenter)
                world.Presenter.ShowAgain();
            hushed.AddRange(FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(item => item.isRootCanvas && item.enabled && item != canvas));
            foreach (var item in hushed)
                item.enabled = false;
        }

        private void WakeUp()
        {
            foreach (var item in hushed.Where(item => item))
                item.enabled = true;
            hushed.Clear();
            wake?.Invoke();
            wake = null;
        }

        // ---------------------------------------------------------------- What happened

        private void ClearPage()
        {
            if (page)
                Destroy(page.gameObject);
            page = null;
            caption = null;
            isContinued = false;
        }

        private void ShowSummary()
        {
            ClearPage();
            var box = StoryUI.Middle("Page", canvas.transform, 0, 0, 1600, 900);
            page = box;
            PortraitBoxes.Page(box);
            string number = ((int)Shown.Chapter).ToString();
            TwoLanguages.Create(UIKit.Box("Finished", box, 400, 800, 800, 64), 26, UIKit.Gold).At(8, 896, 608, 60).Show(script.Text("endFinished").With(("n", new StoryText(number, number))));
            TwoLanguages.Create(UIKit.Box("Title", box, 300, 700, 1000, 100), 48, UIKit.Paper).At(8, 800, 608, 92).Show(script[Shown.Chapter].Title);
            var rule = UIKit.Box("Line", box, 500, 688, 600, 3);
            UIKit.Fill(rule, UIKit.Gold);
            rule.At(112, 792, 400, 3);
            bool hasSide = Shown.Signs.Count > 0 || Shown.Trust.Count > 0;
            float left = hasSide ? 90 : 300, wide = hasSide ? 860 : 1000;
            for (int i = 0; i < Shown.Lines.Count; i++)
                TwoLanguages.Create(UIKit.Box("Happened", box, left, 562 - 116 * i, wide, 104), 27, UIKit.Paper, hasSide ? TMPro.TextAlignmentOptions.MidlineLeft : TMPro.TextAlignmentOptions.Center)
                    .At(8, 694 - 94 * i, 608, 90).Show(Shown.Lines[i]);
            if (Shown.Choice != null)
                TwoLanguages.Create(UIKit.Box("Choice", box, left, 562 - 116 * Shown.Lines.Count, wide, 104), 24, UIKit.Amber, hasSide ? TMPro.TextAlignmentOptions.MidlineLeft : TMPro.TextAlignmentOptions.Center)
                    .At(8, 694 - 94 * Shown.Lines.Count, 608, 90).Show(Shown.Choice);
            float y = 640;
            if (Shown.Signs.Count > 0)
            {
                TwoLanguages.Create(UIKit.Box("Signs", box, 1010, y - 54, 500, 54), 20, UIKit.Gold, TMPro.TextAlignmentOptions.MidlineLeft).At(8, 352, 296, 48).Show(script.Text("endSigns"));
                for (int i = 0; i < Shown.Signs.Count && i < 3; i++)
                    if (world.OwnSignFor(Shown.Signs[i]) is { } own)
                    {
                        var card = UIKit.Box("Card", box, 1010 + 166 * i, y - 216, 150, 150);
                        UIKit.Fill(card, UIKit.Paper);
                        StoryUI.Sign(card, 20, 20, 110, UIKit.Ink, GlyphTemplateFile.FitToBox(own), 5);
                        card.Move(8 + 100 * i, 248, 0.64f);
                    }
                y -= 236;
            }
            if (Shown.Trust.Count > 0)
            {
                TwoLanguages.Create(UIKit.Box("Trust", box, 1010, y - 54, 500, 54), 20, UIKit.Gold, TMPro.TextAlignmentOptions.MidlineLeft).At(320, 352, 296, 48).Show(script.Text("endTrust"));
                y -= 62;
                int place = 0;
                foreach (var change in Shown.Trust)
                {
                    y -= 40;
                    var row = UIKit.Box("Row", box, 1010, y, 500, 36);
                    ShowTrust(row, change);
                    row.At(320, 318 - 34 * place++, 296, 34);
                }
            }
            if (world.Story.Quests)
                ShowPieces(box, world.Story.Quests.Book);
            ContinueButton = StoryUI.Button("Continue", box, 1290, 40, 220, 70, script.Text("next"), UIKit.Teal, () => isContinued = true, 23).At(320, 8, 296, 76);
            SkipButton = StoryUI.Button("Skip", box, 1080, 40, 190, 70, script.Text("endSkip"), UIKit.Ink, () => isSkipped = true, 20).At(8, 8, 296, 76);
            world.Sound.Cue("truth_feather");
        }

        private void ShowTrust(RectTransform row, TrustChange change)
        {
            var agent = world.Village.Society.Find(change.Villager);
            Label(row, 0, 150, agent.Name, UIKit.Paper, TMPro.TextAlignmentOptions.MidlineLeft).rectTransform.At(0, 0, 116, 34);
            var field = UIKit.Box("Field", row, 156, 10, 170, 16);
            UIKit.Fill(field, new Color(1, 1, 1, 0.14f));
            field.At(120, 9, 70, 16);
            bool isMore = change.After > change.Before;
            float low = (float)Math.Min(change.Before, change.After), high = (float)Math.Max(change.Before, change.After);
            var same = UIKit.Box("Same", row, 156, 10, 170 * low, 16);
            UIKit.Fill(same, UIKit.Gold);
            same.At(120, 9, 70 * low, 16);
            var moved = UIKit.Box("Change", row, 156 + 170 * low, 10, 170 * (high - low), 16);
            UIKit.Fill(moved, isMore ? UIKit.Teal : UIKit.Red);
            moved.At(120 + 70 * low, 9, 70 * (high - low), 16);
            Label(row, 338, 162, $"{100 * change.Before:0}% > <b>{100 * change.After:0}%</b>", UIKit.Paper, TMPro.TextAlignmentOptions.MidlineLeft).rectTransform.At(192, 0, 104, 34);
        }

        private static TMPro.TMP_Text Label(RectTransform row, float x, float width, string text, Color color, TMPro.TextAlignmentOptions align)
        {
            var label = UIKit.Text(UIKit.Box("Label", row, x, 0, width, 36), 19, color, align);
            label.text = text;
            return label;
        }

        private void ShowPieces(RectTransform box, QuestBook book)
        {
            for (int i = 0; i < QuestBook.AllPieces; i++)
            {
                var chapter = (Chapter)(i + 1);
                bool isNew = Shown.HasPiece && chapter == Shown.Chapter;
                float size = isNew ? 44 : 32;
                var piece = UIKit.Box("Piece", box, 112 + 54 * i, 78, size, size);
                piece.pivot = Vector2.one / 2;
                piece.localRotation = Quaternion.Euler(0, 0, 9 * (i % 3) - 9);
                UIKit.Fill(piece, book.HasPiece(chapter) ? isNew ? UIKit.Amber : UIKit.Gold : new Color(1, 1, 1, 0.16f));
                piece.Move(150 + 54 * i, 156);
            }
            string number = book.Pieces.ToString();
            var text = script.Text("questPieces").With(("n", new StoryText(number, number)));
            if (Shown.HasPiece)
                text = new StoryText($"{script.Text("endPiece").English}  {text.English}", $"{script.Text("endPiece").Arabic}  {text.Arabic}");
            TwoLanguages.Create(UIKit.Box("Pieces", box, 490, 46, 560, 62), 20, UIKit.Gold, TMPro.TextAlignmentOptions.MidlineLeft).At(8, 86, 608, 46).Show(text);
        }

        // ---------------------------------------------------------------- What comes next

        /// <summary>False when the trailer cannot be shown. Then the story goes on without it.</summary>
        private bool Prepare(IReadOnlyList<TrailerShot> shots, Chapter? next)
        {
            try
            {
                if (FailsOnPurpose)
                    throw new InvalidOperationException("on purpose");
                if (!world.View.orthographic || !world.View.TryGetComponent(out brain))
                    throw new InvalidOperationException("the camera of the village is not the usual one");
                var holder = new GameObject("Trailer camera");
                holder.SetActive(false);
                holder.transform.SetParent(transform, false);
                holder.transform.rotation = Quaternion.Euler(38, 32, 0);
                shot = holder.AddComponent<CinemachineCamera>();
                shot.Priority = 210;
                blend = brain.DefaultBlend;
                brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0);
                Frame(shots[0], 0);
                holder.SetActive(true);
                BuildTrailer(next);
                return true;
            }
            catch (Exception problem)
            {
                Problem = problem.Message;
                Debug.Log($"[Thoth AI] The look at {next?.ToString() ?? "the official"} is left out: {problem.Message}");
                return false;
            }
        }

        private void BuildTrailer(Chapter? chapter)
        {
            var whole = UIKit.Stretch(UIKit.Rect("Trailer", canvas.transform));
            page = whole;
            RectTransform upper = null, ahead = null;
            foreach (bool top in new[] { true, false })
            {
                var bar = UIKit.Fill(UIKit.Rect("Bar", whole), Color.black).rectTransform;
                if (top)
                    upper = bar;
                bar.anchorMin = new Vector2(0, top ? 1 : 0);
                bar.anchorMax = new Vector2(1, top ? 1 : 0);
                bar.pivot = new Vector2(0.5f, top ? 1 : 0);
                bar.sizeDelta = new Vector2(0, top ? 86 : 150);
                bar.anchoredPosition = Vector2.zero;
            }
            var line = UIKit.Box("Caption", whole, 0, 20, 1000, 110);
            line.anchorMin = line.anchorMax = line.pivot = new Vector2(0.5f, 0);
            caption = TwoLanguages.Create(line, 34, UIKit.Paper);
            if (chapter is { } next)
            {
                string number = ((int)next).ToString();
                ahead = StoryUI.FromTop("Next", whole, 12, 700, 62);
                TwoLanguages.Create(ahead, 22, UIKit.Gold).Show(script.Text("endNext").With(("n", new StoryText(number, number))));
            }
            SkipButton = StoryUI.Button("Skip", whole, 0, 0, 170, 62, script.Text("endSkip"), UIKit.Ink, () => isSkipped = true, 19);
            var corner = (RectTransform)SkipButton.transform;
            corner.anchorMin = corner.anchorMax = corner.pivot = new Vector2(1, 0);
            corner.anchoredPosition = new Vector2(-24, 44);
            // Upright, the line about the next chapter stands below the website's button, and Skip above the caption.
            Portrait.Layout(whole, () =>
            {
                var room = Portrait.Room;
                upper.sizeDelta = new Vector2(0, Portrait.IsOn ? 150 : 86);
                Portrait.Place(line, (room.x - 608) / 2, 10, 608, 134);
                Portrait.Place(ahead, (room.x - 608) / 2, room.y - 148, 608, 62);
                Portrait.Place(corner, room.x - 208, 158, 200, 76);
            });
        }

        private void Frame(TrailerShot moment, float part)
        {
            float t = Mathf.SmoothStep(0, 1, part);
            var place = new Vector3(Mathf.Lerp((float)moment.From.x, (float)moment.To.x, t), 0, Mathf.Lerp((float)moment.From.z, (float)moment.To.z, t));
            shot.transform.position = place + Vector3.up * 0.8f - shot.transform.forward * Distance;
            var lens = LensSettings.FromCamera(world.View);
            // The shots are framed for a wide screen. Upright they are seen from farther away, or the sides would be lost.
            lens.OrthographicSize = (float)moment.Size * Mathf.Lerp(1.06f, 1, t) * (Portrait.IsOn ? 1.6f : 1);
            shot.Lens = lens;
        }

        private IEnumerator ShowTrailer(IReadOnlyList<TrailerShot> shots, Func<bool> skip)
        {
            float begun = Time.unscaledTime;
            foreach (var moment in shots)
            {
                caption.Show(moment.Line);
                ShotsShown++;
                float seconds = (float)moment.Seconds;
                for (float t = 0; t < seconds && !isSkipped && !skip(); t += Time.unscaledDeltaTime)
                {
                    Frame(moment, t / seconds);
                    // A short dip into the dark between two places.
                    sheet.color = new Color(0, 0, 0, 1 - Mathf.Clamp01(Mathf.Min(t, seconds - t) / DipSeconds));
                    yield return null;
                }
            }
            TrailerSeconds = Time.unscaledTime - begun;
        }

        private void OnDestroy()
        {
            // The scene may be left in the middle of it.
            wake = null;
        }
    }
}
