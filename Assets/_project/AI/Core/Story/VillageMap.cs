using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>A place with a name on the map. X goes east and Z goes north, in metres.</summary>
    public sealed class Landmark
    {
        public string Id { get; }
        public StoryText Name { get; }
        public double X { get; }
        public double Z { get; }

        internal Landmark(JsonValue json)
        {
            Id = json["id"].AsString();
            Name = StoryText.Parse(json);
            X = json["x"].AsDouble();
            Z = json["z"].AsDouble();
        }
    }

    /// <summary>One stop on the page of the chapters.</summary>
    public sealed class ChapterStop
    {
        public Chapter Chapter { get; }
        public Landmark Place { get; }
        /// <summary>What the player learns to do there.</summary>
        public StoryText About { get; }
        /// <summary>Where the stop is drawn. Chapters at the same place stand beside each other.</summary>
        public double X { get; }
        public double Z { get; }

        internal ChapterStop(JsonValue json, IReadOnlyList<Landmark> landmarks)
        {
            if (!System.Enum.TryParse(json["chapter"].AsString(), out Chapter chapter))
                throw new AIDataException($"story.map has the unknown chapter \"{json["chapter"].AsString()}\".");
            Chapter = chapter;
            string place = json["place"].AsString();
            Place = landmarks.FirstOrDefault(item => item.Id == place) ?? throw new AIDataException($"story.map has no place \"{place}\".");
            About = StoryText.Parse(json["about"]);
            X = json["x"].AsDouble();
            Z = json["z"].AsDouble();
        }
    }

    /// <summary>The part of the village that the maps show, its places and the way of the story through it.</summary>
    public sealed class VillageMap
    {
        public double West { get; }
        public double East { get; }
        public double South { get; }
        public double North { get; }
        public double Width => East - West;
        public double Height => North - South;
        public IReadOnlyList<Landmark> Landmarks { get; }
        public IReadOnlyList<ChapterStop> Stops { get; }

        internal VillageMap(JsonValue json)
        {
            West = json["west"].AsDouble();
            East = json["east"].AsDouble();
            South = json["south"].AsDouble();
            North = json["north"].AsDouble();
            Landmarks = json["landmarks"].Items.Select(item => new Landmark(item)).ToList();
            Stops = json["stops"].Items.Select(item => new ChapterStop(item, Landmarks)).OrderBy(stop => stop.Chapter).ToList();
            if (Width <= 0 || Height <= 0 || Landmarks.Any(place => !Contains(place.X, place.Z)) || Stops.Any(stop => !Contains(stop.X, stop.Z)))
                throw new AIDataException("story.map has something outside of the map.");
        }

        public bool Contains(double x, double z) => x >= West && x <= East && z >= South && z <= North;
        public Landmark this[string id] => Landmarks.First(place => place.Id == id);
        public ChapterStop Stop(Chapter chapter) => Stops.First(stop => stop.Chapter == chapter);
        /// <summary>From 0 at the western edge to 1 at the eastern one.</summary>
        public double Across(double x) => (x - West) / Width;
        /// <summary>From 0 at the southern edge to 1 at the northern one.</summary>
        public double Up(double z) => (z - South) / Height;
    }
}
