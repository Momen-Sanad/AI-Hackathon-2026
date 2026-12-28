using System;

namespace Thoth.AI
{
    /// <summary>
    /// How much the screen helps the player. In Adaptive it follows the player's answers, and what a villager's
    /// <see cref="PlayerModel"/> says about the word: help goes away only when that villager believes that the player knows
    /// it. It is a rule and not a trained model, and it never touches what a villager knows.
    /// </summary>
    public sealed class PlayerHelp
    {
        /// <summary>0: only the map. 1: what villagers think, too. 2: the waypoint, too. 3: the footprints and the hints, too.</summary>
        public const int Least = 0, Usual = 2, Most = 3;

        private readonly DifficultyTuning tuning;
        private readonly double knows;
        private int mistakes, successes;

        public Difficulty Difficulty { get; private set; }
        public int Level { get; private set; }
        /// <summary>1 when the last change brought more help, -1 for less, 0 when nothing has changed yet.</summary>
        public int LastChange { get; private set; }

        public bool ShowsWaypoint => Level >= 2;
        public bool ShowsMinds => Level >= 1;
        public bool ShowsFootprints => Level >= 3;
        public bool ShowsHints => Level >= 3;

        /// <summary>More help is 1, less is -1.</summary>
        public event Action<int> Changed;

        /// <param name="knows">From here on a villager believes that the player knows a word.</param>
        public PlayerHelp(DifficultyTuning tuning, double knows, Difficulty difficulty)
        {
            this.tuning = tuning;
            this.knows = knows;
            Choose(difficulty);
        }

        public void Choose(Difficulty difficulty)
        {
            Difficulty = difficulty;
            Level = tuning[difficulty].Help;
            mistakes = successes = LastChange = 0;
        }

        internal void Write(JsonText json) =>
            json.Open('[').Value(Level).Value(mistakes).Value(successes).Close(']');

        /// <summary>After <see cref="Choose"/>.</summary>
        internal void Read(JsonValue json)
        {
            Level = Math.Max(Least, Math.Min(Most, json.Items[0].AsInt()));
            mistakes = json.Items[1].AsInt();
            successes = json.Items[2].AsInt();
        }

        /// <summary>The player misread a sign, or could not make theirs clear.</summary>
        public void Mistake()
        {
            successes = 0;
            if (++mistakes >= tuning.MistakesForMore)
                Move(1);
        }

        /// <param name="belief">How sure the villager was, before this answer, that the player knows the word.</param>
        /// <param name="atFirstTry">Only these count. A right answer after a mistake still ends the row of mistakes.</param>
        public void Success(double belief, bool atFirstTry)
        {
            mistakes = 0;
            if (!atFirstTry)
            {
                successes = 0;
                return;
            }
            successes++;
            if (successes >= tuning.SuccessesForLess && belief >= knows)
                Move(-1);
        }

        private void Move(int by)
        {
            mistakes = successes = 0;
            // What villagers think always stays in Adaptive, because it shows why something was not understood.
            int next = Math.Max(Least + 1, Math.Min(Most, Level + by));
            if (Difficulty != Difficulty.Adaptive || next == Level)
                return;
            Level = next;
            LastChange = by;
            Changed?.Invoke(by);
        }
    }
}
