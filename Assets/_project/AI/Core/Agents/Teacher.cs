using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    public enum LessonState
    {
        Idle,
        /// <summary>The villager shows the sign, or shows it again in another way.</summary>
        Showing,
        AwaitingAnswer,
        Correct,
        /// <summary>The player used up their tries and is told the answer.</summary>
        Revealed
    }

    /// <summary>Everything the screen needs to show one moment of a lesson for the player.</summary>
    public sealed class LessonSnapshot
    {
        public LessonState State { get; }
        /// <summary>The meaning being taught, or null.</summary>
        public Concept Concept { get; }
        public SignOption Sign { get; }
        /// <summary>How the villager helps this time. Null at the first try.</summary>
        public TeachingStrategy? Strategy { get; }
        /// <summary>1 for the first try.</summary>
        public int Try { get; }
        /// <summary>What the player answered last, or null.</summary>
        public string Answer { get; }

        internal LessonSnapshot(LessonState state, Concept concept = null, SignOption sign = null,
            TeachingStrategy? strategy = null, int @try = 0, string answer = null)
        {
            State = state;
            Concept = concept;
            Sign = sign;
            Strategy = strategy;
            Try = @try;
            Answer = answer;
        }
    }

    /// <summary>
    /// One villager teaching the player, the other way round from <see cref="VillagerBrain"/>. It holds no clock either:
    /// the game calls the next step when its animation is done.
    /// </summary>
    public sealed class Teacher
    {
        private readonly TeachingTuning tuning;
        private readonly IReadOnlyList<Concept> concepts;
        private string justLearned;

        public VillagerBrain Villager { get; }
        /// <summary>What this villager thinks the player knows.</summary>
        public PlayerModel Player { get; }
        public Speaker Speaker { get; }
        public TeachingStrategyBandit Strategies { get; }
        public LessonSnapshot Now { get; private set; } = new LessonSnapshot(LessonState.Idle);

        public event Action<LessonSnapshot> Changed;

        public Teacher(Tuning tuning, VillagerBrain villager, IReadOnlyList<Concept> concepts)
        {
            this.tuning = tuning.Teaching;
            this.concepts = concepts;
            Villager = villager;
            Player = new PlayerModel(tuning.Lexicon, concepts.Where(concept => !concept.IsLater).Select(concept => concept.Id));
            Speaker = new Speaker(tuning, villager, Player, concepts);
            Extend(concepts.Where(concept => concept.IsLater).ToList());
            // Two villagers do not start with the same habits. string.GetHashCode differs between runs.
            int seed = villager.Profile.Id.Aggregate(this.tuning.Seed, (sum, letter) => unchecked(sum * 31 + letter));
            Strategies = new TeachingStrategyBandit(this.tuning.Exploration, seed);
        }

        /// <summary>More words to teach the player. The caller adds them to the list that this teacher was made with.</summary>
        public void Extend(IReadOnlyList<Concept> more)
        {
            Player.Extend(more.Select(concept => concept.Id));
            Speaker.Extend(more);
        }

        /// <summary>True when there is a word left that the player has not just learned.</summary>
        public bool HasLesson => Speaker.ChooseConcept(SceneContext.Empty, justLearned) != null;

        /// <summary>How sure this villager is that the player knows each word.</summary>
        public IReadOnlyList<Belief> PlayerKnowledge() =>
            concepts.Select(concept => new Belief(concept.Id, Speaker.PlayerKnows(concept))).ToList();

        /// <summary>Starts a lesson. An unfinished one is dropped. Returns false when there is nothing to teach.</summary>
        public bool Begin(SceneContext scene)
        {
            var concept = Speaker.ChooseConcept(scene, justLearned);
            if (concept == null)
                return false;
            Show(new LessonSnapshot(LessonState.Showing, concept, Speaker.RateSigns(concept)[0], @try: 1));
            return true;
        }

        /// <summary>
        /// Starts a lesson about the real hieroglyph of one word, also when the player has a sign of their own for it.
        /// Returns false when this villager cannot write it.
        /// </summary>
        public bool BeginHieroglyph(string conceptId)
        {
            var concept = concepts.First(item => item.Id == conceptId);
            var sign = Speaker.RateSigns(concept).FirstOrDefault(option => option.Sign == concept.HieroglyphId);
            if (sign == null)
                return false;
            Show(new LessonSnapshot(LessonState.Showing, concept, sign, @try: 1));
            return true;
        }

        /// <summary>The villager has finished showing the sign and waits.</summary>
        public void WaitForAnswer()
        {
            Expect(LessonState.Showing);
            Show(new LessonSnapshot(LessonState.AwaitingAnswer, Now.Concept, Now.Sign, Now.Strategy, Now.Try, Now.Answer));
        }

        /// <summary>The player chose a meaning.</summary>
        public void Answer(string answer)
        {
            Expect(LessonState.AwaitingAnswer);
            var concept = Now.Concept;
            bool right = answer == concept.Id;
            if (right)
                Player.AnsweredRight(Now.Sign.Sign, concept.Id);
            else
                Player.AnsweredWrong(Now.Sign.Sign, concept.Id, answer);
            if (Now.Strategy is { } used)
                Strategies.Learn(used, right);
            justLearned = right ? concept.Id : null;

            if (right || Now.Try >= tuning.MaxTries)
                Show(new LessonSnapshot(right ? LessonState.Correct : LessonState.Revealed, concept, Now.Sign,
                    Now.Strategy, Now.Try, answer));
            else
                Show(new LessonSnapshot(LessonState.Showing, concept, Now.Sign, Strategies.Choose(), Now.Try + 1, answer));
        }

        /// <summary>The player taught this villager a word with a sign of their own.</summary>
        public void SawSign(string sign, string concept, IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            Player.UsedSign(sign, concept, drawing);
            Changed?.Invoke(Now);
        }

        /// <summary>The conversation is over. The next one may start with any word.</summary>
        public void Leave()
        {
            justLearned = null;
            Show(new LessonSnapshot(LessonState.Idle));
        }

        public void Reset()
        {
            Player.Reset();
            Strategies.Reset();
            Leave();
        }

        private void Show(LessonSnapshot moment)
        {
            Now = moment;
            Changed?.Invoke(Now);
        }

        private void Expect(LessonState state)
        {
            if (Now.State != state)
                throw new InvalidOperationException($"The lesson is {Now.State}, not {state}.");
        }
    }
}
