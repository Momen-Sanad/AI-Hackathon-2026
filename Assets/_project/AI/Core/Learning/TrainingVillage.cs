using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// The one rule that VillageSociety does not have, and it is OUR ASSUMPTION: once enough of the village (strikeShare)
    /// has been on strike for a few days, the late grain is paid, and it comes every day from then on. The workers of
    /// Deir el-Medina did get grain after their protests, but the numbers here are made up for the game.
    /// </summary>
    public sealed class PayRule
    {
        /// <summary>Evenings with enough strikers before the grain comes. 0 or less: it never comes.</summary>
        public int DaysOfStrike = 3;
    }

    /// <summary>How one training game starts.</summary>
    public sealed class VillageStart
    {
        public int Seed;
        /// <summary>The first day without grain.</summary>
        public int LateFrom = 4;
        /// <summary>True when Meryt and Amennakht know "hungry" and "many", because the player taught them.</summary>
        public bool WordsTaught = true;
        /// <summary>How much the grain in each house may differ from villagers.json, in days, up or down.</summary>
        public double FoodSpread;

        /// <summary>A different, repeatable game for every seed.</summary>
        public static VillageStart From(int seed)
        {
            var random = new Random(seed);
            return new VillageStart { Seed = seed, LateFrom = 3 + random.Next(3), WordsTaught = random.NextDouble() < 0.75, FoodSpread = 1 };
        }
    }

    /// <summary>An action a villager can choose today, with the hand-written utility and today's luck.</summary>
    public readonly struct VillageOption
    {
        public readonly AgentAction Action;
        /// <summary>The place of the neighbour in the list, or -1.</summary>
        public readonly int Target;
        public readonly double Utility;

        internal VillageOption(AgentAction action, int target, double utility)
        {
            Action = action;
            Target = target;
            Utility = utility;
        }
    }

    /// <summary>Picks one of the options of a villager.</summary>
    public interface IVillagePolicy
    {
        VillageOption Choose(TrainingVillage village, int villager, IReadOnlyList<VillageOption> options);
    }

    /// <summary>The numbers of the game: the best utility wins. The same decisions as VillageSociety.</summary>
    public sealed class HandWrittenPolicy : IVillagePolicy
    {
        public VillageOption Choose(TrainingVillage village, int villager, IReadOnlyList<VillageOption> options)
        {
            var best = options[0];
            foreach (var option in options)
                if (option.Utility > best.Utility)
                    best = option;
            return best;
        }
    }

    /// <summary>Any kind of action that is possible, each equally often.</summary>
    public sealed class RandomPolicy : IVillagePolicy
    {
        private readonly Random random;

        public RandomPolicy(int seed) => random = new Random(seed);

        public VillageOption Choose(TrainingVillage village, int villager, IReadOnlyList<VillageOption> options)
        {
            var actions = options.Select(option => option.Action).Distinct().ToList();
            return TrainingVillage.BestOf(options, actions[random.Next(actions.Count)]);
        }
    }

    /// <summary>
    /// The rules of VillageSociety for food, hunger, sharing, words and trust, without drawing signs, so that thousands of
    /// games take seconds. Who decides is a policy from outside. With <see cref="HandWrittenPolicy"/> and no pay rule it
    /// makes the same decisions as VillageSociety with the same seed; LearningTests checks that.
    /// </summary>
    public sealed class TrainingVillage
    {
        private const int Hungry = 0, Many = 1;

        private readonly SocietyTuning tuning;
        private readonly AgentProfile[] profiles;
        private readonly double[,] trust;
        // How often each villager has to hear a word before they use it themselves. Measured with the real lexicon.
        private readonly int[] hearingsNeeded;
        private readonly int[,] heard;
        private readonly bool[,] complaintsHeard, strikersKnown;
        private readonly double[] hunger, food;
        private readonly bool[] onStrike;
        private readonly int[] joinedOn;
        private Random random;
        private int strikeEvenings;
        private VillageStart start;

        public IReadOnlyList<string> Ids { get; }
        public int Count => profiles.Length;
        public PayRule Pay { get; }
        /// <summary>
        /// True: nobody can strike before their need is great enough and their own Granovetter threshold is reached, as in
        /// the game. False: a villager may strike on any day without grain, and has to learn when it is wise.
        /// </summary>
        public bool KeepsThresholds { get; }
        public int Day { get; private set; }
        public int DaysLate { get; private set; }
        /// <summary>The day the late grain came, or 0.</summary>
        public int PaidOn { get; private set; }
        /// <summary>The first day with enough strikers, or 0.</summary>
        public int StrikeOn { get; private set; }
        public VillageOption[] Chosen { get; }

        public TrainingVillage(Tuning tuning, IReadOnlyList<VillagerProfile> villagers, IReadOnlyList<Concept> concepts,
            PayRule pay = null, bool keepsThresholds = true)
        {
            this.tuning = tuning.Society;
            Pay = pay ?? new PayRule();
            KeepsThresholds = keepsThresholds;
            var living = villagers.Where(villager => villager.Society != null).ToList();
            Ids = living.Select(villager => villager.Id).ToList();
            profiles = living.Select(villager => villager.Society).ToArray();
            int count = profiles.Length;
            trust = new double[count, count];
            for (int from = 0; from < count; from++)
                for (int to = 0; to < count; to++)
                    trust[from, to] = profiles[from].Trust.TryGetValue(Ids[to], out double value) ? value : this.tuning.StrangerTrust;
            hearingsNeeded = living.Select(villager => HearingsNeeded(tuning, villager, concepts)).ToArray();
            heard = new int[count, 2];
            complaintsHeard = new bool[count, count];
            strikersKnown = new bool[count, count];
            hunger = new double[count];
            food = new double[count];
            onStrike = new bool[count];
            joinedOn = new int[count];
            Chosen = new VillageOption[count];
            Start(new VillageStart());
        }

        public double Hunger(int villager) => hunger[villager];
        public double Food(int villager) => food[villager];
        public bool OnStrike(int villager) => onStrike[villager];
        public double Trust(int from, int to) => trust[from, to];
        /// <summary>Whether somebody listens to a neighbour.</summary>
        public bool Talks(int listener, int speaker) => trust[listener, speaker] >= tuning.TalkTrust;
        public int Strikers => onStrike.Count(joined => joined);

        /// <summary>The share of the others this villager knows to be on strike.</summary>
        public double ShareJoined(int villager) => (double)CountRow(strikersKnown, villager) / (Count - 1);

        public void Start(VillageStart from)
        {
            start = from;
            random = new Random(from.Seed);
            Day = DaysLate = PaidOn = StrikeOn = strikeEvenings = 0;
            Array.Clear(heard, 0, heard.Length);
            Array.Clear(complaintsHeard, 0, complaintsHeard.Length);
            Array.Clear(strikersKnown, 0, strikersKnown.Length);
            // Its own random numbers, so that the luck of each day stays the same as in VillageSociety.
            var houses = new Random(unchecked(from.Seed * 7919 + 17));
            for (int i = 0; i < Count; i++)
            {
                hunger[i] = profiles[i].Hunger;
                food[i] = Math.Max(0, profiles[i].Food + from.FoodSpread * (2 * houses.NextDouble() - 1));
                onStrike[i] = false;
                joinedOn[i] = 0;
                Chosen[i] = default;
                if (from.WordsTaught && (Ids[i] == "meryt" || Ids[i] == "amennakht"))
                    heard[i, Hungry] = heard[i, Many] = hearingsNeeded[i];
            }
        }

        /// <summary>One day passes. The order of everything is that of VillageSociety.NextDay.</summary>
        public void NextDay(IVillagePolicy policy)
        {
            Day++;
            if (PaidOn == 0 && Pay.DaysOfStrike > 0 && strikeEvenings >= Pay.DaysOfStrike)
                PaidOn = Day;
            bool grain = Day < start.LateFrom || PaidOn > 0;
            DaysLate = grain ? 0 : DaysLate + 1;
            for (int i = 0; i < Count; i++)
                Eat(i, grain);
            for (int i = 0; i < Count; i++)
                Chosen[i] = policy.Choose(this, i, Options(i));
            for (int i = 0; i < Count; i++)
                Act(i);
            Talk();

            bool strike = Strikers >= tuning.StrikeShare * Count;
            strikeEvenings = strike ? strikeEvenings + 1 : 0;
            if (strike && StrikeOn == 0)
                StrikeOn = Day;
        }

        /// <summary>The best option of one kind of action. For sharing and borrowing the utility chooses the neighbour.</summary>
        internal static VillageOption BestOf(IReadOnlyList<VillageOption> options, AgentAction action)
        {
            VillageOption? best = null;
            foreach (var option in options)
                if (option.Action == action && (best == null || option.Utility > best.Value.Utility))
                    best = option;
            return best ?? throw new ArgumentException($"{action} is not possible today.");
        }

        private double Need(int i) =>
            tuning.HungerWeight * hunger[i] + (1 - tuning.HungerWeight) * (1 - Math.Min(1, food[i] / tuning.FullStore));

        private void Eat(int i, bool grain)
        {
            if (grain)
                food[i] = Math.Min(tuning.FullStore + 1, food[i] + tuning.Ration);
            double eaten = Math.Min(1, food[i]);
            food[i] -= eaten;
            hunger[i] = Math.Max(0, Math.Min(1, hunger[i] + tuning.HungerPerDay * (1 - eaten) - tuning.RecoveryPerDay * eaten));
        }

        private List<VillageOption> Options(int i)
        {
            var self = profiles[i];
            var options = new List<VillageOption>(8);
            void Add(AgentAction action, int target, double utility) =>
                options.Add(new VillageOption(action, target, utility + tuning.Noise * (2 * random.NextDouble() - 1)));

            double need = Need(i), grievance = need * DaysLate / (DaysLate + tuning.PatienceDays);
            double complaints = CountRow(complaintsHeard, i) / (Count - 1.0), joined = ShareJoined(i);
            Add(AgentAction.Work, -1, self.Loyalty + 0.5 * self.Fear - need);
            for (int other = 0; other < Count; other++)
            {
                if (other == i)
                    continue;
                if (food[i] >= tuning.CanSpare && food[other] <= 1)
                    Add(AgentAction.ShareFood, other, 1.6 * trust[i, other] * Need(other) + 0.3 * food[i] / tuning.FullStore - 0.8 * need);
                if (food[i] < 1 && food[other] >= tuning.CanSpare)
                    Add(AgentAction.Borrow, other, 0.9 * need + 0.5 * trust[i, other] - 0.3 * self.Loyalty);
            }
            Add(AgentAction.Complain, -1, 1.5 * grievance + 0.4 * complaints - 0.5 * self.Fear);
            if (DaysLate > 0 && (!KeepsThresholds || need >= tuning.StrikeNeed && joined >= self.Threshold))
                Add(AgentAction.Strike, -1, 1.6 * grievance + 1.2 * joined + 0.3 * complaints - 0.35 * self.Fear);
            return options;
        }

        private void Act(int i)
        {
            var (action, target) = (Chosen[i].Action, Chosen[i].Target);
            if (action == AgentAction.ShareFood && food[i] >= 1)
                Give(i, target);
            else if (action == AgentAction.Borrow && food[target] >= 1)
                Give(target, i);
            else if (action == AgentAction.Strike && !onStrike[i])
            {
                onStrike[i] = true;
                joinedOn[i] = Day;
            }
            if (action != AgentAction.Strike && DaysLate == 0)
                onStrike[i] = false;
        }

        private void Give(int from, int to)
        {
            food[from]--;
            food[to]++;
        }

        private bool Knows(int i, int word) => heard[i, word] >= hearingsNeeded[i];

        private void Talk()
        {
            var says = new bool[Count, 2];
            for (int i = 0; i < Count; i++)
                for (int word = 0; word < 2; word++)
                    says[i, word] = Knows(i, word);
            for (int i = 0; i < Count; i++)
            {
                bool complains = Chosen[i].Action == AgentAction.Complain || Chosen[i].Action == AgentAction.Strike;
                for (int other = 0; other < Count; other++)
                {
                    if (other == i || trust[other, i] < tuning.TalkTrust)
                        continue;
                    if (complains && says[i, Hungry])
                        complaintsHeard[other, i] = true;
                    if (says[i, Hungry] && says[i, Many])
                    {
                        if (onStrike[i])
                            strikersKnown[other, i] = true;
                        for (int third = 0; third < Count; third++)
                            if (third != other && strikersKnown[i, third])
                                strikersKnown[other, third] = true;
                    }
                    for (int word = 0; word < 2; word++)
                        if (says[i, word] && DaysLate > 0 && !Knows(other, word))
                            heard[other, word]++;
                }
                if (onStrike[i] && Day - joinedOn[i] >= tuning.NoticedAfterDays)
                    for (int other = 0; other < Count; other++)
                        if (other != i)
                            strikersKnown[other, i] = true;
            }
            for (int i = 0; i < Count; i++)
                for (int other = 0; other < Count; other++)
                    if (!onStrike[other])
                        strikersKnown[i, other] = false;
        }

        private int CountRow(bool[,] table, int row)
        {
            int count = 0;
            for (int i = 0; i < Count; i++)
                if (table[row, i])
                    count++;
            return count;
        }

        private static int HearingsNeeded(Tuning tuning, VillagerProfile villager, IReadOnlyList<Concept> concepts)
        {
            var mind = new VillagerBrain(tuning, villager, concepts);
            var words = new Transmission(tuning.Transmission);
            for (int times = 0; times < 200; times++)
            {
                if (words.SignFor(mind, "hungry") != null)
                    return times;
                mind.Lexicon.Hear("g_figure", "hungry");
            }
            throw new AIDataException($"{villager.Id} never learns a word by hearing it.");
        }
    }
}
