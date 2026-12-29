using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class SpeechTests
    {
        private LineCache cache;

        [SetUp]
        public void SetUp() => cache = LineCache.Parse(TestData.Read("lines_cache.json"));

        // The expected text is in drawing order, so its last letter is the first one read.
        [TestCase("مية", "ﺔﻴﻣ")]
        [TestCase("عيش", "ﺶﻴﻋ")]
        [TestCase("شمس", "ﺲﻤﺷ")]
        [TestCase("جعان", "ﻥﺎﻌﺟ")]
        [TestCase("كتير", "ﺮﻴﺘﻛ")]
        public void WordsAreJoinedAndReversed(string word, string expected) =>
            Assert.That(Codes(ArabicText.ToVisual(word)), Is.EqualTo(Codes(expected)));

        [Test]
        public void AWholeSentenceIsShaped()
        {
            // "Water… I shall write it in my register."
            string expected = ".ﻲﻠﺠﺳ ﻲﻓ ﺎﻬﺒﺘﻜﻫ ...ﺔﻴﻣ";
            Assert.That(Codes(ArabicText.ToVisual("مية… هكتبها في سجلي.")), Is.EqualTo(Codes(expected)));
        }

        [TestCase("لا", "ﻻ")]
        [TestCase("بلا", "ﻼﺑ")]
        [TestCase("لأ", "ﻷ")]
        [TestCase("لإ", "ﻹ")]
        [TestCase("لآ", "ﻵ")]
        [TestCase("العلامة", "ﺔﻣﻼﻌﻟﺍ")]
        public void LamAndAlefBecomeOneLetter(string word, string expected) =>
            Assert.That(Codes(ArabicText.ToVisual(word)), Is.EqualTo(Codes(expected)));

        [Test]
        public void LettersThatDoNotJoinBreakTheWord()
        {
            // In "دار" every letter stands alone. A lone hamza never joins.
            Assert.That(Codes(ArabicText.ToVisual("دار")), Is.EqualTo(Codes("ﺭﺍﺩ")));
            Assert.That(Codes(ArabicText.ToVisual("ماء")), Is.EqualTo(Codes("ﺀﺎﻣ")));
        }

        [Test]
        public void VowelMarksAreLeftOut() =>
            Assert.That(ArabicText.ToVisual("مَيّة"), Is.EqualTo(ArabicText.ToVisual("مية")));

        [Test]
        public void NumbersAndLatinWordsKeepTheirDirection()
        {
            string visual = ArabicText.ToVisual("مية 12.5 (Nile River) مية");
            Assert.That(visual, Does.Contain("12.5").And.Contain("(Nile River)"));
            Assert.That(visual.IndexOf("Nile", StringComparison.Ordinal), Is.LessThan(visual.IndexOf("12.5", StringComparison.Ordinal)));
        }

        [TestCase("zz_e2e_guest")]
        [TestCase("zz_")]
        [TestCase("_zz_")]
        [TestCase("12_ab")]
        [TestCase("2pac")]
        [TestCase("bob-")]
        [TestCase("-x-")]
        [TestCase("a_-b")]
        public void APlayersNameKeepsItsOwnOrder(string name)
        {
            // The words around the name change sides, the name itself does not.
            Assert.That(ArabicText.ToVisual("مية " + name + " عيش"),
                Is.EqualTo(ArabicText.ToVisual("عيش") + " " + name + " " + ArabicText.ToVisual("مية")));
            Assert.That(ArabicText.ToVisual(name), Is.EqualTo(name));
        }

        [Test]
        public void AnArabicNameIsReadFromTheRight()
        {
            Assert.That(Codes(ArabicText.ToVisual("دار")), Is.EqualTo(Codes("ﺭﺍﺩ")));
            // With a number behind an underscore the Arabic part still comes first, read from the right.
            Assert.That(Codes(ArabicText.ToVisual("دار_1")), Is.EqualTo(Codes("1_ﺭﺍﺩ")));
        }

        [Test]
        public void LongTextBreaksBeforeItIsReversed()
        {
            var lines = ArabicText.ToVisualLines("مية عيش شمس", 7, line => line.Length);
            Assert.That(lines.Select(Codes), Is.EqualTo(new[]
            {
                Codes(ArabicText.ToVisual("مية عيش")), Codes(ArabicText.ToVisual("شمس"))
            }));
            Assert.That(ArabicText.ToVisualLines("مية", 1, line => line.Length), Has.Count.EqualTo(1));
        }

        [Test]
        public void EveryLetterInTheCacheCanBeShaped()
        {
            foreach (var line in cache.Lines.Values.SelectMany(lines => lines))
                Assert.That(ArabicText.ToVisual(line.Arabic).Where(letter =>
                    char.IsLetter(letter) && letter < 'ﺀ'), Is.Empty, line.Arabic);
        }

        [Test]
        public void MerytAndAmennakhtHaveALineForEverything()
        {
            foreach (string villager in new[] { "meryt", "amennakht" })
            foreach (var concept in Concept.ParseFile(TestData.Read("concepts.json")))
            foreach (SpeechEvent moment in Enum.GetValues(typeof(SpeechEvent)))
            {
                // While the player is still guessing, her hints must not give the word away.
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

        [Test]
        public void MissingLinesFallBackStepByStep()
        {
            const string reply = "[{\"arabic\":\"X\",\"transliteration\":\"x\",\"english\":\"x\"}]";
            string generic = string.Join(",", new[]
                {
                    "asking", "confused", "understood", "taught_other", "learned_from_other",
                    "teach_player", "player_correct", "player_wrong", "show_answer"
                }
                .Select(name => $"\"any.any.{name}\":{reply.Replace("X", "generic")}"));
            var small = LineCache.Parse("{\"request\":{\"maxWords\":40},\"lines\":{" + generic
                + ",\"meryt.sun.asking\":" + reply.Replace("X", "exact")
                + ",\"meryt.any.asking\":" + reply.Replace("X", "villager")
                + ",\"any.water.asking\":" + reply.Replace("X", "concept") + "}}");
            string Find(string villager, string concept) => small.Find(villager, concept, SpeechEvent.Asking)[0].Arabic;

            Assert.That(Find("meryt", "sun"), Is.EqualTo("exact"));
            Assert.That(Find("meryt", "water"), Is.EqualTo("villager"));
            Assert.That(Find("naunakhte", "water"), Is.EqualTo("concept"));
            Assert.That(Find("naunakhte", "bread"), Is.EqualTo("generic"));
        }

        [Test]
        public void ACacheWithoutFallbacksOrWithLongLinesIsRefused()
        {
            Assert.Throws<AIDataException>(() => LineCache.Parse("{\"request\":{\"maxWords\":40},\"lines\":{}}"));
            string file = TestData.Read("lines_cache.json");
            Assert.Throws<AIDataException>(() => LineCache.Parse(file.Replace("\"maxWords\": 40", "\"maxWords\": 2")));
        }

        [Test]
        public void NobodyRepeatsThemselves()
        {
            var lines = new VillagerLines(cache, 3);
            var said = Enumerable.Range(0, 50).Select(_ => lines.Pick("meryt", "water", SpeechEvent.Asking)).ToList();
            for (int i = 1; i < said.Count; i++)
                Assert.That(said[i], Is.Not.SameAs(said[i - 1]));
        }

        [Test]
        public void TheSameSeedSaysTheSameThings()
        {
            List<string> Play(int seed)
            {
                var lines = new VillagerLines(cache, seed);
                return Enumerable.Range(0, 30).Select(i =>
                    lines.Pick(i % 2 == 0 ? "meryt" : "amennakht", i % 3 == 0 ? "sun" : "bread", (SpeechEvent)(i % 9)).Arabic).ToList();
            }
            Assert.That(Play(5), Is.EqualTo(Play(5)));
            Assert.That(Play(5), Is.Not.EqualTo(Play(6)));
        }

        private static string Codes(string text) => string.Join(" ", text.Select(letter => ((int)letter).ToString("X4")));
    }
}
