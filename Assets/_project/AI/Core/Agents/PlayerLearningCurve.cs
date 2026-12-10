using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Thoth.AI
{
    /// <summary>
    /// A villager teaches a simulated player, over many separate games. The player starts with no idea what any
    /// sign means, remembers what they were shown, and understands some ways of helping better than others.
    /// </summary>
    public static class PlayerLearningCurve
    {
        public readonly struct Step
        {
            public readonly int Lesson;
            /// <summary>How likely the player reads a hieroglyph correctly without any help.</summary>
            public readonly double Accuracy;
            /// <summary>How often the first answer in this lesson was right.</summary>
            public readonly double FirstTry;
            /// <summary>What the villager believes the player knows. It should follow the accuracy.</summary>
            public readonly double VillagerEstimate;

            public Step(int lesson, double accuracy, double firstTry, double villagerEstimate)
            {
                Lesson = lesson;
                Accuracy = accuracy;
                FirstTry = firstTry;
                VillagerEstimate = villagerEstimate;
            }
        }

        public static List<Step> Simulate(Tuning tuning, VillagerProfile villager, IReadOnlyList<Concept> concepts, int seed)
        {
            var student = tuning.Simulation.Student;
            var accuracy = new double[student.Lessons + 1];
            var firstTry = new double[student.Lessons + 1];
            var estimate = new double[student.Lessons + 1];
            for (int game = 0; game < student.Games; game++)
                Play(tuning, villager, concepts, seed + game, accuracy, firstTry, estimate);
            return Enumerable.Range(0, student.Lessons + 1).Select(i => new Step(i, accuracy[i] / student.Games,
                firstTry[i] / student.Games, estimate[i] / student.Games)).ToList();
        }

        public static string ToCsv(IEnumerable<Step> steps)
        {
            var csv = new StringBuilder("lesson,player_accuracy,first_try_correct,villager_estimate\n");
            foreach (var step in steps)
                csv.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:0.000},{2},{3:0.000}\n", step.Lesson, step.Accuracy,
                    step.Lesson == 0 ? "" : step.FirstTry.ToString("0.000", CultureInfo.InvariantCulture),
                    step.VillagerEstimate);
            return csv.ToString();
        }

        private static void Play(Tuning tuning, VillagerProfile villager, IReadOnlyList<Concept> concepts, int seed,
            double[] accuracy, double[] firstTry, double[] estimate)
        {
            var student = tuning.Simulation.Student;
            var random = new Random(seed);
            var memory = new Lexicon(tuning.Lexicon, 1, concepts.Select(concept => concept.Id));
            var teacher = new Teacher(tuning, new VillagerBrain(tuning, villager, concepts), concepts);

            double Reads(string sign, string concept) => Math.Pow(memory.Probability(sign, concept), student.Rationality)
                / concepts.Sum(other => Math.Pow(memory.Probability(sign, other.Id), student.Rationality));

            void Examine(int lesson)
            {
                accuracy[lesson] += concepts.Average(concept => Reads(concept.HieroglyphId, concept.Id));
                estimate[lesson] += teacher.PlayerKnowledge().Average(word => word.Probability);
            }

            Examine(0);
            for (int i = 1; i < accuracy.Length; i++)
            {
                // Once everything is learned the villager practises nothing more, and the player keeps reading correctly.
                if (teacher.Begin(SceneContext.Empty))
                    Study(i);
                else
                    firstTry[i] += concepts.Average(concept => Reads(concept.HieroglyphId, concept.Id));
                Examine(i);
            }

            void Study(int lesson)
            {
                while (teacher.Now.State == LessonState.Showing)
                {
                    var now = teacher.Now;
                    string sign = now.Sign.Sign;
                    bool helped = now.Strategy is { } strategy && random.NextDouble() < student.Understands[strategy];
                    string answer = helped ? now.Concept.Id : Guess(sign);
                    teacher.WaitForAnswer();
                    teacher.Answer(answer);
                    if (teacher.Now.State == LessonState.Showing)
                        memory.Fail(sign, answer, Array.Empty<string>());
                    else
                        memory.Teach(sign, now.Concept.Id);
                    if (now.Try == 1 && answer == now.Concept.Id)
                        firstTry[lesson]++;
                }
            }

            string Guess(string sign)
            {
                double at = random.NextDouble();
                foreach (var concept in concepts)
                    if ((at -= Reads(sign, concept.Id)) < 0)
                        return concept.Id;
                return concepts[concepts.Count - 1].Id;
            }
        }
    }
}
