using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Thoth.AI
{
    /// <summary>
    /// A simulated player teaches a villager every concept with shaky drawings, over many separate games.
    /// Accuracy is the share of concepts the villager then acts on correctly from the drawing alone, with
    /// nothing in view to help.
    /// </summary>
    public static class LearningCurve
    {
        public readonly struct Step
        {
            public readonly int Interaction;
            /// <summary>Mean over all games of how often the confident answer is right.</summary>
            public readonly double Accuracy;
            /// <summary>Mean over all games of how often the first guess was right.</summary>
            public readonly double FirstGuess;

            public Step(int interaction, double accuracy, double firstGuess)
            {
                Interaction = interaction;
                Accuracy = accuracy;
                FirstGuess = firstGuess;
            }
        }

        public static List<Step> Simulate(Tuning tuning, VillagerProfile villager, IReadOnlyList<Concept> concepts,
            IReadOnlyList<GlyphTemplates> templates, int seed)
        {
            int count = tuning.Simulation.Interactions;
            int games = tuning.Simulation.Games;
            var accuracy = new double[count + 1];
            var firstGuess = new double[count + 1];
            // The games do not depend on each other, so they run side by side. Adding them up in order keeps the
            // result the same every time.
            var played = Enumerable.Range(0, games).AsParallel().AsOrdered().Select(game =>
            {
                var right = new double[count + 1];
                var first = new double[count + 1];
                Play(tuning, villager, concepts, templates, seed + game, right, first);
                return (right, first);
            }).ToList();
            foreach (var (right, first) in played)
            for (int i = 0; i <= count; i++)
            {
                accuracy[i] += right[i];
                firstGuess[i] += first[i];
            }
            return Enumerable.Range(0, count + 1)
                .Select(i => new Step(i, accuracy[i] / games, firstGuess[i] / games)).ToList();
        }

        public static string ToCsv(IEnumerable<Step> steps)
        {
            var csv = new StringBuilder("interaction,accuracy,first_guess_correct\n");
            foreach (var step in steps)
                csv.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:0.000},{2}\n", step.Interaction, step.Accuracy,
                    step.Interaction == 0 ? "" : step.FirstGuess.ToString("0.000", CultureInfo.InvariantCulture));
            return csv.ToString();
        }

        private static void Play(Tuning tuning, VillagerProfile villager, IReadOnlyList<Concept> concepts,
            IReadOnlyList<GlyphTemplates> templates, int seed, double[] accuracy, double[] firstGuess)
        {
            var random = new Random(seed);
            var hand = new HandNoise(tuning.HandNoise, seed);
            var recognizer = new PDollarRecognizer(tuning.Recognizer, templates);
            var brain = new VillagerBrain(tuning, villager, concepts);
            accuracy[0] += Examine(tuning, brain, recognizer, concepts, templates, hand);

            var lessons = new Queue<Concept>();
            for (int i = 1; i < accuracy.Length; i++)
            {
                if (lessons.Count == 0)
                    lessons = new Queue<Concept>(concepts.OrderBy(_ => random.Next()).ToList());
                var meaning = lessons.Dequeue();

                // The player usually stands by the right thing, and sometimes by something misleading.
                var shown = random.NextDouble() < tuning.Simulation.RightObjectChance
                    ? meaning
                    : concepts[random.Next(concepts.Count)];
                string glyph = recognizer.Identify(hand.Redraw(Sign(tuning, meaning, templates))).GlyphId;

                brain.Listen();
                brain.Hear(glyph, new SceneContext(shown.Objects.Take(1)));
                brain.Decide();
                if (brain.Now.Guess == meaning.Id)
                    firstGuess[i]++;
                while (brain.Now.State == MindState.Guessing)
                {
                    brain.WaitForAnswer();
                    brain.Answer(brain.Now.Guess == meaning.Id);
                }
                accuracy[i] += Examine(tuning, brain, recognizer, concepts, templates, hand);
            }
        }

        private static double Examine(Tuning tuning, VillagerBrain brain, PDollarRecognizer recognizer,
            IReadOnlyList<Concept> concepts, IReadOnlyList<GlyphTemplates> templates, HandNoise hand)
        {
            int correct = 0;
            foreach (var concept in concepts)
            {
                var sign = recognizer.Recognize(hand.Redraw(Sign(tuning, concept, templates)))[0];
                var top = brain.Interpret(sign.GlyphId, SceneContext.Empty)[0];
                if (sign.Score >= tuning.Recognizer.NewGlyphThreshold && top.Concept == concept.Id
                    && top.Probability >= tuning.Brain.ActThreshold)
                    correct++;
            }
            return (double)correct / concepts.Count;
        }

        private static IReadOnlyList<IReadOnlyList<Point>> Sign(Tuning tuning, Concept concept,
            IEnumerable<GlyphTemplates> templates) =>
            templates.First(glyph => glyph.Id == tuning.Simulation.Signs[concept.Id]).Drawings[0];
    }
}
