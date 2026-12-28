using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The House of Life: a damaged papyrus with real signs. The network reads each one while the player watches, and what
    /// it is not sure of, the player reads. Every number on this screen comes from the network at that moment.
    /// </summary>
    internal sealed class PapyrusScreen : MonoBehaviour
    {
        private const float SheetWidth = 1340, SheetHeight = 330, SignSize = 170;
        private static readonly Color Ink = new(0.13f, 0.09f, 0.06f);

        private AIWorld world;
        private StoryScript script;
        private Func<string, StoryText> nameOf;
        private Canvas canvas;
        private Texture2D sheet;
        private readonly List<(RawImage picture, TMP_Text word, Image mark)> slots = new();
        private readonly List<(TMP_Text name, TMP_Text percent, Image bar)> bars = new();
        private TwoLanguages message;
        private TMP_Text manuscript;
        private RectTransform choices;
        private bool next, lastWasRight;

        public PapyrusSession Session { get; private set; }
        public Button NextButton { get; private set; }
        /// <summary>The buttons for a sign that the network is not sure of, with the word of each.</summary>
        public IReadOnlyList<(string word, Button button)> Choices { get; private set; } = Array.Empty<(string, Button)>();
        public string Message => message.English;
        public string Bars => string.Join(", ", bars.Select(bar => $"{bar.name.text} {bar.percent.text}"));

        public static PapyrusScreen Create(AIWorld world, Transform parent, StoryScript script)
        {
            var screen = new GameObject("Papyrus screen").AddComponent<PapyrusScreen>();
            screen.transform.SetParent(parent, false);
            screen.world = world;
            screen.script = script;
            screen.Build();
            return screen;
        }

        private void Build()
        {
            canvas = UIKit.Canvas("Papyrus", transform, 66, true);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Night", canvas.transform)), new Color(0.07f, 0.045f, 0.03f), true);
            var page = StoryUI.Middle("Page", canvas.transform, 0, 0, 1600, 900);
            PortraitBoxes.Page(page);
            TwoLanguages.Create(UIKit.Box("Title", page, 400, 795, 800, 92), 38, UIKit.Gold).At(8, 872, 608, 84).Show(script.Text("papyrusTitle"));
            sheet = Sheet((int)SheetWidth, (int)SheetHeight);
            var paper = UIKit.Box("Sheet", page, (1600 - SheetWidth) / 2, 450, SheetWidth, SheetHeight).gameObject.AddComponent<RawImage>();
            paper.texture = sheet;
            // Upright the whole sheet is as wide as the page.
            paper.Move(0, 700, 624 / SheetWidth);
            int count = world.Tuning.Papyrus.Signs.Count;
            float step = (SheetWidth - 100) / count;
            for (int i = 0; i < count; i++)
            {
                float x = 50 + step * i;
                var mark = UIKit.Fill(UIKit.Box("Mark", paper.transform, x + step / 2 - 60, 24, 120, 5), UIKit.Amber);
                var picture = UIKit.Box("Sign", paper.transform, x + (step - SignSize) / 2, 90, SignSize, SignSize).gameObject.AddComponent<RawImage>();
                picture.raycastTarget = false;
                var word = UIKit.Text(UIKit.Box("Word", paper.transform, x, 34, step, 44), 28, Ink, TextAlignmentOptions.Center);
                // Upright the sheet is less than half as large, and the words on it must still be read.
                Portrait.Layout(word, () => word.fontSize = Portrait.IsOn ? 44 : 28);
                slots.Add((picture, word, mark));
            }

            TwoLanguages.Create(UIKit.Box("Network", page, 130, 372, 560, 60), 24, UIKit.Gold).At(8, 628, 608, 62).Show(script.Text("papyrusNetwork"));
            for (int i = 0; i < 3; i++)
            {
                float y = 322 - 50 * i;
                var name = UIKit.Text(UIKit.Box("Meaning", page, 130, y, 200, 42), 26, UIKit.Paper, TextAlignmentOptions.MidlineRight);
                var empty = UIKit.Box("Empty", page, 346, y + 9, 250, 24);
                UIKit.Fill(empty, new Color(1, 1, 1, 0.10f));
                var bar = UIKit.Fill(UIKit.Box("Bar", page, 346, y + 9, 250, 24), UIKit.Gold);
                var percent = UIKit.Text(UIKit.Box("Percent", page, 608, y, 100, 42), 26, UIKit.Paper, TextAlignmentOptions.MidlineLeft);
                // Moved and not placed: the width of the bar is the probability.
                float row = 572 - 50 * i;
                name.rectTransform.Move(30, row);
                empty.Move(246, row + 9);
                bar.rectTransform.Move(246, row + 9);
                percent.rectTransform.Move(508, row);
                bars.Add((name, percent, bar));
            }
            message = TwoLanguages.Create(UIKit.Box("Message", page, 760, 330, 720, 104), 30, UIKit.Paper).At(8, 302, 608, 110);
            choices = UIKit.Box("Choices", page, 760, 200, 720, 120).At(8, 96, 608, 200);
            manuscript = UIKit.Text(UIKit.Box("Manuscript", page, 130, 140, 1100, 44), 20, UIKit.Paper, TextAlignmentOptions.MidlineLeft);
            manuscript.rectTransform.At(8, 422, 608, 40);
            manuscript.Letters(20, 16);
            TwoLanguages.Create(UIKit.Box("Credit", page, 130, 44, 1100, 80), 19, UIKit.Amber, TextAlignmentOptions.Left).At(8, 4, 376, 86).Show(script.Text("papyrusCredit"));
            NextButton = StoryUI.Button("Continue", page, 1260, 60, 220, 74, script.Text("next"), UIKit.Teal, () => next = true, 24).At(392, 8, 224, 76);
            canvas.gameObject.SetActive(false);
        }

        public IEnumerator Play(PapyrusReader reader, StoryLog log, Func<bool> skip)
        {
            nameOf = id => world.Concepts.FirstOrDefault(concept => concept.Id == id) is { } known
                ? new StoryText(known.English, known.Arabic) : new StoryText(id, id);
            var signs = world.Tuning.Papyrus.Signs.Select(id => reader.Signs.FirstOrDefault(sign => sign.Id == id)).ToList();
            if (signs.Contains(null))
            {
                Debug.LogWarning("[Papyrus] The scene is left out: a sign in tuning.json is not in signs.json.");
                yield break;
            }
            Session = new PapyrusSession(StoryWriter.Words(log));
            for (int i = 0; i < signs.Count; i++)
            {
                var texture = reader.PictureOf(signs[i]);
                float shrink = SignSize / Mathf.Max(texture.width, texture.height);
                slots[i].picture.texture = texture;
                slots[i].picture.rectTransform.sizeDelta = new Vector2(texture.width, texture.height) * shrink;
                slots[i].picture.rectTransform.anchoredPosition += (Vector2.one * SignSize - slots[i].picture.rectTransform.sizeDelta) / 2;
                slots[i].word.text = "";
            }
            canvas.gameObject.SetActive(true);
            for (int i = 0; i < signs.Count && !skip(); i++)
                yield return ReadSign(reader, signs[i], i, skip);
            if (!skip())
            {
                Mark(-1);
                message.Show(script.Text("papyrusEnd")
                    .With(("machine", Number(Session.ByMachine)), ("player", Number(Session.ByPlayer))), UIKit.Gold);
                yield return Turn(skip);
            }
            canvas.gameObject.SetActive(false);
        }

        private IEnumerator ReadSign(PapyrusReader reader, PapyrusSign sign, int at, Func<bool> skip)
        {
            Mark(at);
            message.Show(null);
            NextButton.gameObject.SetActive(false);
            manuscript.text = $"{sign.Manuscript}   |   {sign.Date}";
            var reading = reader.Read(sign);
            for (int i = 0; i < 3; i++)
                bars[i].name.text = nameOf(reading.Top[i].concept).English;
            for (float t = 0; t < 1 && !skip(); t += Time.unscaledDeltaTime / 0.9f)
            {
                Fill(reading, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            Fill(reading, 1);
            Session.Show(sign, reading);
            var word = nameOf(sign.Concept);
            var guess = nameOf(reading.Top[0].concept);
            if (reading.IsSure && Session.IsMachineRight)
                message.Show(With("papyrusSays", guess), UIKit.Gold);
            else if (Session.IsRead)
                message.Show(With("papyrusTold", word), UIKit.Paper);
            else
            {
                message.Show(script.Text("papyrusUnsure"), UIKit.Amber);
                Offer();
                while (!Session.IsRead && !skip())
                    yield return null;
                if (skip())
                    yield break;
                ClearChoices();
                message.Show(!lastWasRight ? With("papyrusTold", word) : Session.IsMachineRight ? With("papyrusRight", word)
                    : script.Text("papyrusBetter").With(("word", word), ("guess", guess)), UIKit.Gold);
            }
            world.PlayInscriptionSound();
            slots[at].word.text = word.English;
            yield return Turn(skip);
        }

        private void Offer()
        {
            ClearChoices();
            var made = new List<(string, Button)>();
            float step = 720f / Session.Choices.Count, width = Mathf.Min(220, step - 12);
            // Upright, the choices stand in two rows.
            int half = (Session.Choices.Count + 1) / 2;
            float cell = 608f / Mathf.Max(1, half), narrow = cell - 8;
            foreach (string word in Session.Choices)
            {
                var button = UIKit.Button(UIKit.Box("Choice " + word, choices, made.Count * step, 0, width, 116), "", UIKit.Teal);
                button.At(made.Count % half * cell + 4, made.Count < half ? 102 : 2, narrow, 96);
                if (world.Concepts.FirstOrDefault(item => item.Id == word) is { Hieroglyph: { } strokes })
                    StoryUI.Sign(button.transform, width / 2 - 30, 50, 60, UIKit.Paper, strokes, 5).Move(narrow / 2 - 24, 44, 0.8f);
                TwoLanguages.Create(UIKit.Box("Caption", button.transform, 4, 2, width - 8, 50), 21, UIKit.Paper).At(4, 2, narrow - 8, 42).Show(nameOf(word));
                button.onClick.AddListener(() => Choose(word, button));
                made.Add((word, button));
            }
            Choices = made;
        }

        private void Choose(string word, Button button)
        {
            lastWasRight = Session.Choose(word);
            if (lastWasRight)
                return;
            button.interactable = false;
            world.PlayFailure();
            message.Show(script.Text("papyrusWrong"), UIKit.Amber);
        }

        private void ClearChoices()
        {
            foreach (Transform child in choices)
                Destroy(child.gameObject);
            Choices = Array.Empty<(string, Button)>();
        }

        private IEnumerator Turn(Func<bool> skip)
        {
            next = false;
            NextButton.gameObject.SetActive(true);
            while (!next && !skip())
                yield return null;
        }

        private void Fill(PapyrusReading reading, float share)
        {
            for (int i = 0; i < 3; i++)
            {
                double probability = reading.Top[i].probability * share;
                bars[i].bar.rectTransform.sizeDelta = new Vector2((float)(250 * probability), 24);
                bars[i].bar.color = i > 0 ? UIKit.Paper : reading.IsSure ? UIKit.Gold : UIKit.Amber;
                bars[i].percent.text = $"{100 * probability:0.0}%";
            }
        }

        /// <summary>The sign being read is dark, and those that wait are pale. -1 shows all of them.</summary>
        private void Mark(int at)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                slots[i].mark.enabled = i == at;
                slots[i].picture.color = new Color(1, 1, 1, i == at || at < 0 ? 0.95f : i < at ? 0.75f : 0.3f);
            }
        }

        private StoryText With(string key, StoryText word) => script.Text(key).With(("word", word));
        private static StoryText Number(int value) => new(value.ToString(), value.ToString());

        /// <summary>Our own drawing of old papyrus: crossed fibres, torn edges and two holes.</summary>
        private static Texture2D Sheet(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            var holes = new[] { new Vector3(width * 0.205f, height * 0.93f, 34), new Vector3(width * 0.777f, height * 0.02f, 30), new Vector3(width * 0.60f, height * 0.97f, 26) };
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float torn = 26 * Mathf.PerlinNoise(x * 0.035f, y * 0.035f) + 9 * Mathf.PerlinNoise(x * 0.16f, y * 0.16f);
                float edge = Mathf.Min(Mathf.Min(x, width - 1 - x), Mathf.Min(y, height - 1 - y)) - torn + 8;
                foreach (var hole in holes)
                    edge = Mathf.Min(edge, new Vector2(x - hole.x, y - hole.y).magnitude - hole.z - 0.6f * torn);
                float fibre = 0.07f * (Mathf.PerlinNoise(x * 0.008f, y * 0.45f) - 0.5f) + 0.05f * (Mathf.PerlinNoise(x * 0.45f, y * 0.008f) - 0.5f);
                float stain = 0.12f * (Mathf.PerlinNoise(x * 0.006f + 7, y * 0.009f) - 0.5f) - (edge < 14 ? 0.16f * (1 - edge / 14) : 0);
                float tone = fibre + stain;
                pixels[y * width + x] = new Color(0.80f + tone, 0.69f + tone, 0.47f + tone, Mathf.Clamp01(edge / 2));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return texture;
        }

        private void OnDestroy()
        {
            if (sheet)
                Destroy(sheet);
        }
    }
}
