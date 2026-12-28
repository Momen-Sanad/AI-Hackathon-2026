using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    /// <summary>The learning check: only answers and times in the file, and totals only of people who answered both times.</summary>
    public sealed class LearningCheckTests
    {
        private static readonly System.Collections.Generic.IReadOnlyList<LearningQuestion> Questions = LearningQuestion.Parse(TestData.Read("learning.json"));
        private static readonly DateTime Ten = new DateTime(2026, 12, 28, 10, 0, 0);

        [Test]
        public void TheThreeQuestionsHaveOneRightAnswerAndAWayToSayNo()
        {
            Assert.That(Questions.Select(question => question.Id), Is.EqualTo(new[] { "paid", "stopped", "maat" }));
            foreach (var question in Questions)
            {
                Assert.That(question.Answers.Select(answer => answer.Id), Has.Exactly(1).EqualTo(question.Right));
                Assert.That(question.Answers.Last().Id, Is.EqualTo("unknown"));
                Assert.That(question.Answers.Select(answer => answer.Id), Is.Unique);
            }
            // The right one is not always in the same place.
            Assert.That(Questions.Select(question => question.Answers.ToList().FindIndex(answer => answer.Id == question.Right)).Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void TheFileHasOnlyAnswersAndTimes()
        {
            Assert.That(LearningResults.Head(Questions), Is.EqualTo("started,when,paid,stopped,maat"));
            Assert.That(LearningResults.Line(Ten, false, new[] { "coins", "unknown", "truth" }), Is.EqualTo("2026-12-28 10:00:00,before,coins,unknown,truth"));
        }

        [Test]
        public void NoAnswersGiveNoTotals()
        {
            var results = new LearningResults(Questions, new string[0]);
            Assert.That((results.Players, results.Unfinished), Is.EqualTo((0, 0)));
            Assert.That(results.RightAnswers(Questions[0]), Is.EqualTo((0, 0)));
        }

        [Test]
        public void OnlyPlayersWhoAnsweredBothTimesCount()
        {
            var results = new LearningResults(Questions, new[]
            {
                LearningResults.Head(Questions),
                LearningResults.Line(Ten, false, new[] { "coins", "unknown", "truth" }),
                LearningResults.Line(Ten, true, new[] { "grain", "late", "truth" }),
                LearningResults.Line(Ten.AddHours(1), false, new[] { "grain", "late", "truth" }),
                LearningResults.Line(Ten.AddHours(2), false, new[] { "grain", "war", "bread" }),
                LearningResults.Line(Ten.AddHours(2), true, new[] { "grain", "late", "bread" }),
                "a line that somebody wrote by hand", ""
            });
            Assert.That((results.Players, results.Unfinished), Is.EqualTo((2, 1)));
            Assert.That(results.RightAnswers(Questions[0]), Is.EqualTo((1, 2)));
            Assert.That(results.RightAnswers(Questions[1]), Is.EqualTo((0, 2)));
            Assert.That(results.RightAnswers(Questions[2]), Is.EqualTo((1, 1)));
        }

        [Test]
        public void EveryMomentOfThePresenterSaysWhatWasPrepared()
        {
            var moments = PresenterMoment.ParseFile(TestData.Read("presenter.json"));
            Assert.That(moments.Select(item => item.Id), Is.EqualTo(new[] { "firstWord", "spreading", "quarrel", "firstStriker", "fullStrike", "official", "museum" }));
        }
    }
}
