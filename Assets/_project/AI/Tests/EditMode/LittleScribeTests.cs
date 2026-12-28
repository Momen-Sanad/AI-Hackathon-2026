using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    /// <summary>Our own small language model, as the game uses it.</summary>
    public sealed class LittleScribeTests
    {
        private static LittleScribe Load() => LittleScribe.Parse(File.ReadAllBytes(Path.Combine(TestData.ProjectFolder,
            "Assets", "_project", "AI", "Data", "Resources", "ThothAI", "little_scribe.bytes")));

        [Test]
        public async Task ItWritesAtLeastAsManyTrueLinesAsTheLargeModel()
        {
            var writer = new ScribeWriter(Load());
            int lines = 0, accepted = 0;
            foreach (var game in ScribeTests.RealGames(20))
            {
                var record = await writer.Write(game);
                Assert.That(record.Problem, Is.Null);
                lines += record.Lines.Count;
                accepted += record.Accepted;
            }
            TestContext.WriteLine($"{accepted} of {lines} lines passed Ma'at");
            // qwen3.5:4b wrote 111 of 120.
            Assert.That((double)accepted / lines, Is.GreaterThanOrEqualTo(111.0 / 120));
        }

        [Test]
        public async Task TheSameGameGetsTheSameRecord()
        {
            var game = ScribeTests.RealGames(1).First();
            var first = await new ScribeWriter(Load()).Write(game);
            var second = await new ScribeWriter(Load()).Write(game);
            Assert.That(second.Lines.Select(line => line.English), Is.EqualTo(first.Lines.Select(line => line.English)));
        }

        /// <summary>A browser has no other threads.</summary>
        [Test]
        public async Task WithoutThreadsItWritesTheSame()
        {
            var game = ScribeTests.RealGames(1).First();
            var other = await new ScribeWriter(Load()).Write(game);
            var record = await new ScribeWriter(Load(), false).Write(game);
            Assert.That(record.Problem, Is.Null);
            Assert.That(record.Lines.Select(line => line.English), Is.EqualTo(other.Lines.Select(line => line.English)));
        }

        [Test]
        public void NotesItCannotReadGiveNoLine()
        {
            Assert.That(Load().Write("Day 3\n- a camel came\n", 0.3, new Random(1)), Is.Null);
        }

        [Test]
        public async Task CancellingGivesTheTemplates()
        {
            var record = await new ScribeWriter(Load()).Write(ScribeTests.RealGames(1).First(), new CancellationToken(true));
            Assert.That(record.Accepted, Is.Zero);
            Assert.That(record.Lines, Is.Not.Empty);
        }

        [Test]
        public void ABrokenFileSaysSo()
        {
            Assert.That(() => LittleScribe.Parse(new byte[] { 1, 2, 3 }), Throws.TypeOf<AIDataException>());
            Assert.That(() => LittleScribe.Parse(new byte[0]), Throws.TypeOf<AIDataException>());
        }
    }
}
