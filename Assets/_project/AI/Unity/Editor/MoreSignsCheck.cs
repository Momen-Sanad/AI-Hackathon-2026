using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EgyptianVillage;
using UnityEngine;
using UnityEngine.AI;
using static Thoth.AI.Game.Editor.PlayModeCheck;

namespace Thoth.AI.Game.Editor
{
    /// <summary>The seven signs that come after the story: their things, a lesson, passing them on, and reading them.</summary>
    internal static class MoreSignsCheck
    {
        public static void Run() => Begin("moresigns", VillageMenu.ScenePath);

        private static AIWorld World => AIWorld.Instance;
        private static readonly Vector3 BesideMeryt = new(1.0f, 0, -2.8f), BesideAmennakht = new(4.5f, 0, 0.6f);

        public static IEnumerator Check()
        {
            yield return Wait(2.5f);
            Require(World.HasMoreSigns && World.Concepts.Count == 20, "20 words in the AI demo");
            Require(World.Guide.SharedLanguageText == "Shared language: 0 of 20 words", World.Guide.SharedLanguageText);
            Require(World.Minds.All(mind => mind.Brain.Lexicon.Concepts.Count == 20 && mind.Teacher.PlayerKnowledge().Count == 20)
                && World.Village.Society.Agents.All(agent => agent.Mind.Lexicon.Concepts.Count == 20), "for everybody");
            var later = World.Concepts.Where(concept => concept.IsLater).ToList();
            yield return Wait(1);
            yield return Ways(later);

            var player = World.Player.GetComponent<VillageInteractionUI>();
            var meryt = World.Minds.First(mind => mind.Brain.Profile.Id == "meryt");
            yield return Travel(World, player, BesideMeryt, () => Vector3.Distance(World.Player.position, BesideMeryt) < 0.5f);
            yield return OpenPad(World, player, "Meryt");
            yield return Wait(2);
            yield return Capture("1-things");
            var seen = new Dictionary<string, Vector2>();
            foreach (var concept in World.Concepts.Where(concept => !concept.IsGesture))
            {
                var thing = World.FindObject(concept.Id, meryt.transform.position);
                Vector2 at = World.View.WorldToScreenPoint(thing.Middle);
                Log($"   {concept.Id}: {thing.name} at {at.x / Screen.width:0.00}, {at.y / Screen.height:0.00}");
                Require(at.x > Screen.width * 0.36f && at.x < Screen.width && at.y > 60 && at.y < Screen.height, $"{thing.name} is in view beside the pad");
                if (concept.IsLater)
                    Require(Vector3.Distance(thing.transform.position, meryt.transform.position) > 3.5f, "and too far away to change a first guess in chapter 2");
                seen[concept.Id] = at;
            }
            foreach (var concept in later)
            {
                yield return Click(seen[concept.Id]);
                Require(World.Pad.PointedAt && World.MeaningOf(World.Pad.PointedAt) == concept.Id,
                    $"a click on {(World.Pad.PointedAt ? World.Pad.PointedAt.name : "nothing")} means {concept.Id}");
                yield return Click(seen[concept.Id]);
                Require(!World.Pad.PointedAt, "a second click takes it back");
            }

            // Two lessons for every new word, drawn with the mouse like a player would.
            var templates = AIData.LoadMoreTemplates();
            foreach (var concept in later)
            {
                var sign = templates.First(item => item.Id == World.Tuning.Simulation.Signs[concept.Id]);
                for (int lesson = 0; lesson < 2; lesson++)
                {
                    yield return Click(World.View.WorldToScreenPoint(World.FindObject(concept.Id, meryt.transform.position).Middle));
                    Require(World.Pad.PointedAt && World.MeaningOf(World.Pad.PointedAt) == concept.Id, $"she is shown {concept.Id}");
                    foreach (var stroke in sign.Drawings[0])
                        yield return Draw(Along(stroke));
                    yield return Click(Centre(World.Pad.SpeakButton));
                    // The first time she asks. After one lesson she is sure, says so at once and walks to the thing.
                    yield return Until(() => meryt.Brain.Now.State is MindState.Guessing or MindState.AwaitingConfirm, 12, "she has an idea");
                    yield return Wait(0.2f);
                    RequireLine(meryt, lesson == 0 ? SpeechEvent.Asking : SpeechEvent.Understood, concept.Id);
                    yield return Until(() => meryt.Brain.Now.State == MindState.AwaitingConfirm, 20, "a guess");
                    Require(meryt.Brain.Now.GlyphId == sign.Id, $"the drawing is {meryt.Brain.Now.GlyphId}");
                    Require(meryt.Brain.Now.Guess == concept.Id, $"she thinks of {meryt.Brain.Now.Guess}");
                    yield return Click(Centre(World.Pad.YesButton));
                    yield return Wait(0.8f);
                }
                Require(SharedLanguage.Belief(meryt.Brain, concept.Id) > World.Tuning.SharedLanguage.Belief, $"after two lessons she knows {concept.Id}: {SharedLanguage.Belief(meryt.Brain, concept.Id):0.00}");
                if (concept.Id is "tree" or "night")
                    yield return Capture("2-" + concept.Id);
            }

            // One of them goes on to Amennakht.
            yield return Press(UnityEngine.InputSystem.Key.F5);
            Require(World.Spreading.IsRunning, "she takes the last word to Amennakht");
            yield return Until(() => !World.Spreading.IsRunning, 60, "the meeting is over");
            string last = later[^1].Id;
            var amennakht = World.Minds.First(mind => mind.Brain.Profile.Id == "amennakht");
            Require(World.Spreading.Last != null && World.Spreading.Last.Concept == last && SharedLanguage.Belief(amennakht.Brain, last) > 0.25,
                $"Amennakht has an idea of {last}: {SharedLanguage.Belief(amennakht.Brain, last):0.00}");

            // Amennakht, the scribe, shows the player the real hieroglyph of each new word. Meryt cannot write them.
            yield return Travel(World, player, BesideAmennakht, () => Vector3.Distance(World.Player.position, BesideAmennakht) < 0.6f);
            yield return OpenPad(World, player, "Amennakht");
            yield return Wait(2);
            foreach (var concept in later)
            {
                World.Pad.TeachHieroglyph(concept.Id);
                yield return Until(() => amennakht.Teacher.Now.State == LessonState.AwaitingAnswer, 15, $"the question about {concept.Id}");
                yield return PlayerLessonCheck.Ready(amennakht);
                Require(amennakht.Teacher.Now.Concept.Id == concept.Id && amennakht.Teacher.Now.Sign.Sign == concept.HieroglyphId, $"his lesson is {amennakht.Teacher.Now.Concept.Id}, with the real sign");
                if (concept.Id == "night")
                    yield return Capture("3-question");
                yield return Click(World.View.WorldToScreenPoint(World.FindObject(concept.Id, amennakht.transform.position).Middle));
                yield return Until(() => amennakht.Teacher.Now.State == LessonState.Correct, 6, $"a click on the thing answers {concept.Id}");
                RequireLine(amennakht, SpeechEvent.PlayerCorrect, concept.Id);
                yield return Wait(0.5f);
                Require(World.Vocabulary.Knows(concept) && DictionaryStorage.Now.Any(entry => entry.translation == concept.English), "and it is in the dictionary");
            }
            yield return Press(UnityEngine.InputSystem.Key.F9);
            yield return Wait(0.5f);
            yield return Capture("4-mind");
            yield return Press(UnityEngine.InputSystem.Key.F9);
            World.Pad.Close();
            World.ShowPlayerModels = true;
            yield return Wait(1.5f);
            yield return Capture("5-what-they-think");
        }

        private static Func<float, Vector2> Along(IReadOnlyList<Point> stroke)
        {
            // Even steps along the line, as a hand moves.
            var lengths = new List<double> { 0 };
            for (int i = 1; i < stroke.Count; i++)
                lengths.Add(lengths[i - 1] + Math.Sqrt(Math.Pow(stroke[i].X - stroke[i - 1].X, 2) + Math.Pow(stroke[i].Y - stroke[i - 1].Y, 2)));
            return t =>
            {
                double at = t * lengths[^1];
                int i = 1;
                while (i < stroke.Count - 1 && lengths[i] < at)
                    i++;
                double part = stroke.Count < 2 || lengths[i] <= lengths[i - 1] ? 0 : (at - lengths[i - 1]) / (lengths[i] - lengths[i - 1]);
                var from = stroke[Math.Min(i, stroke.Count) - 1];
                var to = stroke[Math.Min(i, stroke.Count - 1)];
                return new Vector2((float)(0.15 + 0.007 * (from.X + part * (to.X - from.X))), (float)(0.15 + 0.007 * (from.Y + part * (to.Y - from.Y))));
            };
        }

        /// <summary>The things stand in nobody's place, cover nothing and close no way.</summary>
        private static IEnumerator Ways(List<Concept> later)
        {
            var things = later.Select(concept => World.FindObject(concept.Id, Vector3.zero)).ToList();
            var others = ConceptObject.All.Where(item => !item.Owner && !things.Contains(item)).ToList();
            // The five of the story have no day of their own. They count where they stand.
            var people = AIData.LoadLife().People.Where(person => person.Lives).SelectMany(person => person.Day.Select(work => new Vector3((float)work.Place.X, 0, (float)work.Place.Z))
                .Append(new Vector3((float)person.Home.X, 0, (float)person.Home.Z)))
                .Concat(World.Village.Society.Agents.Select(agent => World.Village.BodyOf(agent)).Where(body => body).Select(body => body.position)).ToList();
            foreach (var thing in things)
            {
                var place = thing.transform.position;
                float person = people.Min(spot => Vector3.Distance(spot, place)), other = others.Concat(things).Where(item => item != thing)
                    .Min(item => Vector3.Distance(item.transform.position, place));
                Require(person > 1.2f && other > 1.4f, $"{thing.name}: {person:0.0} m to the next place where somebody stands, {other:0.0} m to the next thing");
                // From at least one side, close enough to touch it.
                var sides = Enumerable.Range(0, 8).Select(i => place + Quaternion.Euler(0, 45 * i, 0) * Vector3.back * 1.3f)
                    .Where(spot => NavMesh.SamplePosition(spot, out var ground, 0.3f, NavMesh.AllAreas) && Reaches(World.Player.position, ground.position, out _)).ToList();
                Require(sides.Count > 0, $"one can walk to it, from {sides.Count} of 8 sides");
            }
            // From the gate, the well and the temple to every place that people use and to every thing.
            var ends = people.Concat(others.Select(item => item.transform.position)).Where(spot => NavMesh.SamplePosition(spot, out _, 1.5f, NavMesh.AllAreas)).ToList();
            var starts = new[] { World.Player.position, BesideMeryt, new Vector3(0, 0, 8.5f) };
            // The length of every way, or -1. The home of the scribe lies inside his walls, so nobody ever had a way to its middle.
            List<float> Lengths() => starts.SelectMany(start => ends.Select(end => Reaches(start, end, out float length) ? length : -1)).ToList();
            var with = Lengths();
            // The same village without the new things and without what became solid.
            var solid = UnityEngine.Object.FindObjectsByType<NavMeshObstacle>(FindObjectsSortMode.None)
                .Where(item => item.enabled && (item.name.EndsWith(" is solid") || things.Any(thing => thing.gameObject == item.gameObject))).ToList();
            Require(solid.Count >= things.Count, $"{solid.Count} of the solid things are new");
            solid.ForEach(item => item.enabled = false);
            yield return Wait(1);
            var without = Lengths();
            solid.ForEach(item => item.enabled = true);
            yield return Wait(1);
            int open = with.Count(length => length >= 0);
            for (int i = 0; i < with.Count; i++)
                if (with[i] < 0 && without[i] >= 0)
                    Require(false, $"still a way from {starts[i / ends.Count]} to {ends[i % ends.Count]}");
            var longer = with.Zip(without, (now, before) => now >= 0 && before >= 0 ? now - before : 0).ToList();
            foreach (int i in Enumerable.Range(0, longer.Count).Where(i => longer[i] > 1.5f).OrderByDescending(i => longer[i]).Take(8))
                Log($"   {longer[i]:0.0} m longer, {without[i]:0.0} to {with[i]:0.0} m: from {starts[i / ends.Count]} to {ends[i % ends.Count]}");
            float detour = longer.Max();
            Require(open > 0.9f * with.Count && detour < 6, $"{open} of {with.Count} ways are open, as many as without the things: {without.Count(length => length >= 0)}. The longest way round is {detour:0.0} m");
        }

        private static bool Reaches(Vector3 from, Vector3 to, out float length)
        {
            length = 0;
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(from, out var start, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var end, 1.5f, NavMesh.AllAreas)
                || !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                return false;
            for (int i = 1; i < path.corners.Length; i++)
                length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return true;
        }
    }
}
