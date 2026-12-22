using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>What the learned villager would have done in the place of ours, on one day.</summary>
    public sealed class LearnedChoice
    {
        public string Villager { get; internal set; }
        public int Day { get; internal set; }
        /// <summary>What our villager chose.</summary>
        public AgentAction Ours { get; internal set; }
        /// <summary>Null when this situation never came up in training.</summary>
        public AgentAction? Learned { get; internal set; }
        public bool Differs => Learned is { } learned && learned != Ours;
    }

    /// <summary>
    /// Asks the learned villagers what they would do, with the same numbers and the same possible actions as ours. It is
    /// asked in the middle of a day, between the meal and the decision, because that is what a villager decides with.
    /// </summary>
    public sealed class LearnedNeighbours
    {
        private readonly LearnedPolicy policy;
        private readonly Dictionary<string, LearnedChoice> last = new Dictionary<string, LearnedChoice>(StringComparer.Ordinal);

        /// <summary>True when the learned villagers decide. In the story they never do.</summary>
        public bool Decide { get; set; }

        public LearnedNeighbours(LearnedPolicy policy) => this.policy = policy;

        public LearnedChoice Of(string villager) => last.TryGetValue(villager, out var choice) ? choice : null;

        public void Reset() => last.Clear();

        /// <param name="options">What our villager weighed up, best first.</param>
        /// <returns>The place in the list of what the villager does.</returns>
        internal int Look(VillageSociety village, Agent agent, IReadOnlyList<ActionOption> options)
        {
            var learned = policy.Choose(agent.Id, agent.Hunger, agent.Food, village.DaysLate, village.ShareJoined(agent),
                agent.OnStrike, options.Select(option => option.Action).Distinct());
            last[agent.Id] = new LearnedChoice { Villager = agent.Id, Day = village.Day, Ours = options[0].Action, Learned = learned };
            if (!Decide || learned == null)
                return 0;
            // With whom is still their own weighing: the table only knows the kind of action.
            for (int i = 0; i < options.Count; i++)
                if (options[i].Action == learned)
                    return i;
            return 0;
        }
    }
}
