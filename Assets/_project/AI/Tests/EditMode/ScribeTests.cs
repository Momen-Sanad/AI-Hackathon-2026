using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class ScribeTests
    {
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["meryt"] = "Meryt", ["amennakht"] = "Amennakht", ["tomb_worker"] = "Tomb worker", ["water_carrier"] = "Water carrier",
            ["gardener"] = "Gardener"
        };

        private static ScribeEvent Event(int id, int day, string who, string action, string target = null, string word = null, string reason = null) =>
            new ScribeEvent("e" + id, day, who, action, target, word, reason);

        /// <summary>A small game in which every action happens. The grain is late from day 4.</summary>
        private static ScribeRequest Game => new ScribeRequest(Names, new[]
        {
            Event(1, 1, "meryt", "understood", "player", "water"),
            Event(2, 1, "meryt", "understood", "player", "hungry"),
            Event(3, 2, "amennakht", "taught_by", "meryt", "water"),
            Event(4, 4, "village", "wages_late", reason: "the grain did not come"),
            Event(5, 5, "meryt", "shares_food", "tomb_worker", reason: "trusts the tomb worker"),
            Event(6, 5, "water_carrier", "borrows_grain", "meryt", reason: "the grain jar is empty"),
            Event(7, 6, "gardener", "complains", reason: "rations are 3 days late"),
            Event(8, 6, "tomb_worker", "works", reason: "loyal to the work"),
            Event(9, 8, "tomb_worker", "joins_strike", reason: "rations are 5 days late"),
            Event(10, 10, "meryt", "joins_strike", reason: "rations are 7 days late"),
            Event(11, 10, "water_carrier", "joins_strike", reason: "2 already joined"),
            Event(12, 11, "gardener", "joins_strike", reason: "rations are 8 days late"),
            Event(13, 12, "amennakht", "joins_strike", reason: "rations are 9 days late")
        });

        private static Verdict Check(string line, params int[] events) =>
            new MaatVerifier(Game).CheckEnglish(line, events.Select(id => "e" + id));

        private static Verdict CheckArabic(string line, params int[] events) =>
            new MaatVerifier(Game).CheckArabic(line, events.Select(id => "e" + id));

        /// <summary>Whole games from the real village, with the same bookkeeping as Play/Program.cs.</summary>
        internal static IEnumerable<ScribeRequest> RealGames(int games)
        {
            string tuningText = TestData.Read("tuning.json");
            int society = tuningText.IndexOf("\"society\"", StringComparison.Ordinal);
            for (int seed = 1; seed <= games; seed++)
            {
                var tuning = Tuning.Parse(tuningText.Substring(0, society) + tuningText.Substring(society).Replace("\"seed\": 1", "\"seed\": " + seed));
                var concepts = Concept.ParseFile(TestData.Read("concepts.json"));
                var village = new VillageSociety(tuning, VillagerProfile.ParseFile(TestData.Read("villagers.json"))
                    .Where(profile => profile.Society != null).Select(profile => new VillagerBrain(tuning, profile, concepts)).ToList());
                var events = new List<ScribeEvent>();
                void Add(int day, string who, string action, string target, string word, string reason) =>
                    events.Add(Event(events.Count + 1, day, who, action, target, word, reason));
                foreach (var (word, sign) in new[] { ("water", "g_wave"), ("hungry", "g_figure"), ("many", "g_three_bars") }.Take(1 + seed % 3))
                {
                    var meryt = village.Find("meryt");
                    for (int lesson = 0; lesson < 4 && !village.Knows(meryt, word); lesson++)
                        meryt.Mind.Lexicon.Teach(sign, word);
                    Add(1, "meryt", "understood", "player", word, null);
                }
                int lateFrom = 2 + seed % 5, length = 6 + seed % 20;
                var before = new Dictionary<string, AgentAction>();
                for (int day = 1; day <= length; day++)
                {
                    var report = village.NextDay(day < lateFrom);
                    if (day == lateFrom)
                        Add(day, "village", "wages_late", null, null, "the grain did not come");
                    foreach (var passed in report.Words)
                        Add(day, passed.To, "taught_by", passed.From, passed.Concept, null);
                    foreach (var agent in village.Agents)
                    {
                        bool isNew = !before.TryGetValue(agent.Id, out var last) || last != agent.Chosen.Action;
                        before[agent.Id] = agent.Chosen.Action;
                        string action = agent.Chosen.Action switch
                        {
                            AgentAction.Work => "works", AgentAction.ShareFood => "shares_food", AgentAction.Borrow => "borrows_grain",
                            AgentAction.Complain => "complains", _ => null
                        };
                        if (report.Joined.Contains(agent))
                            Add(day, agent.Id, "joins_strike", null, null, agent.Chosen.Reason);
                        else if (isNew && action != null)
                            Add(day, agent.Id, action, agent.Chosen.Target, null, agent.Chosen.Reason);
                    }
                }
                yield return new ScribeRequest(Names, events);
            }
        }

        // ---- The templates ----

        [Test]
        public void TheFallbackSaysOnlyWhatHappened()
        {
            int lines = 0;
            foreach (var request in RealGames(60).Append(Game))
            {
                var maat = new MaatVerifier(request);
                var record = ScribeFallback.Write(request);
                Assert.That(record.Lines, Has.Count.InRange(1, ScribeRecord.MaxLines));
                foreach (var line in record.Lines)
                {
                    var english = maat.CheckEnglish(line.English, line.Events);
                    var arabic = maat.CheckArabic(line.Arabic, line.Events);
                    Assert.That(english.Reason, Is.Null, line.English);
                    Assert.That(arabic.Reason, Is.Null, line.Arabic);
                    Assert.That(english.Events, Is.EqualTo(arabic.Events), "both languages tell the same: " + line.English);
                    lines++;
                }
            }
            TestContext.WriteLine($"{lines} template lines checked in both languages");
        }

        [Test]
        public void EveryEventCanBeToldTruly()
        {
            foreach (var request in RealGames(12).Append(Game))
            {
                var maat = new MaatVerifier(request);
                foreach (var item in request.Events)
                {
                    var line = ScribeFallback.Tell(request, new[] { item });
                    Assert.That(maat.CheckEnglish(line.English, line.Events).Events, Is.EqualTo(new[] { item.Id }), line.English);
                    Assert.That(maat.CheckArabic(line.Arabic, line.Events).Events, Is.EqualTo(new[] { item.Id }), line.Arabic);
                }
            }
        }

        [Test]
        public void TheFallbackChoosesTheImportantMoments()
        {
            var record = ScribeFallback.Write(Game);
            Assert.That(record.Lines.Select(line => string.Join(",", line.Events)),
                Is.EqualTo(new[] { "e1", "e3", "e4", "e5", "e9", "e9,e10,e11" }));
            Assert.That(record.Lines[4].English, Is.EqualTo("Day 8. The tomb worker was the first to put down his tools. The grain was five days late."));
            Assert.That(record.Lines[5].English, Is.EqualTo("Day 10. Meryt and the water carrier stopped work. Three of the five had stopped work."));
            foreach (var line in record.Lines)
                TestContext.WriteLine(line.English + "\n" + line.Arabic);
        }

        [Test]
        public void TheSameGameGivesTheSameFallback() =>
            Assert.That(ScribeFallback.Write(Game).ToJson(), Is.EqualTo(ScribeFallback.Write(ScribeRequest.Parse(Game.ToJson())).ToJson()));

        [Test]
        public void AQuietOrEmptyGameIsNoProblem()
        {
            Assert.That(ScribeFallback.Write(new ScribeRequest(Names, Array.Empty<ScribeEvent>())).Lines, Is.Empty);
            var quiet = ScribeFallback.Write(new ScribeRequest(Names, new[]
                { Event(1, 3, "meryt", "dances"), Event(2, 3, "somebody", "complains"), Event(3, 4, "meryt", "taught_by", "nobody", "water") }));
            Assert.That(quiet.Lines, Is.Empty, "nothing is made up for events it does not know");
        }

        [Test]
        public void TheArabicWordsAreThoseOfTheGame()
        {
            var concepts = Concept.ParseFile(TestData.Read("concepts.json")).ToDictionary(concept => concept.Id);
            foreach (var word in ScribeFallback.ArabicWords)
                Assert.That(word.Value, Is.EqualTo(concepts[word.Key].Arabic));
        }

        [Test]
        public void TheDayAndTheNumbersStayApartWhenArabicIsDrawn()
        {
            foreach (var line in ScribeFallback.Write(Game).Lines)
            {
                string drawn = ArabicText.ToVisual(line.Arabic);
                Assert.That(drawn, Does.EndWith("ﻡﻮﻳ"), "a line starts with the day on the right");
                Assert.That(drawn.Any(letter => letter >= 'ا' && letter <= 'ي'), Is.False, "every letter has a joined form");
            }
        }

        // ---- Ma'at ----

        [TestCase("Day 8. The tomb worker put down his tools. The grain was five days late.", 9)]
        [TestCase("On day 8 the tomb worker laid down his tools because the grain was late.", 9)]
        [TestCase("Day 1. Meryt learned the word 'water' from the stranger.", 1)]
        [TestCase("Day 1. The stranger taught Meryt the words “water” and “hungry”.", 1, 2)]
        [TestCase("Day 2. The word \"water\" passed from Meryt to Amennakht. It is written.", 3)]
        [TestCase("Day 2. Amennakht the scribe was taught the word water by Meryt.", 3)]
        [TestCase("Day 4. No grain came to the village.", 4)]
        [TestCase("Day 5. The water carrier borrowed grain from Meryt. His grain jar was empty.", 6)]
        [TestCase("Day 6. The gardener complained and the tomb worker worked.", 7, 8)]
        [TestCase("Day 10. Meryt and the water carrier joined the tomb worker. Three of the five had stopped work.", 9, 10, 11)]
        [TestCase("Day 10: Two villagers stopped work.", 10, 11)]
        [TestCase("Day 6. The gardener complained. Then, on day 8, the tomb worker stopped work.", 7, 9)]
        [TestCase("Day 5. The water carrier borrowed Meryt's grain.", 6)]
        [TestCase("Day 12. Three of the five had stopped work by day 10.", 9, 10, 11)]
        [TestCase("Day 10. Most of the village had stopped work.", 9, 10, 11)]
        [TestCase("Day 12. Amennakht was the last to stop work. All five had put down their tools.", 9, 10, 11, 12, 13)]
        public void ATrueLinePasses(string line, params int[] events) => Assert.That(Check(line, events).Reason, Is.Null);

        [TestCase("Day 8. The gardener put down his tools.", 9, TestName = "wrong name")]
        [TestCase("Day 8. Naunakhte stopped work.", 9, TestName = "name of nobody in the village")]
        [TestCase("Day 9. The tomb worker put down his tools.", 9, TestName = "wrong day")]
        [TestCase("Day 8. The tomb worker put down his tools. Day 9. The grain was five days late.", 9, TestName = "wrong day in the second half")]
        [TestCase("The tomb worker put down his tools. Day 40.", 9, TestName = "a day on its own")]
        [TestCase("The tomb worker put down his tools, on day 40.", 9, TestName = "a day after a comma")]
        [TestCase("Day 8. The tomb worker complained.", 9, TestName = "wrong action")]
        [TestCase("Day 6. The tomb worker stopped work.", 8, TestName = "opposite action")]
        [TestCase("Day 1. Meryt learned the word 'bread' from the stranger.", 1, TestName = "wrong word")]
        [TestCase("Day 1. Meryt learned the words 'water' and 'hungry' from the stranger.", 1, TestName = "a word that is not cited")]
        [TestCase("Day 8. The tomb worker put down his tools. The grain was six days late.", 9, TestName = "wrong number of days")]
        [TestCase("Day 10. Meryt and the water carrier stopped work. Four of the five had stopped work.", 9, 10, 11, TestName = "wrong number of people")]
        [TestCase("Day 10. Meryt and the water carrier stopped work. Three of the six had stopped work.", 9, 10, 11, TestName = "wrong size of the village")]
        [TestCase("Day 10. All had stopped work.", 9, 10, 11, TestName = "not all")]
        [TestCase("Day 10. Three of the five stopped work.", 9, 10, 11, TestName = "three in all, but not on that day")]
        [TestCase("Day 8. The tomb worker put down his tools.", 99, TestName = "unknown event")]
        [TestCase("Day 8. The tomb worker put down his tools.", 9, 99, TestName = "one unknown event among real ones")]
        [TestCase("Day 8. The tomb worker put down his tools.", 4, TestName = "true, but the cited event is another")]
        [TestCase("Day 8. The tomb worker put down his tools.", TestName = "no event")]
        [TestCase("Day 2. Amennakht taught Meryt the word water.", 3, TestName = "teacher and pupil swapped")]
        [TestCase("Day 2. The word water passed from Amennakht to Meryt.", 3, TestName = "passed the wrong way")]
        [TestCase("Day 5. The tomb worker shared his food with Meryt.", 5, TestName = "giver and receiver swapped")]
        [TestCase("Day 5. Meryt borrowed grain from the water carrier.", 6, TestName = "lender and borrower swapped")]
        [TestCase("Day 5. The water carrier borrowed grain from Meryt. Her jar was empty.", 6, TestName = "somebody else's jar")]
        [TestCase("Day 5. Meryt shared his food with the tomb worker.", 5, TestName = "somebody else's food")]
        [TestCase("Day 10. Meryt was the first to stop work.", 10, TestName = "not the first")]
        [TestCase("Day 1. Meryt learned the first word, 'hungry', from the stranger.", 2, TestName = "not the first word")]
        [TestCase("Day 11. The gardener was the last to stop work.", 12, TestName = "not the last")]
        [TestCase("Day 8. The tomb worker joined the others.", 9, TestName = "nobody to join")]
        [TestCase("Day 10. Meryt joined the gardener.", 10, 12, TestName = "joined somebody who came later")]
        [TestCase("Day 8. The tomb worker did not put down his tools.", 9, TestName = "denied")]
        [TestCase("Day 8. The angry tomb worker put down his tools.", 9, TestName = "invented feeling")]
        [TestCase("Day 5. Meryt pitied the tomb worker and shared her food with him.", 5, TestName = "invented thought")]
        [TestCase("Day 8. The tomb worker put down his tools because Meryt asked.", 9, TestName = "invented reason")]
        [TestCase("Day 8. The tomb worker put down his tools and the scribe.", 9, TestName = "somebody left over")]
        [TestCase("Day 2. The grain was late.", 3, TestName = "late before it was late")]
        [TestCase("Day 1. It is written.", 1, TestName = "tells nothing")]
        [TestCase("", 1, TestName = "empty")]
        [TestCase("Day 5. Meryt shared her food with the tomb worker and the gardener.", 5, TestName = "one receiver too many")]
        [TestCase("Day 5. Meryt and the gardener shared their food with the tomb worker.", 5, TestName = "one giver too many")]
        [TestCase("Day 8. The tomb worker put down his tools and the gardener worked.", 9, TestName = "a second deed without proof")]
        [TestCase("Day 6. The gardener complained. Day 8. He put down his tools.", 7, 9, TestName = "he is somebody else")]
        [TestCase("Day 8. He put down his tools.", 9, TestName = "he is nobody")]
        [TestCase("Day 12. Meryt now stopped work.", 10, TestName = "told too late with now")]
        [TestCase("Day 6. The gardener complained, then the tomb worker worked.", 7, 8, TestName = "an order nobody knows")]
        [TestCase("Day 8. The tomb worker stopped work, then the grain did not come.", 9, TestName = "cause and effect swapped")]
        [TestCase("Day 4. The grain did not come because the tomb worker stopped work.", 4, 9, TestName = "invented cause of the late wages")]
        [TestCase("Day 5. The water carrier borrowed grain from Meryt because the grain was two days late.", 6, TestName = "another reason than the event gives")]
        [TestCase("Day 5. Meryt gave the word 'water' to the tomb worker.", 5, TestName = "a word instead of food")]
        [TestCase("Day 1. Meryt learned the word 'water' from the stranger and Amennakht.", 1, TestName = "one teacher too many")]
        [TestCase("Day 5. The tomb worker shared Meryt's food with the gardener.", 5, TestName = "somebody else gave it away")]
        [TestCase("Day 10. Meryt stopped work. She was the first.", 10, TestName = "first without a deed")]
        [TestCase("Day 8. The grain was not late. The tomb worker stopped work.", 9, TestName = "late wages denied")]
        [TestCase("Day 8. The famine came and the tomb worker stopped work.", 9, TestName = "famine")]
        [TestCase("Day 8. The tomb worker began a revolution.", 9, TestName = "revolution")]
        [TestCase("Day 8. The king was killed.", 9, TestName = "king killed")]
        [TestCase("Day 8. The tomb worker carved the Rosetta Stone.", 9, TestName = "Rosetta Stone")]
        public void ALieIsRejected(string line, params int[] events)
        {
            var verdict = Check(line, events);
            Assert.That(verdict.Passed, Is.False);
            Assert.That(verdict.Events, Is.Empty);
            TestContext.WriteLine(verdict.Reason);
        }

        [TestCase("يوم 8: الجنايني ساب شغله.", 9)]
        [TestCase("يوم 9: عامل المقابر ساب شغله.", 9)]
        [TestCase("يوم 8: عامل المقابر اشتكى.", 9)]
        [TestCase("يوم 8: عامل المقابر ساب شغله. القمح متأخر 6 أيام.", 9)]
        [TestCase("يوم 1: ميريت اتعلمت كلمة «عيش» من الغريب.", 1)]
        [TestCase("يوم 2: أمون نخت علّم ميريت كلمة «مية».", 3)]
        [TestCase("يوم 10: ميريت والسقا سابوا شغلهم. بقوا 4 من 5 سايبين الشغل.", 9, 10, 11)]
        [TestCase("يوم 8: عامل المقابر الزعلان ساب شغله.", 9)]
        [TestCase("يوم 8: عامل المقابر ساب شغله عشان المجاعة.", 9)]
        [TestCase("يوم 8: عامل المقابر عمل ثورة.", 9)]
        public void ALieInArabicIsRejected(string line, params int[] events)
        {
            var verdict = CheckArabic(line, events);
            Assert.That(verdict.Passed, Is.False);
            TestContext.WriteLine(verdict.Reason);
        }

        [TestCase("في يوم ٨ عامل المقابر حط أدواته. القمح اتأخر خمس أيام.", 9)]
        [TestCase("يوم 10: ميريت والسقا سابوا الشغل، وبقوا تلاتة من خمسة سايبين الشغل.", 9, 10, 11)]
        [TestCase("يوم 5: السقا استلف قمح من ميريت.", 6)]
        [TestCase("يوم 2: ميريت علّمت أمون نخت كلمة «مية».", 3)]
        [TestCase("يوم 2: ميريت علّمت أمنخت كلمة «مية».", 3)]
        public void ATrueLineInArabicPasses(string line, params int[] events) => Assert.That(CheckArabic(line, events).Reason, Is.Null);

        /// <summary>Every template line with one detail changed, in 40 real games. Not one may pass.</summary>
        [Test]
        public void ChangingAnyDetailIsCaught()
        {
            int tried = 0;
            foreach (var request in RealGames(40))
            {
                var maat = new MaatVerifier(request);
                foreach (var item in request.Events)
                {
                    var truth = ScribeFallback.Tell(request, new[] { item });
                    foreach (var lie in Lies(request, item))
                    {
                        var told = ScribeFallback.Tell(new ScribeRequest(Names, request.Events.Select(other => other == item ? lie : other)), new[] { lie });
                        if (told.English == truth.English)
                            continue;
                        tried++;
                        Assert.That(maat.CheckEnglish(told.English, truth.Events).Passed, Is.False, $"{truth.English} -> {told.English}");
                        Assert.That(maat.CheckArabic(told.Arabic, truth.Events).Passed, Is.False, $"{truth.Arabic} -> {told.Arabic}");
                    }
                }
            }
            Assert.That(tried, Is.GreaterThan(5000));
            TestContext.WriteLine($"{tried} changed lines, all rejected in both languages");
        }

        private static IEnumerable<ScribeEvent> Lies(ScribeRequest request, ScribeEvent item)
        {
            ScribeEvent With(int? day = null, string who = null, string action = null, string target = null, string word = null) =>
                new ScribeEvent(item.Id, day ?? item.Day, who ?? item.Who, action ?? item.Action, target ?? item.Target, word ?? item.Word, item.Reason);
            yield return With(day: item.Day + 1);
            yield return With(day: item.Day + 10);
            foreach (string name in Names.Keys.Where(name => name != item.Who && name != item.Target && item.Who != "village"))
            {
                yield return With(who: name);
                if (item.Target != null)
                    yield return With(target: name);
            }
            foreach (string word in ScribeFallback.ArabicWords.Keys.Where(word => item.Word != null && word != item.Word))
                yield return With(word: word);
            if (item.Target == null && item.Who != "village")
                foreach (string action in new[] { "works", "complains", "joins_strike" }.Where(action => action != item.Action))
                    yield return With(action: action);
        }

        // ---- The model's answer ----

        private static string Answer(params (string english, string arabic, string[] events)[] lines)
        {
            var text = new JsonText().Open('{').Name("lines").Open('[');
            foreach (var (english, arabic, events) in lines)
            {
                text.Open('{').Name("events").Open('[');
                foreach (string id in events)
                    text.Value(id);
                text.Close(']').Name("english").Value(english).Name("arabic").Value(arabic).Close('}');
            }
            return new JsonText().Open('{').Name("message").Open('{').Name("role").Value("assistant").Name("content")
                .Value(text.Close(']').Close('}').ToString()).Close('}').Name("done").Value(true).Close('}').ToString();
        }

        private static readonly (string, string, string[])[] GoodLines =
        {
            ("Day 1. The stranger taught Meryt the word \"water\".", "يوم 1: الغريب علّم ميريت كلمة «مية».", new[] { "e1" }),
            ("Day 2. The word \"water\" passed from Meryt to Amennakht.", "يوم 2: أمون نخت اتعلم كلمة «مية» من ميريت.", new[] { "e3" }),
            ("Day 4. No grain came.", "يوم 4: القمح ماوصلش.", new[] { "e4" }),
            ("Day 5. Meryt gave food to the tomb worker.", "يوم 5: ميريت قسمت أكلها مع عامل المقابر.", new[] { "e5" }),
            ("Day 8. The tomb worker put down his tools. The grain was five days late.", "يوم 8: عامل المقابر ساب شغله.", new[] { "e9" }),
            ("Day 10. Meryt and the water carrier stopped work. Three of the five had stopped work.",
                "يوم 10: ميريت والسقا سابوا شغلهم. بقوا 3 من 5 سايبين الشغل.", new[] { "e9", "e10", "e11" })
        };

        [Test]
        public async Task GoodLinesOfTheModelAreUsed()
        {
            using var server = new FakeOllama(200, Answer(GoodLines));
            var record = await Writer(server).Write(Game);
            Assert.That(record.Problem, Is.Null);
            Assert.That((record.Accepted, record.Replaced), Is.EqualTo((6, 0)), string.Join("\n", record.Lines.Select(line => line.Rejected)));
            Assert.That(record.Lines.All(line => line.ArabicBy == ScribeAuthor.Model));
            Assert.That(record.Lines[2].English, Is.EqualTo("Day 4. No grain came."));
            var sent = JsonValue.Parse(server.Received);
            Assert.That(sent["stream"].AsBool(), Is.False);
            Assert.That(sent["format"]["required"].Items, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task OnlyTheWrongLinesAreReplaced()
        {
            var lines = GoodLines.ToArray();
            lines[1] = ("Day 2. Amennakht taught Meryt the word \"water\".", lines[1].Item2, lines[1].Item3);
            lines[3] = (lines[3].Item1, "يوم 5: ميريت حزينة.", lines[3].Item3);
            lines[4] = ("Day 6. The gardener complained.", lines[4].Item2, new[] { "e7" });
            using var server = new FakeOllama(200, Answer(lines));
            var record = await Writer(server).Write(Game);
            var template = ScribeFallback.Write(Game);
            Assert.That((record.Accepted, record.Replaced), Is.EqualTo((4, 2)));
            Assert.That(record.Lines[1].English, Is.EqualTo(template.Lines[1].English));
            Assert.That(record.Lines[1].RejectedEnglish, Does.Contain("Amennakht taught Meryt"));
            Assert.That(record.Lines[3].EnglishBy, Is.EqualTo(ScribeAuthor.Model));
            Assert.That(record.Lines[3].Arabic, Is.EqualTo(template.Lines[3].Arabic), "only the Arabic was wrong");
            Assert.That(record.Lines[4].Rejected, Does.Contain("another line").Or.Contain("leaves out"), "true, but not what was asked");
            Assert.That(ScribeRecord.Parse(record.ToJson()).ToJson(), Is.EqualTo(record.ToJson()));
        }

        [Test]
        public async Task TooManyOrTooFewLinesStillGiveTheWholeRecord()
        {
            using (var server = new FakeOllama(200, Answer(GoodLines.Concat(GoodLines).ToArray())))
                Assert.That((await Writer(server).Write(Game)).Lines, Has.Count.EqualTo(6));
            using (var server = new FakeOllama(200, Answer(GoodLines.Take(2).ToArray())))
            {
                var record = await Writer(server).Write(Game);
                Assert.That((record.Lines.Count, record.Accepted, record.Replaced), Is.EqualTo((6, 2, 4)));
            }
        }

        [Test]
        public async Task AnExtraLineDoesNotSpoilTheOthers()
        {
            var lines = GoodLines.Take(2).Append(("It is written.", "مكتوب.", new string[0])).Concat(GoodLines.Skip(2)).ToArray();
            using var server = new FakeOllama(200, Answer(lines));
            var record = await Writer(server).Write(Game);
            Assert.That((record.Accepted, record.Replaced), Is.EqualTo((6, 0)));
            Assert.That(record.Lines.Select(line => line.English), Is.EqualTo(GoodLines.Select(line => line.Item1)), "in the order of the story");
        }

        [Test]
        public async Task WarmingUpReallyWritesSomething()
        {
            using var server = new FakeOllama(200, "{}");
            Assert.That(await Writer(server).WarmUp());
            Assert.That(JsonValue.Parse(server.Received)["messages"].Items, Has.Count.EqualTo(2), "loading alone leaves the first answer slow");
        }

        [TestCase(200, "this is not JSON")]
        [TestCase(200, "")]
        [TestCase(200, "{\"message\":{\"content\":\"{\\\"lines\\\":[{\\\"english\\\":\\\"Day 1\"}}")]
        [TestCase(200, "{\"message\":{\"content\":\"[]\"}}")]
        [TestCase(200, "{\"message\":{\"content\":\"{\\\"lines\\\":[{\\\"english\\\":5,\\\"events\\\":[]}]}\"}}")]
        [TestCase(404, "{\"error\":\"model not found\"}")]
        [TestCase(500, "")]
        public async Task ABrokenAnswerGivesTheFallback(int status, string body)
        {
            using var server = new FakeOllama(status, body);
            ShouldBeTheFallback(await Writer(server).Write(Game));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ASlowServerGivesTheFallbackInTime(bool stopsInTheMiddle)
        {
            using var server = new FakeOllama(200, Answer(GoodLines), 8000, stopsInTheMiddle);
            var record = await Writer(server, limit: 0.5).Write(Game);
            ShouldBeTheFallback(record);
            Assert.That(record.Seconds, Is.LessThan(3));
            Assert.That(record.Problem, Does.Contain("Timeout"));
        }

        [Test]
        public async Task AClosedServerGivesTheFallback()
        {
            string address;
            using (var server = new FakeOllama(200, ""))
                address = server.Address;
            var settings = new ScribeSettings { Address = address };
            ShouldBeTheFallback(await new ScribeWriter(settings).Write(Game));
            Assert.That(await new ScribeWriter(settings).WarmUp(), Is.False);
            ShouldBeTheFallback(await new ScribeWriter(new ScribeSettings { Address = "not an address" }).Write(Game));
        }

        [Test]
        public async Task CancellingGivesTheFallbackAtOnce()
        {
            using var server = new FakeOllama(200, Answer(GoodLines), 8000);
            using var cancel = new CancellationTokenSource(200);
            var record = await Writer(server).Write(Game, cancel.Token);
            ShouldBeTheFallback(record);
            Assert.That(record.Problem, Is.EqualTo("cancelled"));
            Assert.That(record.Seconds, Is.LessThan(3));
        }

        private static ScribeWriter Writer(FakeOllama server, double limit = 10) =>
            new ScribeWriter(new ScribeSettings { Address = server.Address, LimitSeconds = limit, ModelWritesArabic = true });

        private static void ShouldBeTheFallback(ScribeRecord record)
        {
            Assert.That(record.Problem, Is.Not.Null);
            Assert.That(record.Accepted, Is.Zero);
            Assert.That(record.Lines.Select(line => line.English), Is.EqualTo(ScribeFallback.Write(Game).Lines.Select(line => line.English)));
        }

        /// <summary>Answers like Ollama would, or badly, or slowly. A plain socket, so it needs no rights on Windows.</summary>
        private sealed class FakeOllama : IDisposable
        {
            private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            private readonly CancellationTokenSource stop = new CancellationTokenSource();

            public string Address { get; }
            public string Received { get; private set; }

            public FakeOllama(int status, string body, int delay = 0, bool stopsInTheMiddle = false)
            {
                listener.Start();
                Address = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;
                _ = Task.Run(async () =>
                {
                    try
                    {
                        using var client = await listener.AcceptTcpClientAsync();
                        var stream = client.GetStream();
                        Received = await ReadBody(stream);
                        byte[] bytes = Encoding.UTF8.GetBytes(body);
                        byte[] head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status} X\r\nContent-Type: application/json\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
                        int first = stopsInTheMiddle ? bytes.Length / 2 : 0;
                        if (stopsInTheMiddle)
                        {
                            await stream.WriteAsync(head, 0, head.Length);
                            await stream.WriteAsync(bytes, 0, first);
                        }
                        await Task.Delay(delay, stop.Token);
                        if (!stopsInTheMiddle)
                            await stream.WriteAsync(head, 0, head.Length);
                        await stream.WriteAsync(bytes, first, bytes.Length - first);
                    }
                    catch (Exception)
                    {
                        // The test is over, or the caller hung up. Both are fine.
                    }
                });
            }

            private static async Task<string> ReadBody(Stream stream)
            {
                var received = new List<byte>();
                var buffer = new byte[8192];
                while (true)
                {
                    int count = await stream.ReadAsync(buffer, 0, buffer.Length);
                    received.AddRange(buffer.Take(count));
                    string text = Encoding.UTF8.GetString(received.ToArray());
                    int end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                    if (count == 0)
                        return "";
                    if (end < 0)
                        continue;
                    string length = text.Substring(0, end).Split('\n').First(line => line.StartsWith("Content-Length", StringComparison.OrdinalIgnoreCase));
                    string body = text.Substring(end + 4);
                    if (Encoding.UTF8.GetByteCount(body) >= int.Parse(length.Split(':')[1]))
                        return body;
                }
            }

            public void Dispose()
            {
                stop.Cancel();
                listener.Stop();
            }
        }
    }
}
