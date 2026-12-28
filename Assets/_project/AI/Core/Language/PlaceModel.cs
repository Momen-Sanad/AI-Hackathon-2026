using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>A part of the village where people tend to talk about the same things.</summary>
    public sealed class Place
    {
        public string Id { get; }
        public string English { get; }
        public double X { get; }
        public double Z { get; }
        public double Radius { get; }

        private Place(JsonValue json)
        {
            Id = json["id"].AsString();
            English = json["english"].AsString();
            X = json["x"].AsDouble();
            Z = json["z"].AsDouble();
            Radius = json["radius"].AsDouble();
            if (Radius <= 0)
                throw new AIDataException($"places has no radius for \"{Id}\".");
        }

        public static List<Place> ParseFile(string json)
        {
            var places = JsonValue.Parse(json, "places")["places"].Items.Select(item => new Place(item)).ToList();
            if (places.Select(place => place.Id).Distinct().Count() != places.Count)
                throw new AIDataException("places has the same ID twice.");
            return places;
        }

        /// <summary>The place somebody stands in, or null. Where two overlap, the one whose middle is relatively nearer.</summary>
        public static Place At(IEnumerable<Place> places, double x, double z) =>
            places.Select(place => (place, away: Math.Sqrt((x - place.X) * (x - place.X) + (z - place.Z) * (z - place.Z))
                    / place.Radius))
                .Where(found => found.away <= 1).OrderBy(found => found.away).Select(found => found.place).FirstOrDefault();
    }

    /// <summary>Where a thing for one of the later words stands.</summary>
    public sealed class ThingSpot
    {
        public string Object { get; }
        public double X { get; }
        public double Z { get; }
        /// <summary>Degrees around the upright.</summary>
        public double Turn { get; }

        private ThingSpot(JsonValue json)
        {
            Object = json["object"].AsString();
            X = json["x"].AsDouble();
            Z = json["z"].AsDouble();
            Turn = json.Find("turn")?.AsDouble() ?? 0;
        }

        public static List<ThingSpot> ParseFile(string json) =>
            JsonValue.Parse(json, "places")["things"].Items.Select(item => new ThingSpot(item)).ToList();
    }

    /// <summary>
    /// What one villager has learned about where words are used. It counts confirmed meanings for each place and reads them
    /// through a Dirichlet prior: P(c | place) = (N[place,c] + a) / sum over c' of (N[place,c'] + a). The boost compares
    /// that with knowing nothing about the place, so it is exactly 1 for every meaning until something was confirmed there.
    /// </summary>
    public sealed class PlaceModel
    {
        private double prior;
        private string[] concepts;
        private readonly Dictionary<string, Dictionary<string, double>> counts =
            new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);

        public IReadOnlyCollection<string> KnownPlaces => counts.Keys;

        public PlaceModel(PlaceTuning tuning, IEnumerable<string> concepts)
        {
            prior = tuning.Prior;
            this.concepts = concepts.ToArray();
        }

        /// <summary>More words, as in <see cref="Lexicon.Extend"/>.</summary>
        public void Extend(IEnumerable<string> more)
        {
            int before = concepts.Length;
            concepts = concepts.Union(more).ToArray();
            prior *= (double)before / concepts.Length;
        }

        public double Count(string place, string concept) =>
            place != null && counts.TryGetValue(place, out var row) && row.TryGetValue(concept, out double count) ? count : 0;

        /// <summary>The player confirmed a meaning here. Nothing else changes the model.</summary>
        public void Confirm(string place, string concept, double times = 1)
        {
            if (Array.IndexOf(concepts, concept) < 0)
                throw new ArgumentException($"Unknown concept \"{concept}\".", nameof(concept));
            if (place == null)
                return;
            if (!counts.TryGetValue(place, out var row))
                counts.Add(place, row = new Dictionary<string, double>(StringComparer.Ordinal));
            row.TryGetValue(concept, out double before);
            row[concept] = before + times;
        }

        /// <summary>P(c | place).</summary>
        public double Probability(string place, string concept) =>
            (Count(place, concept) + prior) / (concepts.Sum(other => Count(place, other)) + prior * concepts.Length);

        /// <summary>How much likelier a meaning is here than anywhere. 1 when nothing was learned.</summary>
        public double Boost(string place, string concept) => place == null || !counts.ContainsKey(place)
            ? 1 : Probability(place, concept) * concepts.Length;

        public void Reset() => counts.Clear();

        internal void Write(JsonText json) => SaveText.Table(json, counts);

        internal void Read(JsonValue json) => SaveText.ReadTable(json, counts, concepts);
    }
}

namespace Thoth.AI
{
    /// <summary>Lessons that the debug key loads, so a demo can show a villager with experience.</summary>
    public readonly struct PlaceLessons
    {
        public readonly string Place;
        public readonly string Concept;
        public readonly int Times;

        private PlaceLessons(JsonValue json)
        {
            Place = json["place"].AsString();
            Concept = json["concept"].AsString();
            Times = json["times"].AsInt();
        }

        public static List<PlaceLessons> Parse(string json) =>
            JsonValue.Parse(json, "places")["pretrained"].Items.Select(item => new PlaceLessons(item)).ToList();
    }
}
