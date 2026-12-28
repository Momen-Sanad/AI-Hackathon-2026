using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EgyptianVillage;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// An official has found the player's sign on the walls and wants to know who began. He offers grain for names. The player
    /// gives the names, tells the truth without them, lies or says nothing. Each answer gives something and costs something,
    /// and the villagers trust the player more or less for it. He is not one of the five villagers, so the simulation stays as it is.
    /// </summary>
    internal sealed class OfficialScreen : MonoBehaviour
    {
        /// <summary>Somebody from the village who has no part in the simulation lends the official his looks.</summary>
        private const string Looks = "Caravan Guide";
        private const float BarWidth = 200;

        private AIWorld world;
        private StoryScript script;
        private Canvas canvas;
        private Transform page;
        private Camera portrait;
        private RenderTexture picture;
        private readonly List<(string id, Image bar, TMP_Text percent)> bars = new();
        private readonly List<Button> choices = new();
        private bool next;
        // Upright, the question makes room for what comes of the answer.
        private readonly List<GameObject> asked = new();
        private bool isTold;

        /// <summary>Null until the player has chosen.</summary>
        public Answer? Chosen { get; private set; }
        /// <summary>True when the presenter's shortcut chose.</summary>
        public bool IsSkipped { get; private set; }
        public TrustModel Trust { get; private set; }
        public bool IsEnding { get; private set; }
        public IReadOnlyList<Button> Choices => choices;
        public Button NextButton { get; private set; }
        /// <summary>True when a choice goes elsewhere first, in a game of two. Then it does not count here yet.</summary>
        internal Func<Answer, bool> Chooser { get; set; }
        /// <summary>His picture, for the checks.</summary>
        internal RenderTexture Picture => picture;

        public static OfficialScreen Create(AIWorld world, Transform parent, StoryScript script)
        {
            var screen = new GameObject("Official").AddComponent<OfficialScreen>();
            screen.transform.SetParent(parent, false);
            screen.world = world;
            screen.script = script;
            screen.canvas = UIKit.Canvas("Official screen", screen.transform, 66, true);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Night", screen.canvas.transform)), new Color(0.07f, 0.045f, 0.03f), true);
            screen.canvas.gameObject.SetActive(false);
            return screen;
        }

        public IEnumerator Play(StoryLog log)
        {
            Trust = TrustModel.From(log, world.Village.Society.Agents.Select(agent => agent.Id));
            canvas.gameObject.SetActive(true);
            next = false;
            Question();
            // The friend answered before this page was reached. The question is read first, and their answer goes on.
            if (Chosen is { } given)
            {
                choices[(int)given].targetGraphic.color = UIKit.Gold;
                while (!next)
                    yield return null;
            }
            while (Chosen == null)
                yield return null;
            yield return Outcome(Chosen.Value);
            yield return Turned();
            Ending(Chosen.Value);
            yield return Turned();
            canvas.gameObject.SetActive(false);
            ClosePortrait();
        }

        /// <summary>The player gave this answer before the game was saved.</summary>
        public void Return(Answer answer, bool isSkipped, StoryLog log)
        {
            Trust = TrustModel.From(log, world.Village.Society.Agents.Select(agent => agent.Id));
            Trust.Hear(answer, world.Village.Society.Agents.Where(agent => agent.OnStrike).Select(agent => agent.Id));
            Chosen = answer;
            IsSkipped = isSkipped;
        }

        /// <summary>The first answer counts, also when the friend gave it.</summary>
        internal void Decide(Answer answer) => Chosen ??= answer;

        /// <summary>For the presenter: tells the truth, and then turns the pages.</summary>
        public void SkipOn()
        {
            if (Chosen == null)
            {
                IsSkipped = true;
                Chosen = Answer.Truth;
            }
            else
                next = true;
        }

        private IEnumerator Turned()
        {
            next = false;
            NextButton = StoryUI.Button("Continue", page, 1290, BottomBar.Height + 14, 220, 70, script.Text("next"), UIKit.Teal, () => next = true, 23)
                .At(392, 96, 224, 76).AboveBar(14);
            while (!next)
                yield return null;
            next = false;
        }

        private void NewPage()
        {
            if (page)
                Destroy(page.gameObject);
            page = StoryUI.Middle("Page", canvas.transform, 0, 0, 1600, 900);
            PortraitBoxes.Page(page);
            asked.Clear();
            isTold = false;
        }

        private void Question()
        {
            NewPage();
            TwoLanguages.Create(UIKit.Box("Title", page, 540, 786, 700, 90), 40, UIKit.Gold, TextAlignmentOptions.MidlineLeft).At(226, 894, 390, 64).Show(script.Text("officialTitle"));
            if (TruthTag.Create(page, 1310, 815, Truth.Imagined) is { } imagined)
                imagined.Move(226, 856);
            OpenPortrait();
            // The sign on the wall is the player's own. After a skipped lesson it is the one that the shortcut taught.
            var wall = UIKit.Box("Wall", page, 540, 652, 126, 126);
            UIKit.Fill(wall, UIKit.Paper);
            StoryUI.Sign(wall, 14, 14, 98, UIKit.Ink, world.OwnSignFor("hungry") is { } own ? GlyphTemplateFile.FitToBox(own)
                : GlyphTemplateFile.FitToBox(AIData.LoadTemplates().First(item => item.Id == SeedGlyphs.Figure).Drawings[0]), 6);
            wall.Move(8, 590, 104 / 126f);
            var question = TwoLanguages.Create(UIKit.Box("Question", page, 684, 690, 836, 96), 26, UIKit.Paper, TextAlignmentOptions.MidlineLeft).At(226, 730, 390, 122);
            question.Show(script.Text("officialAsks"));
            var how = TwoLanguages.Create(UIKit.Box("How", page, 684, 640, 836, 46), 17, UIKit.Amber, TextAlignmentOptions.MidlineLeft).At(226, 684, 390, 44);
            asked.Add(question.gameObject);
            asked.Add(how.gameObject);
            how.Show(Chosen != null && Coop.IsOn
                ? CoopHud.Line("This is {name}'s answer. Press it to go on.", "دي إجابة {name}. دوس عليها عشان تكمّل.", Coop.Instance.FriendName)
                : script.Text("officialHow"));
            foreach (Answer answer in Enum.GetValues(typeof(Answer)))
                choices.Add(StoryUI.Button(answer.ToString(), page, 90 + 715 * ((int)answer % 2), BottomBar.Height + 128 - 112 * ((int)answer / 2), 700, 100,
                    script.Text("official" + answer), UIKit.Teal, () =>
                    {
                        if (Chosen != null)
                            next = true;
                        else if (Chooser?.Invoke(answer) != true)
                            Decide(answer);
                    }, 24).At(8, 342 - 82 * (int)answer, 608, 78).AboveBar(128 - 112 * ((int)answer / 2)));

            TwoLanguages.Create(UIKit.Box("Trust", page, 540, 570, 560, 56), 22, UIKit.Gold, TextAlignmentOptions.MidlineLeft).At(124, 596, 492, 50).Show(script.Text("trustTitle"));
            for (int i = 0; i < Trust.Villagers.Count; i++)
            {
                string id = Trust.Villagers[i];
                float y = 526 - 40 * i;
                var name = UIKit.Text(UIKit.Box("Name", page, 540, y, 160, 36), 21, UIKit.Paper, TextAlignmentOptions.MidlineLeft);
                name.text = world.Village.Society.Find(id).Name;
                float row = 556 - 34 * i;
                name.rectTransform.At(8, row, 140, 34);
                var track = UIKit.Fill(UIKit.Box("Track", page, 706, y + 8, BarWidth, 20), new Color(1, 1, 1, 0.10f));
                var bar = UIKit.Fill(UIKit.Box("Bar", page, 706, y + 8, 10, 20), UIKit.Gold);
                // Moved and not placed: the width of the bar is the trust.
                track.rectTransform.Move(156, row + 7);
                bar.rectTransform.Move(156, row + 7);
                var percent = UIKit.Text(UIKit.Box("Percent", page, 920, y, 200, 36), 19, UIKit.Paper, TextAlignmentOptions.MidlineLeft);
                percent.rectTransform.At(366, row, 250, 34);
                bars.Add((id, bar, percent));
            }
            ShowTrust(Trust.Trust);

            var attested = TruthTag.Create(page, 1150, 606, Truth.Attested);
            var real = TwoLanguages.Create(UIKit.Box("Real", page, 1150, 382, 360, world.Tuning.Features.TruthLabels ? 216 : 262), 20, UIKit.Paper, TextAlignmentOptions.TopLeft);
            real.Show(script.Text("officialReal"));
            // Upright there is no room for it beside the question. It comes with the ending.
            Portrait.Layout(real, () =>
            {
                real.gameObject.SetActive(!Portrait.IsOn);
                if (attested)
                    attested.gameObject.SetActive(!Portrait.IsOn);
            });
        }

        private void ShowTrust(Func<string, double> share)
        {
            foreach (var (id, bar, percent) in bars)
            {
                bar.rectTransform.sizeDelta = new Vector2(BarWidth * (float)share(id), 20);
                percent.text = $"{100 * share(id):0}%";
            }
        }

        private IEnumerator Outcome(Answer answer)
        {
            var before = Trust.Villagers.ToDictionary(id => id, Trust.Trust);
            Trust.Hear(answer, world.Village.Society.Agents.Where(agent => agent.OnStrike).Select(agent => agent.Id));
            foreach (var button in choices)
                Destroy(button.gameObject);
            choices.Clear();
            isTold = true;
            Portrait.Layout(page, () => asked.ForEach(item => item.SetActive(!(Portrait.IsOn && isTold))));
            world.Sound.Cue(answer == Answer.Truth ? "truth_feather" : answer == Answer.Silence ? "not_understood" : "empty_bowl");
            TwoLanguages.Create(UIKit.Box("Outcome", page, 90, BottomBar.Height + 194, 1180, 96), 30, UIKit.Gold, TextAlignmentOptions.MidlineLeft)
                .At(226, 690, 390, 162).AboveBar(194).Show(script.Text("outcome" + answer));
            foreach (var (key, y, colour) in new[] { ("gain", 104, UIKit.Teal), ("cost", 14, UIKit.Red) })
            {
                var box = UIKit.Box(key, page, 90, BottomBar.Height + y, 1180, 82);
                UIKit.Fill(box, new Color(1, 1, 1, 0.05f));
                box.At(8, key == "gain" ? 300 : 184, 608, 108).AboveBar(y);
                var label = UIKit.Box("Label", box, 0, 0, 190, 82);
                UIKit.Fill(label, colour);
                label.At(0, 0, 136, 108);
                TwoLanguages.Create(UIKit.Box("Text", label, 6, 4, 178, 74), 21, UIKit.Paper).At(6, 4, 124, 100).Show(script.Text(key));
                TwoLanguages.Create(UIKit.Box("Text", box, 206, 4, 966, 74), 24, UIKit.Paper, TextAlignmentOptions.MidlineLeft).At(144, 4, 456, 100).Show(script.Text(key + answer));
            }
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / 1.2f)
            {
                ShowTrust(id => Mathf.Lerp((float)before[id], (float)Trust.Trust(id), t));
                yield return null;
            }
            ShowTrust(Trust.Trust);
            foreach (var (id, bar, percent) in bars)
            {
                double change = 100 * (Trust.Trust(id) - before[id]);
                percent.text = $"{100 * before[id]:0}%  >  <b>{100 * Trust.Trust(id):0}%</b>  ({(change < 0 ? "-" : "+")}{Math.Abs(change):0})";
                percent.color = bar.color = change < 0 ? UIKit.Red : UIKit.Gold;
            }
        }

        private void Ending(Answer answer)
        {
            NewPage();
            bars.Clear();
            IsEnding = true;
            world.Sound.Cue("chapter");
            StoryUI.Sign(page, 740, 730, 120, UIKit.Gold, StoryUI.Feather, 5).Move(252, 836);
            TwoLanguages.Create(UIKit.Box("Ending", page, 200, 520, 1200, 180), 62, UIKit.Gold).At(8, 628, 608, 190).Show(script.Text("ending" + answer));
            TwoLanguages.Create(UIKit.Box("Text", page, 200, 250, 1200, 230), 34, UIKit.Paper).At(8, 400, 608, 210).Show(script.Text("endingText" + answer));
            if (TruthTag.Create(page, 700, 180, Truth.Imagined) is { } imagined)
                imagined.Move(212, 352);
            // What really happened, which upright had no room on the question.
            GameObject real = null;
            Portrait.Layout(page, () =>
            {
                if (Portrait.IsOn && !real)
                {
                    real = UIKit.Box("Real", page, 0, 0, 624, 340).gameObject;
                    TruthTag.Create(real.transform, 212, 300, Truth.Attested);
                    TwoLanguages.Create(UIKit.Box("Text", real.transform, 8, 180, 608, 114), 20, UIKit.Paper).Show(script.Text("officialReal"));
                }
                if (real)
                    real.SetActive(Portrait.IsOn);
            });
        }

        // His face, seen by a camera of its own.
        private void OpenPortrait()
        {
            var frame = UIKit.Box("Portrait", page, 90, 380, 420, 500);
            UIKit.Fill(frame, UIKit.Gold);
            frame.At(8, 706, 210, 250);
            var person = FindObjectsByType<GlyphSpeechVillager>(FindObjectsSortMode.None).FirstOrDefault(item => item.DisplayName == Looks);
            if (!person)
                return;
            picture = new RenderTexture(820, 980, 24) { antiAliasing = 4 };
            portrait = new GameObject("Portrait camera").AddComponent<Camera>();
            portrait.transform.SetParent(transform, false);
            // The marker for talking to him is a child of the figure.
            var figure = person.transform.parent ? person.transform.parent : person.transform;
            var body = figure.GetComponentInChildren<SkinnedMeshRenderer>();
            var bounds = body ? body.bounds : new Bounds(figure.position + Vector3.up * 0.9f, Vector3.up * 1.8f);
            var looks = body && body.GetComponentInParent<Animator>() ? body.GetComponentInParent<Animator>().transform : figure;
            var face = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.74f, bounds.center.z);
            portrait.transform.position = face + looks.forward * 2.6f + looks.right * 0.5f;
            portrait.transform.LookAt(face);
            portrait.fieldOfView = 24;
            portrait.nearClipPlane = 0.3f;
            portrait.farClipPlane = 4.2f;
            portrait.clearFlags = CameraClearFlags.SolidColor;
            portrait.backgroundColor = new Color(0.36f, 0.25f, 0.16f);
            portrait.targetTexture = picture;
            var image = UIKit.Box("Picture", frame, 5, 5, 410, 490).gameObject.AddComponent<RawImage>();
            image.texture = picture;
            image.raycastTarget = false;
            image.rectTransform.At(5, 5, 200, 240);
        }

        private void ClosePortrait()
        {
            if (portrait)
                Destroy(portrait.gameObject);
            if (!picture)
                return;
            picture.Release();
            Destroy(picture);
        }

        private void OnDestroy() => ClosePortrait();
    }
}
