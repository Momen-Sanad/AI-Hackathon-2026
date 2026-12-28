using System;

namespace Thoth.AI
{
    /// <summary>
    /// The clock of the strike chapter. The wages stay late and the days pass; it only decides on which day the clock
    /// stops, so that the player can look. What the villagers do is up to <see cref="VillageSociety"/>.
    /// </summary>
    public sealed class StoryDays
    {
        private const int MaxQuestions = 3;
        /// <summary>After this many days on which nobody joined, the strike is as big as it gets.</summary>
        private const int QuietDays = 4;

        private readonly VillageSociety village;
        private readonly StoryLog log;
        private int questions;
        private int joinedWhenAsked = -1;
        private bool askedInStrike;
        private int quiet;
        private bool wasStrike;

        public StoryDays(VillageSociety village, StoryLog log)
        {
            this.village = village;
            this.log = log;
        }

        /// <summary>True when somebody did something new today, or when it is over.</summary>
        public bool ShouldStop { get; private set; }

        /// <summary>A strike that nobody else joins.</summary>
        public bool IsOver => village.IsStrike && (village.Joined == village.Agents.Count || quiet >= QuietDays);

        /// <summary>The journal asks on the first day with news, when the first one joins, and when it has become a strike.</summary>
        public bool ShouldAsk => questions < MaxQuestions && ShouldStop
            && (joinedWhenAsked < 0 || joinedWhenAsked == 0 && village.Joined > 0 || village.IsStrike && !askedInStrike);

        public void NextDay()
        {
            var report = village.NextDay(false);
            bool isNew = log.DayPassed(report, village.Agents);
            quiet = report.Joined.Count > 0 ? 0 : quiet + 1;
            // Once it is a strike, the days run on until the last one has decided.
            ShouldStop = IsOver || !wasStrike && isNew;
            wasStrike = village.IsStrike;
            if (IsOver)
                log.Strike(village);
        }

        internal void Write(JsonText json) => json.Open('{').Name("questions").Value(questions).Name("joinedWhenAsked").Value(joinedWhenAsked)
            .Name("askedInStrike").Value(askedInStrike).Name("quiet").Value(quiet).Name("wasStrike").Value(wasStrike)
            .Name("shouldStop").Value(ShouldStop).Close('}');

        internal void Read(JsonValue json)
        {
            questions = json["questions"].AsInt();
            joinedWhenAsked = json["joinedWhenAsked"].AsInt();
            askedInStrike = json["askedInStrike"].AsBool();
            quiet = json["quiet"].AsInt();
            wasStrike = json["wasStrike"].AsBool();
            ShouldStop = json["shouldStop"].AsBool();
        }

        public JournalQuestion Ask(Random random)
        {
            questions++;
            joinedWhenAsked = village.Joined;
            askedInStrike |= village.IsStrike;
            return JournalQuestion.Ask(log, random);
        }
    }
}
