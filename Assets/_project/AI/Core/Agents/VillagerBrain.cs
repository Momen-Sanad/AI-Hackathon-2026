using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    public enum MindState
    {
        Idle,
        Listening,
        Thinking,
        Guessing,
        AwaitingConfirm,
        Understood,
        Confused
    }

    /// <summary>Everything the screen needs to show one moment of a villager's thinking.</summary>
    public sealed class MindSnapshot
    {
        public MindState State { get; }
        public string GlyphId { get; }
        /// <summary>The whole distribution, most likely first. Empty until a sign was heard.</summary>
        public IReadOnlyList<Belief> Beliefs { get; }
        /// <summary>The meaning being proposed or just confirmed, or null.</summary>
        public string Guess { get; }
        /// <summary>True when the villager acts on the guess, false when it is a question.</summary>
        public bool IsConfident { get; }

        internal MindSnapshot(MindState state, string glyphId, IReadOnlyList<Belief> beliefs, string guess,
            bool isConfident)
        {
            State = state;
            GlyphId = glyphId;
            Beliefs = beliefs;
            Guess = guess;
            IsConfident = isConfident;
        }
    }

    /// <summary>
    /// One villager's conversation with the player. It holds no clock: the game calls the next step when its
    /// animation is done, and shows each <see cref="MindSnapshot"/> it receives.
    /// </summary>
    public sealed class VillagerBrain
    {
        private readonly BrainTuning tuning;
        private readonly Pragmatics pragmatics;
        private readonly HashSet<string> ruledOut = new HashSet<string>(StringComparer.Ordinal);
        private SceneContext context = SceneContext.Empty;

        public VillagerProfile Profile { get; }
        public Lexicon Lexicon { get; }
        public MindSnapshot Now { get; private set; }

        public event Action<MindSnapshot> Changed;

        public VillagerBrain(Tuning tuning, VillagerProfile profile, IReadOnlyList<Concept> concepts)
        {
            this.tuning = tuning.Brain;
            Profile = profile;
            Lexicon = new Lexicon(tuning.Lexicon, profile.LearningRate, concepts.Select(concept => concept.Id));
            pragmatics = new Pragmatics(tuning.Pragmatics, concepts);
            Now = new MindSnapshot(MindState.Idle, null, Array.Empty<Belief>(), null, false);
        }

        /// <summary>What the villager would believe about a sign, without starting a conversation.</summary>
        public IReadOnlyList<Belief> Interpret(string glyph, SceneContext scene) =>
            pragmatics.Interpret(Lexicon, Profile.Rationality, glyph, scene);

        /// <summary>The player opened the pad. Allowed at any time, and abandons an unfinished exchange.</summary>
        public void Listen()
        {
            ruledOut.Clear();
            Show(MindState.Listening, Now.GlyphId, Now.Beliefs, null, false);
        }

        /// <summary>The player showed a sign.</summary>
        public void Hear(string glyph, SceneContext scene)
        {
            Expect(MindState.Listening, MindState.Understood, MindState.Confused);
            ruledOut.Clear();
            context = scene;
            Show(MindState.Thinking, glyph, Think(glyph), null, false);
        }

        /// <summary>Thinking is over: act on a strong belief, otherwise ask about the likeliest one.</summary>
        public void Decide()
        {
            Expect(MindState.Thinking);
            Propose();
        }

        /// <summary>The villager has finished showing the guess and waits for yes or no.</summary>
        public void WaitForAnswer()
        {
            Expect(MindState.Guessing);
            Show(MindState.AwaitingConfirm, Now.GlyphId, Now.Beliefs, Now.Guess, Now.IsConfident);
        }

        public void Answer(bool correct)
        {
            Expect(MindState.AwaitingConfirm);
            string glyph = Now.GlyphId;
            string guess = Now.Guess;
            if (correct)
            {
                Lexicon.Teach(glyph, guess);
                if (Now.IsConfident)
                    Lexicon.Succeed(glyph, guess);
                ruledOut.Clear();
                Show(MindState.Understood, glyph, Think(glyph), guess, Now.IsConfident);
                return;
            }

            ruledOut.Add(guess);
            Lexicon.Fail(glyph, guess, Alternatives());
            if (ruledOut.Count < tuning.MaxTries && ruledOut.Count < Lexicon.Concepts.Count)
                Propose();
            else
                Show(MindState.Confused, glyph, Think(glyph), null, false);
        }

        /// <summary>The player walked away. Beliefs stay, the conversation ends.</summary>
        public void Leave()
        {
            ruledOut.Clear();
            Show(MindState.Idle, Now.GlyphId, Now.Beliefs, null, false);
        }

        public void Reset()
        {
            Lexicon.Reset();
            ruledOut.Clear();
            Show(MindState.Idle, null, Array.Empty<Belief>(), null, false);
        }

        private void Propose()
        {
            var beliefs = Think(Now.GlyphId);
            Show(MindState.Guessing, Now.GlyphId, beliefs, beliefs[0].Concept,
                beliefs[0].Probability >= tuning.ActThreshold);
        }

        private IReadOnlyList<Belief> Think(string glyph) =>
            pragmatics.Interpret(Lexicon, Profile.Rationality, glyph, context, ruledOut);

        /// <summary>After a no, the meaning is probably something else in view. If nothing is, it can be anything.</summary>
        private IEnumerable<string> Alternatives()
        {
            var inView = pragmatics.InView(context).Where(concept => !ruledOut.Contains(concept)).ToList();
            return inView.Count > 0 ? inView : Lexicon.Concepts.Where(concept => !ruledOut.Contains(concept));
        }

        private void Show(MindState state, string glyph, IReadOnlyList<Belief> beliefs, string guess, bool confident)
        {
            Now = new MindSnapshot(state, glyph, beliefs, guess, confident);
            Changed?.Invoke(Now);
        }

        private void Expect(params MindState[] states)
        {
            if (!states.Contains(Now.State))
                throw new InvalidOperationException($"{Profile.Name} is {Now.State}, not {string.Join(" or ", states)}.");
        }
    }
}
