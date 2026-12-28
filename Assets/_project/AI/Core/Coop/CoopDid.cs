using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// One thing that a player did, as the message "did" in Website/COOP.md. The game that did it fills the fields and
    /// calls <see cref="Write"/>; the host reads it with <see cref="Parse"/> and takes it into its own village.
    /// </summary>
    public sealed class CoopDid
    {
        public const string Taught = "taught", Missed = "missed", ReadSign = "read", Quest = "quest", Journal = "journal";

        /// <summary>Counts up from 1 for each connection of the guest.</summary>
        public int N { get; set; }
        public string Kind { get; set; }
        /// <summary>The villager.</summary>
        public string Who { get; set; }
        public string Concept { get; set; }
        public string Sign { get; set; }
        /// <summary>The sign as it was drawn. Send it with every lesson of a sign that the other game may not have.</summary>
        public IReadOnlyList<IReadOnlyList<Point>> Drawing { get; set; }
        public string QuestId { get; set; }
        /// <summary>Null when the whole quest is done.</summary>
        public string Step { get; set; }
        /// <summary>The event that the player recorded in the journal.</summary>
        public StoryEvent Line { get; set; }
        /// <summary>For sending: what <see cref="MindOf"/> gave.</summary>
        public string Mind { get; set; }
        public bool HasMind => Mind != null || mind != null;

        private JsonValue mind;

        public string Write()
        {
            var json = new JsonText().Open('{').Name("t").Value("did").Name("n").Value(N).Name("kind").Value(Kind);
            if (Who != null)
                json.Name("who").Value(Who);
            if (Concept != null)
                json.Name("concept").Value(Concept);
            if (Sign != null)
                json.Name("sign").Value(Sign);
            if (HasInk(Drawing))
                SaveText.Drawing(json.Name("drawing"), Thin(Drawing));
            if (Kind == Quest)
                json.Name("quest").Value(QuestId).Name("step").Value(Step);
            if (Line != null)
                Line.Write(json.Name("line"));
            if (Mind != null)
                json.Name("mind").Raw(Mind);
            return json.Close('}').ToString();
        }

        public static CoopDid Parse(JsonValue json) => new CoopDid
        {
            N = json["n"].AsInt(), Kind = json["kind"].AsString(), Who = Text(json, "who"), Concept = Text(json, "concept"),
            Sign = Text(json, "sign"), Drawing = json.Find("drawing") is { } drawing ? SaveText.ReadDrawing(drawing) : null,
            QuestId = Text(json, "quest"), Step = Text(json, "step"),
            Line = json.Find("line") is { } line ? StoryEvent.Read(line) : null,
            mind = json.Find("mind")
        };

        /// <summary>Everything that a villager believes, and what they think the player knows.</summary>
        public static string MindOf(Teacher teacher)
        {
            var json = new JsonText().Open('{');
            teacher.Villager.Lexicon.Write(json.Name("lexicon"));
            teacher.Villager.Places.Write(json.Name("places"));

            WritePlayer(json.Name("player"), teacher);

            teacher.Strategies.Write(json.Name("strategies"));
            return json.Close('}').ToString();
        }

        /// <summary>
        /// What a villager thinks the player knows, as <see cref="PlayerModel"/> saves it, but with thinned signs: they are
        /// by far the largest part of a message, and a message has to stay small.
        /// </summary>
        internal static void WritePlayer(JsonText json, Teacher teacher)
        {
            var whole = new JsonText();
            teacher.Player.Write(whole);
            var beliefs = new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
            SaveText.ReadTable(JsonValue.Parse(whole.ToString())["beliefs"], beliefs, Concepts(teacher));
            SaveText.Table(json.Open('{').Name("beliefs"), beliefs);
            SaveText.Drawings(json.Name("signs"), teacher.Player.OwnSigns.ToDictionary(sign => sign.Key, sign => Thin(sign.Value)));
            json.Close('}');
        }

        /// <summary>A drawing for a message: in a 100 by 100 box, thinned, and only as exact as anybody can see.</summary>
        internal static IReadOnlyList<IReadOnlyList<Point>> Thin(IReadOnlyList<IReadOnlyList<Point>> drawing) =>
            SaveText.ForPage(drawing).Select(stroke => (IReadOnlyList<Point>)stroke
                .Select(point => new Point(Math.Round(point.X, 1), Math.Round(point.Y, 1))).ToList()).ToList();

        /// <summary>
        /// Replaces the villager's mind with the one in the message. It throws <see cref="AIDataException"/> and changes
        /// nothing when the mind is damaged or knows words that this game has not opened.
        /// </summary>
        public void ApplyMind(Teacher teacher)
        {
            if (!HasMind)
                return;
            var json = mind ?? JsonValue.Parse(Mind, "mind");
            var lexicon = json["lexicon"];
            var places = json["places"];
            var player = json["player"];
            var strategies = json["strategies"];
            Check(teacher, lexicon, places, player, strategies);
            teacher.Villager.Lexicon.Read(lexicon);
            teacher.Villager.Places.Read(places);
            teacher.Player.Read(player);
            teacher.Strategies.Read(strategies);
        }

        /// <summary>Records the guest's line of the journal in the host's log. False when nothing like it happened here.</summary>
        public bool ConfirmIn(StoryLog log)
        {
            var mine = Line == null ? null : log.Events.FirstOrDefault(Line.SaysTheSame);
            if (mine != null)
                log.Confirm(mine);
            return mine != null;
        }

        /// <summary>Reads everything into the void first, so that a damaged mind is never taken half.</summary>
        internal static void Check(Teacher teacher, JsonValue lexicon, JsonValue places, JsonValue player, JsonValue strategies)
        {
            var concepts = Concepts(teacher);
            var table = new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
            if (lexicon != null)
                SaveText.ReadTable(lexicon, table, concepts);
            if (places != null)
                SaveText.ReadTable(places, table, concepts);
            SaveText.ReadTable(player["beliefs"], table, concepts);
            SaveText.ReadDrawings(player["signs"], new Dictionary<string, IReadOnlyList<IReadOnlyList<Point>>>(StringComparer.Ordinal));
            new TeachingStrategyBandit(0, 0).Read(strategies);
        }

        private static string[] Concepts(Teacher teacher) => teacher.Villager.Lexicon.Concepts.ToArray();

        private static bool HasInk(IReadOnlyList<IReadOnlyList<Point>> drawing) => drawing != null && drawing.Any(stroke => stroke.Count > 0);

        private static string Text(JsonValue json, string name) =>
            json.Find(name) is { IsNull: false } value ? value.AsString() : null;
    }
}
