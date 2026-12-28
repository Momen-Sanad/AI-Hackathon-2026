using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    /// <summary>The seven signs that come after the story.</summary>
    public sealed class MoreSignsTests
    {
        private Tuning tuning;
        private List<Concept> concepts, later;
        private List<VillagerProfile> villagers;
        private List<GlyphTemplates> templates;

        [SetUp]
        public void SetUp()
        {
            tuning = TestData.Tuning;
            concepts = Concept.ParseFile(TestData.Read("concepts.json"));
            later = Concept.ParseLater(TestData.Read("concepts.json"));
            villagers = VillagerProfile.ParseFile(TestData.Read("villagers.json"));
            templates = GlyphTemplateFile.Parse(TestData.Read("glyph_templates.json"))
                .Concat(GlyphTemplateFile.Parse(TestData.Read("more_glyphs.json"))).ToList();
        }

        [Test]
        public void TheStoryKeepsItsThirteenWords()
        {
            Assert.That(concepts, Has.Count.EqualTo(13));
            Assert.That(later.Select(concept => concept.Id), Is.EquivalentTo(new[] { "tree", "stone", "fire", "canal", "night", "carry", "village" }));
            Assert.That(later.All(concept => !concept.IsLearnable && concept.Objects.Count == 1));
            var objects = concepts.Concat(later).SelectMany(concept => concept.Objects).ToList();
            Assert.That(objects, Is.Unique);
        }

        [Test]
        public void TheFileHoldsTheSeedDrawings() =>
            Assert.That(TestData.Read("more_glyphs.json").Replace("\r", ""), Is.EqualTo(GlyphTemplateFile.Write(SeedGlyphs.CreateMore())));

        [Test]
        public void EveryWordHasADrawingAndLines()
        {
            var cache = LineCache.Parse(TestData.Read("lines_cache.json"));
            foreach (var concept in later)
            {
                Assert.That(templates.Any(glyph => glyph.Id == tuning.Simulation.Signs[concept.Id]), concept.Id);
                foreach (string villager in new[] { "meryt", "amennakht" })
                foreach (SpeechEvent moment in Enum.GetValues(typeof(SpeechEvent)))
                {
                    bool secret = moment == SpeechEvent.TeachPlayer || moment == SpeechEvent.PlayerWrong;
                    string key = LineCache.Key(villager, concept.Id, moment);
                    Assert.That(cache.Lines.ContainsKey(key), key);
                    foreach (var line in cache.Lines[key])
                    {
                        Assert.That(line.Arabic, secret ? Does.Not.Contain(concept.Arabic) : Does.Contain(concept.Arabic), key);
                        if (secret)
                            Assert.That(line.English, Does.Not.Match($"(?i)\\b{concept.Id}\\b"), key);
                        Assert.That(line.Arabic.Split(' ').Length, Is.LessThanOrEqualTo(12), key);
                        Assert.That(line.Transliteration, Is.Not.Empty, key);
                    }
                }
            }
        }

        [Test]
        public void TwentyDrawingsAreToldApart()
        {
            var recognizer = new PDollarRecognizer(tuning.Recognizer, templates);
            const int tries = 400;
            var more = SeedGlyphs.CreateMore().Select(glyph => glyph.Id).ToHashSet();
            // Each sign has a hand of its own, so they can be tried at the same time and always give the same numbers.
            var results = templates.Select((glyph, n) => (glyph, hand: new HandNoise(tuning.HandNoise, 5 + n))).AsParallel().AsOrdered()
                .Select(item => (item.glyph, taken: Enumerable.Range(0, tries).Select(i =>
                {
                    var best = recognizer.Recognize(item.hand.Redraw(item.glyph.Drawings[i % item.glyph.Drawings.Count]))[0];
                    return best.Score < tuning.Recognizer.NewGlyphThreshold ? "a new sign" : best.GlyphId;
                }).ToList())).ToList();
            var wrong = new Dictionary<string, int>();
            int all = 0, right = 0;
            var report = new List<string>();
            foreach (var (glyph, taken) in results)
            {
                Assert.That(glyph.Drawings.All(drawing => recognizer.Recognize(drawing)[0].GlyphId == glyph.Id), glyph.Id);
                double nearest = glyph.Drawings.Max(drawing => recognizer.Recognize(drawing)[1].Score);
                Assert.That(nearest, Is.LessThan(0.9), glyph.Id + " looks like " + recognizer.Recognize(glyph.Drawings[0])[1]);
                int good = taken.Count(took => took == glyph.Id);
                foreach (var same in taken.Where(took => took != glyph.Id).GroupBy(took => took))
                    wrong[$"{glyph.Id} taken for {same.Key}"] = same.Count();
                all += tries;
                right += good;
                report.Add($"{glyph.Id},{100.0 * good / tries:0.0}");
                string which = glyph.Id + ": " + string.Join("; ", wrong.Select(pair => $"{pair.Key} {pair.Value}"));
                if (more.Contains(glyph.Id))
                    Assert.That(good, Is.GreaterThanOrEqualTo(tries * 0.95), which);
                else
                    Assert.That(taken.Count(more.Contains), Is.LessThanOrEqualTo(tries * 0.03), "the new signs take little from the old ones: " + which);
            }
            report.Insert(0, $"sign,percent right of {tries} shaky drawings");
            report.Add($"all,{100.0 * right / all:0.00}");
            report.AddRange(wrong.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key},{pair.Value} of {tries}"));
            Assert.That(right, Is.GreaterThanOrEqualTo(all * 0.98), "all twenty together");
            string folder = Path.Combine(TestData.ProjectFolder, "Logs");
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, "twenty_signs.csv"), report);
        }

        [Test]
        public void WhatWasLearnedStays()
        {
            var brain = New(0, concepts);
            brain.Lexicon.Teach(SeedGlyphs.Wave, "water");
            brain.Lexicon.Teach(SeedGlyphs.Wave, "water");
            brain.Places.Confirm("well", "water", 3);
            double before = brain.Lexicon.Probability(SeedGlyphs.Wave, "water"), place = brain.Places.Boost("well", "water");
            brain.Extend(later);
            Assert.That(brain.Lexicon.Concepts.Count, Is.EqualTo(20));
            Assert.That(brain.Lexicon.Probability(SeedGlyphs.Wave, "water"), Is.EqualTo(before).Within(0.05));
            Assert.That(brain.Lexicon.Concepts.Sum(word => brain.Lexicon.Probability(SeedGlyphs.Wave, word)), Is.EqualTo(1).Within(1e-9));
            Assert.That(brain.Lexicon.Probability("g_new", "tree"), Is.EqualTo(1.0 / 20).Within(1e-9));
            Assert.That(brain.Places.Boost("well", "water"), Is.GreaterThanOrEqualTo(place * 0.9));
        }

        [Test]
        public void SomebodyWhoComesLaterIsLikeTheOthers()
        {
            var words = concepts.ToList();
            var early = New(1, words);
            var teacher = new Teacher(tuning, early, words);
            words.AddRange(later);
            early.Extend(later);
            teacher.Extend(later);
            var late = New(1, words);
            foreach (var brain in new[] { early, late })
                brain.Lexicon.Teach(SeedGlyphs.Tree, "tree");
            Assert.That(late.Lexicon.Probability(SeedGlyphs.Tree, "tree"), Is.EqualTo(early.Lexicon.Probability(SeedGlyphs.Tree, "tree")).Within(1e-9));
            var second = new Teacher(tuning, late, words);
            foreach (var word in words)
                Assert.That(second.Speaker.PlayerKnows(word), Is.EqualTo(teacher.Speaker.PlayerKnows(word)).Within(1e-9), word.Id);
        }

        [Test]
        public void EverybodyStillLearnsInTwoLessonsAndPassesTheWordOn()
        {
            foreach (var word in later)
            {
                var words = concepts.ToList();
                var meryt = New(0, words);
                var amennakht = New(1, words);
                words.AddRange(later);
                meryt.Extend(later);
                amennakht.Extend(later);
                string sign = tuning.Simulation.Signs[word.Id];
                var pointing = new SceneContext(word.Objects, word.Objects[0]);
                for (int lesson = 0; lesson < 2; lesson++)
                {
                    meryt.Listen();
                    meryt.Hear(sign, pointing);
                    meryt.Decide();
                    Assert.That(meryt.Now.Guess, Is.EqualTo(word.Id));
                    meryt.WaitForAnswer();
                    meryt.Answer(true);
                }
                meryt.Leave();
                Assert.That(SharedLanguage.Belief(meryt, word.Id), Is.GreaterThan(tuning.SharedLanguage.Belief), word.Id);
                var transmission = new Transmission(tuning.Transmission);
                Assert.That(transmission.SignFor(meryt, word.Id), Is.EqualTo(sign));
                Assert.That(transmission.Share(meryt, amennakht, word.Id, _ => null), Is.Not.Null);
                Assert.That(amennakht.Interpret(sign, SceneContext.Empty)[0].Concept, Is.EqualTo(word.Id));
            }
        }

        [Test]
        public void AVillagerTeachesThePlayerEveryNewWord()
        {
            var words = concepts.ToList();
            var scribe = New(1, words);
            var teacher = new Teacher(tuning, scribe, words);
            var vocabulary = new PlayerVocabulary(tuning.Teaching, new[] { teacher });
            Assert.That(vocabulary.Knows(later[0]), Is.False);
            words.AddRange(later);
            scribe.Extend(later);
            teacher.Extend(later);
            vocabulary.Open(later);
            foreach (var word in later)
            // As many right answers as for the first words, when the dictionary does not help.
            for (int answer = 1; answer <= 3; answer++)
            {
                Assert.That(teacher.BeginHieroglyph(word.Id));
                Assert.That(teacher.Now.Concept.Id, Is.EqualTo(word.Id));
                teacher.WaitForAnswer();
                teacher.Answer(word.Id);
                Assert.That(teacher.Now.State, Is.EqualTo(LessonState.Correct));
                Assert.That(vocabulary.Knows(word), Is.EqualTo(answer == 3), $"{word.Id} after {answer} right answers");
            }
        }

        /// <summary>
        /// The example of Docs/SCALABILITY.md: one more word, "month", with nothing but the lines that are changed here. The files
        /// of the game stay as they are. It does not cover the thing to click in the village, or the eighteen lines of speech.
        /// </summary>
        [Test]
        public void OneMoreWordNeedsOnlyDataFiles()
        {
            // concepts.json: the word is there with its hieroglyph, and gets "later" and a thing to point at.
            string words = TestData.Read("concepts.json");
            var month = new Regex("(\"id\": \"month\",\\s+\"learnable\": false,)([^{}]*?\"objects\": )\\[\\]");
            Assert.That(month.Matches(words), Has.Count.EqualTo(1));
            later = Concept.ParseLater(month.Replace(words, "$1 \"later\": true,$2[\"moon_dish\"]"));
            Assert.That(later, Has.Count.EqualTo(8));
            // tuning.json: the drawing that belongs to the word in the simulations.
            tuning = Tuning.Parse(TestData.Read("tuning.json").Replace("\"tree\": \"g_tree\",", "\"tree\": \"g_tree\", \"month\": \"g_crescent\","));
            // more_glyphs.json: the drawing, two times a little different.
            templates.AddRange(GlyphTemplateFile.Parse(@"{""glyphs"": [{""id"": ""g_crescent"", ""drawings"": [
                [[5,75, 10,50, 22,28, 38,14, 50,10, 62,14, 78,28, 90,50, 95,75, 84,58, 70,45, 50,40, 30,45, 16,58, 5,75]],
                [[8,80, 10,52, 24,26, 40,12, 52,9, 66,14, 80,30, 91,52, 93,80, 80,60, 66,48, 50,44, 32,48, 18,60, 8,80]]]}]}"));

            var recognizer = new PDollarRecognizer(tuning.Recognizer, templates);
            var hand = new HandNoise(tuning.HandNoise, 40);
            var moon = templates[templates.Count - 1];
            int good = Enumerable.Range(0, 200).Count(i => recognizer.Recognize(hand.Redraw(moon.Drawings[i % 2]))[0].GlyphId == moon.Id);
            Assert.That(good, Is.GreaterThanOrEqualTo(190), "of 200 shaky drawings");
            // The other signs, each with a hand of its own, so they can be tried at the same time.
            var taken = templates.Where(glyph => glyph != moon).Select((glyph, n) => (glyph, hand: new HandNoise(tuning.HandNoise, 41 + n))).AsParallel().AsOrdered()
                .Select(item => (item.glyph.Id, count: Enumerable.Range(0, 100).Count(i => recognizer.Recognize(item.hand.Redraw(item.glyph.Drawings[i % item.glyph.Drawings.Count]))[0].GlyphId == moon.Id))).ToList();
            Assert.That(taken.All(item => item.count <= 3), string.Join("; ", taken));
            EverybodyStillLearnsInTwoLessonsAndPassesTheWordOn();
            AVillagerTeachesThePlayerEveryNewWord();
            TestContext.WriteLine($"month: {good} of 200 shaky drawings");
        }

        private VillagerBrain New(int who, IReadOnlyList<Concept> words) => new VillagerBrain(tuning, villagers[who], words);
    }
}
