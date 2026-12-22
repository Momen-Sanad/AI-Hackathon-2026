using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class WorldTextTests
    {
        private Tuning tuning;
        private List<Concept> vocabulary;
        private List<Concept> learnable;
        private WorldTexts texts;
        private Teacher meryt;
        private PlayerVocabulary player;

        [SetUp]
        public void SetUp()
        {
            tuning = TestData.Tuning;
            vocabulary = Concept.ParseVocabulary(TestData.Read("concepts.json"));
            learnable = Concept.ParseFile(TestData.Read("concepts.json"));
            texts = WorldTexts.Parse(TestData.Read("world_texts.json"), vocabulary);
            var profile = VillagerProfile.ParseFile(TestData.Read("villagers.json"))[0];
            meryt = new Teacher(tuning, new VillagerBrain(tuning, profile, learnable), learnable);
            player = new PlayerVocabulary(tuning.Teaching, new[] { meryt });
        }

        // The signs

        [Test]
        public void OnlyTheDemoWordsCanBeLearned()
        {
            Assert.That(learnable.Select(concept => concept.Id),
                Is.EqualTo(new[]
                {
                    "water", "bread", "sun", "hungry", "many", "jar", "house",
                    "book", "walk", "road", "door", "field", "see"
                }));
            Assert.That(vocabulary.Count, Is.GreaterThan(learnable.Count));
            Assert.That(meryt.PlayerKnowledge().Count, Is.EqualTo(learnable.Count), "villagers never teach the others");
        }

        [Test]
        public void EverySignHasARealHieroglyphAndADrawing()
        {
            foreach (var concept in vocabulary)
            {
                Assert.That(concept.Gardiner, Does.Match("^[A-Z][a-z]?[0-9]+[A-Z]?$"), concept.Id);
                Assert.That(concept.Arabic, Is.Not.Empty, concept.Id);
                Assert.That(concept.Egyptian, Is.Not.Empty, concept.Id);
                Assert.That(concept.Hieroglyph.SelectMany(stroke => stroke).All(point =>
                    point.X >= 0 && point.X <= 100 && point.Y >= 0 && point.Y <= 100), $"{concept.Id} fits its box");
            }
        }

        // Known and unknown signs

        [Test]
        public void AStrangerReadsNothing()
        {
            foreach (var text in texts.Texts)
            {
                var reading = player.Read(text);
                Assert.That(reading.Understood, Is.Zero, text.Name);
                Assert.That(reading.Lines.SelectMany(line => line).All(sign => sign.Translation == null), text.Name);
            }
        }

        [Test]
        public void AWordInTheDictionaryIsTranslated()
        {
            var carrier = texts.Find("Water Carrier");
            Assert.That(player.Read(carrier).Summary, Is.EqualTo("0 of 4 signs understood"));

            player.SetDictionary(new[] { " Water ", "", null });
            var reading = player.Read(carrier);
            Assert.That(reading.Lines[0].Select(sign => sign.Concept.Id),
                Is.EqualTo(new[] { "water", "jar", "carry", "well" }));
            Assert.That(reading.Lines[0].Select(sign => sign.Translation), Is.EqualTo(new[] { "مية", null, null, null }));
            Assert.That(reading.Summary, Is.EqualTo("1 of 4 signs understood"));

            player.SetDictionary(Array.Empty<string>());
            Assert.That(player.Read(carrier).Understood, Is.Zero, "a word that is gone is not known");
            player.SetDictionary(new[] { "مية" });
            Assert.That(player.Read(carrier).Understood, Is.EqualTo(1), "Arabic counts too");
        }

        [Test]
        public void AWordCountsOnceAVillagerIsSure()
        {
            var ledger = texts.Find("The Flood Ledger");
            var sun = learnable.Find(concept => concept.Id == "sun");
            int rounds = 0;
            while (meryt.Speaker.PlayerKnows(sun) < tuning.Teaching.LearnedThreshold)
            {
                Assert.That(player.Read(ledger).Understood, Is.Zero, $"after {rounds} right answers");
                meryt.Player.AnsweredRight(sun.HieroglyphId, sun.Id);
                Assert.That(++rounds, Is.LessThan(10));
            }
            Assert.That(rounds, Is.EqualTo(3), "one right answer may be luck");
            Assert.That(player.Read(ledger).Understood, Is.EqualTo(1));
            meryt.Reset();
            Assert.That(player.Read(ledger).Understood, Is.Zero);
        }

        [Test]
        public void SignsNobodyCanTeachYetStayUnknown()
        {
            player.SetDictionary(vocabulary.Select(concept => concept.English));
            foreach (var sign in texts.Texts.SelectMany(text => player.Read(text).Lines).SelectMany(line => line))
                Assert.That(sign.IsKnown, Is.EqualTo(sign.Concept.IsLearnable), sign.Concept.Id);
        }

        [Test]
        public void TheCounterCountsEverySignOfAScroll()
        {
            var ledger = texts.Find("The Flood Ledger");
            player.SetDictionary(new[] { "water" });
            var reading = player.Read(ledger);
            Assert.That(reading.Total, Is.EqualTo(ledger.Lines.Sum(line => line.Count)));
            Assert.That(reading.Understood, Is.EqualTo(3), "water is on the scroll three times");
        }

        // The texts of the village

        [Test]
        public void EverybodyInTheSceneSpeaksInTokens()
        {
            string scene = File.ReadAllText(Path.Combine(TestData.ProjectFolder, "Assets/Scenes/EgyptianVillage.unity"));
            var found = new List<string>();
            foreach (string part in Regex.Split(scene, "(?m)^--- "))
            {
                var kind = Regex.Match(part, @"EgyptianVillage\.(Interactable|Glyph)(Villager|Object|SpeechVillager|Scroll)\b");
                if (!kind.Success)
                    continue;
                string name = Regex.Match(part, @"(?m)^  displayName: (.*?)\r?$").Groups[1].Value;
                Assert.That(kind.Groups[1].Value, Is.EqualTo("Glyph"),
                    $"\"{name}\" still speaks English. Run Thoth AI > Apply no-shared-language.");
                var text = texts.Find(name);
                Assert.That(text, Is.Not.Null, $"\"{name}\" has no tokens in world_texts.json");
                Assert.That(text.IsScroll, Is.EqualTo(kind.Groups[2].Value == "Scroll"), name);
                found.Add(name);
            }
            Assert.That(found, Is.EquivalentTo(new[]
            {
                "Caravan Guide", "West Lane Resident", "Water Carrier", "Temple Attendant", "Library Archivist",
                "The Flood Ledger", "Guide to the Caravan Roads"
            }));
        }

        [Test]
        public void EveryTextHasSomethingToLearnAndKeepsItsMeaning()
        {
            foreach (var text in texts.Texts)
            {
                Assert.That(text.Lines.SelectMany(line => line).Any(concept => concept.IsLearnable), text.Name);
                Assert.That(text.MeaningEnglish, Is.Not.Empty, text.Name);
                Assert.That(text.Title, Is.Not.Empty, text.Name);
                Assert.That(texts.Icon(text.Icon), Is.Not.Empty, text.Name);
            }
            Assert.That(texts.Find("The Flood Ledger").MeaningEnglish, Does.StartWith("FIRST MONTH OF THE RISING WATER\n\n"));
        }

        [Test]
        public void VillagersPointOnlyWhenTheySayWhere()
        {
            foreach (var text in texts.Texts.Where(text => !text.IsScroll))
                Assert.That(text.Place != null, Is.EqualTo(text.Lines[0].Any(concept => concept.IsDirection)), text.Name);
        }

        [Test]
        public void BadFilesAreExplained()
        {
            string json = TestData.Read("world_texts.json");
            void Fails(string from, string to, string reason)
            {
                Assert.That(json, Does.Contain(from));
                Assert.That(() => WorldTexts.Parse(json.Replace(from, to), vocabulary),
                    Throws.TypeOf<AIDataException>().With.Message.Contains(reason));
            }
            Fails("\"carry\"", "\"camel\"", "\"camel\", which is not in concepts");
            Fails("[[\"water\", \"jar\", \"carry\", \"well\"]]", "[[]]", "without tokens");
            Fails("[[\"water\", \"jar\", \"carry\", \"well\"]]", "[[\"water\"]]", "no sign for a direction");
            Fails("\"icon\": \"drop\"", "\"icon\": \"bird\"", "no icon \"bird\"");
        }

        [Test]
        public void ANewMeaningChangesNothingElse()
        {
            string json = TestData.Read("world_texts.json");
            const string meaning = "He said \"drink\".\n\nThen he left.";
            string changed = WorldTexts.WithMeaning(json, "Water Carrier", meaning);
            var after = WorldTexts.Parse(changed, vocabulary);
            foreach (var text in texts.Texts)
                Assert.That(after.Find(text.Name).MeaningEnglish,
                    Is.EqualTo(text.Name == "Water Carrier" ? meaning : text.MeaningEnglish));
            Assert.That(WorldTexts.WithMeaning(changed, "Water Carrier", texts.Find("Water Carrier").MeaningEnglish),
                Is.EqualTo(json));
        }
    }
}
