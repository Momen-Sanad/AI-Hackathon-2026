using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>One question that is asked before the story and again after it.</summary>
    public sealed class LearningQuestion
    {
        public string Id { get; }
        public StoryText Text { get; }
        public IReadOnlyList<(string Id, StoryText Text)> Answers { get; }
        public string Right { get; }

        internal LearningQuestion(JsonValue json)
        {
            Id = json["id"].AsString();
            Text = StoryText.Parse(json);
            Answers = json["answers"].Items.Select(item => (item["id"].AsString(), StoryText.Parse(item))).ToList();
            Right = json["right"].AsString();
            if (Answers.Count(answer => answer.Id == Right) != 1)
                throw new FormatException($"The question \"{Id}\" needs exactly one right answer.");
        }

        public static IReadOnlyList<LearningQuestion> Parse(string json) => JsonValue.Parse(json)["questions"].Items.Select(item => new LearningQuestion(item)).ToList();
    }

    /// <summary>One moment that the presenter's page starts, and what was prepared for it.</summary>
    public sealed class PresenterMoment
    {
        public string Id { get; }
        public StoryText Name { get; }
        public StoryText Prepared { get; }

        private PresenterMoment(JsonValue json) => (Id, Name, Prepared) = (json["id"].AsString(), StoryText.Parse(json), StoryText.Parse(json["prepared"]));

        public static IReadOnlyList<PresenterMoment> ParseFile(string json) => JsonValue.Parse(json)["moments"].Items.Select(item => new PresenterMoment(item)).ToList();
    }

    /// <summary>
    /// What players answered. The file has only answers and times: no names, nothing about the computer, and nothing leaves it.
    /// Totals count only players who answered before and after, because anything else would compare different people.
    /// </summary>
    public sealed class LearningResults
    {
        public const string TimeFormat = "yyyy-MM-dd HH:mm:ss";
        private readonly IReadOnlyList<LearningQuestion> questions;
        private readonly Dictionary<string, (string[] before, string[] after)> players = new Dictionary<string, (string[], string[])>();

        public LearningResults(IReadOnlyList<LearningQuestion> questions, IEnumerable<string> lines)
        {
            this.questions = questions;
            foreach (string line in lines)
            {
                var parts = line.Trim().Split(',');
                // The head, and lines that somebody changed by hand.
                if (parts.Length != questions.Count + 2 || parts[1] != "before" && parts[1] != "after")
                    continue;
                players.TryGetValue(parts[0], out var player);
                var answers = parts.Skip(2).ToArray();
                players[parts[0]] = parts[1] == "before" ? (answers, player.after) : (player.before, answers);
            }
        }

        public static string Head(IReadOnlyList<LearningQuestion> questions) => "started,when," + string.Join(",", questions.Select(question => question.Id));

        /// <param name="started">When this player began. It is the only thing that joins their two lines.</param>
        public static string Line(DateTime started, bool isAfter, IEnumerable<string> answers) =>
            started.ToString(TimeFormat, CultureInfo.InvariantCulture) + (isAfter ? ",after," : ",before,") + string.Join(",", answers);

        /// <summary>Players who answered both times.</summary>
        public int Players => Pairs.Count();
        /// <summary>Players who answered only one time. They are in the file, but not in the totals.</summary>
        public int Unfinished => players.Count - Players;
        private IEnumerable<(string[] before, string[] after)> Pairs => players.Values.Where(player => player.before != null && player.after != null);

        public (int Before, int After) RightAnswers(LearningQuestion question)
        {
            int at = questions.ToList().IndexOf(question);
            return (Pairs.Count(player => player.before[at] == question.Right), Pairs.Count(player => player.after[at] == question.Right));
        }
    }
}
