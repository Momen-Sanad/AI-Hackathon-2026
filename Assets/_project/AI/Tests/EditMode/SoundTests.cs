using System;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class SoundTests
    {
        [Test]
        public void EveryChapterHasItsLoop()
        {
            var loops = ((Chapter[])Enum.GetValues(typeof(Chapter))).Select(chapter => StoryScore.LoopFor(chapter, false));
            Assert.That(loops, Is.EqualTo(new[]
            {
                "0_title", "1_arrival", "2_first_words", "2_first_words", "3_the_scribe", "4_empty_bowl", "5_hunger", "7_the_stone"
            }));
            Assert.That(StoryScore.LoopFor(Chapter.WeAreHungry, true), Is.EqualTo("6_we_are_hungry"));
            Assert.That(StoryScore.LoopFor(Chapter.Stone, true), Is.EqualTo("7_the_stone"));
        }

        [Test]
        public void TroubleGrowsAsTheBalanceFalls()
        {
            Assert.That(StoryScore.Trouble(Chapter.Scribe, 0), Is.Zero);
            Assert.That(StoryScore.Trouble(Chapter.EmptyBowl, 1), Is.EqualTo(0.25).Within(1e-9));
            Assert.That(StoryScore.Trouble(Chapter.WeAreHungry, 0.5), Is.EqualTo(0.7).Within(1e-9));
            Assert.That(StoryScore.Trouble(Chapter.WeAreHungry, 0), Is.EqualTo(1));
        }

        [Test]
        public void TheMusicGrowsDullUntilTheStrike()
        {
            Assert.That(StoryScore.Cutoff(0, 22000, 5000), Is.EqualTo(22000).Within(1e-6));
            Assert.That(StoryScore.Cutoff(1, 22000, 5000), Is.EqualTo(5000).Within(1e-6));
            Assert.That(StoryScore.IsMuffled(Chapter.EmptyBowl, false) && StoryScore.IsMuffled(Chapter.WeAreHungry, false));
            Assert.That(StoryScore.IsMuffled(Chapter.WeAreHungry, true) || StoryScore.IsMuffled(Chapter.EmptyBowl, true)
                || StoryScore.IsMuffled(Chapter.Scribe, false) || StoryScore.IsMuffled(Chapter.Stone, false), Is.False);
        }

        [Test]
        public void BothLayersKeepTheSamePower()
        {
            var fade = new CrossFade();
            var random = new Random(3);
            for (int i = 0; i < 2000; i++)
            {
                var before = new[] { fade.Gain(0), fade.Gain(1) };
                if (random.Next(30) == 0)
                {
                    int quiet = fade.Change();
                    Assert.That(fade.Gain(quiet), Is.LessThanOrEqualTo(fade.Gain(1 - quiet) + 1e-9), "the quieter layer gets the new music");
                    Assert.That(new[] { fade.Gain(0), fade.Gain(1) }, Is.EqualTo(before).Within(1e-9), "a change never jumps");
                }
                fade.Step(random.NextDouble() * 0.05);
                Assert.That(fade.Gain(0) * fade.Gain(0) + fade.Gain(1) * fade.Gain(1), Is.EqualTo(1).Within(1e-9));
            }
            fade.Step(1);
            Assert.That(fade.Gain(fade.Now), Is.EqualTo(1).Within(1e-9));
        }

        [Test]
        public void TheVolumesComeFromTheTuning()
        {
            var sound = Tuning.Parse(TestData.Read("tuning.json")).Sound;
            Assert.That(sound.Enabled);
            Assert.That(sound.Music, Is.EqualTo(0.45f));
            Assert.That(sound.Effects, Is.EqualTo(0.6f));
            Assert.That(sound.Ducked, Is.EqualTo(0.6f));
        }
    }
}
