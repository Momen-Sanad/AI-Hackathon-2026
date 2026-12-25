using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// What the player can say to the official, and with it the ending of the story. Each answer gives something and costs
    /// something: Names is the truth with the names of those who stopped work, and Truth is the truth without them.
    /// </summary>
    public enum Answer { Names, Truth, Lie, Silence }

    /// <summary>
    /// How reliable each villager thinks the player is, as a Beta distribution. Every true word counts for the player,
    /// silence counts against them, and giving somebody away counts three times. It drives the scene with the official and the
    /// ending. It does not change what the villagers learn, and not the strike either.
    /// </summary>
    public sealed class TrustModel
    {
        public const double Start = 2, KeptWord = 1, Silence = 1, GivenAway = 3;
        /// <summary>A lie that protects people is a kindness, but it also says that they were never hungry.</summary>
        public const double Protected = 1, Denied = 2;

        private readonly Dictionary<string, (double alpha, double beta)> belief;

        public IReadOnlyList<string> Villagers { get; }

        public TrustModel(IEnumerable<string> villagers)
        {
            Villagers = villagers.ToList();
            belief = Villagers.ToDictionary(id => id, _ => (Start, Start));
        }

        /// <summary>
        /// What this game has shown so far: every word the player taught counts for the villager who learned it, and every
        /// true line in the journal for the villager it is about. A wrong answer in the journal is a mistake and not a lie,
        /// so it costs nothing. What the presenter skipped does not count.
        /// </summary>
        public static TrustModel From(StoryLog log, IEnumerable<string> villagers)
        {
            var trust = new TrustModel(villagers);
            foreach (var item in log.Events)
                if (!item.IsSkipped && (item.Kind == StoryEventKind.Taught || item.IsConfirmed) && trust.belief.ContainsKey(item.Who))
                    trust.Add(item.Who, KeptWord, 0);
            return trust;
        }

        /// <summary>The expected reliability, from 0 to 1.</summary>
        public double Trust(string villager) => belief[villager].alpha / (belief[villager].alpha + belief[villager].beta);

        /// <summary>Everybody hears what the player tells the official.</summary>
        /// <param name="named">Those whose names the player gives away with <see cref="Answer.Names"/>.</param>
        public void Hear(Answer answer, IEnumerable<string> named = null)
        {
            var list = (named ?? Villagers).ToList();
            foreach (string villager in Villagers)
                Add(villager, answer == Answer.Truth ? KeptWord : answer == Answer.Lie ? Protected : 0,
                    answer == Answer.Silence ? Silence : answer == Answer.Lie ? Denied
                    : answer == Answer.Names ? list.Contains(villager) ? GivenAway : Silence : 0);
        }

        private void Add(string villager, double alpha, double beta) =>
            belief[villager] = (belief[villager].alpha + alpha, belief[villager].beta + beta);
    }
}
