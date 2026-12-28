using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>A page that the game wrote into the player's dictionary.</summary>
    public sealed class CoopPage
    {
        public string Concept { get; set; }
        /// <summary>A real hieroglyph, which the game can draw again, so it has no drawing.</summary>
        public bool IsReal { get; set; }
        public IReadOnlyList<IReadOnlyList<Point>> Drawing { get; set; }
    }

    /// <summary>
    /// The host's village, as the message "world" in Website/COOP.md. A field that is null is not in the message and leaves
    /// the guest's game as it is.
    ///
    /// The host fills it with <see cref="Take"/> and the plain fields, and calls <see cref="Write"/>. The guest calls
    /// <see cref="Parse"/>, does what <see cref="More"/> asks, keeps the <see cref="Signs"/>, creates the days when
    /// <see cref="HasDays"/>, calls <see cref="Apply"/> and then does the plain fields that only the game understands.
    /// </summary>
    public sealed class CoopWorld
    {
        /// <summary>The last "did" or "ask" of the guest that the host has seen.</summary>
        public int Ack { get; set; }
        public Chapter? Chapter { get; set; }
        /// <summary>The last chapter whose main part the host has left.</summary>
        public Chapter? Done { get; set; }
        /// <summary>The later words are open.</summary>
        public bool? More { get; set; }
        /// <summary>The wages are late.</summary>
        public bool? Late { get; set; }
        public bool? Passing { get; set; }
        /// <summary>What was told the official.</summary>
        public Answer? Answer { get; set; }
        /// <summary>Each sign as it was drawn last.</summary>
        public IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<Point>>> Signs { get; set; }
        public IReadOnlyList<string> Variants { get; set; }
        public IReadOnlyList<CoopPage> Book { get; set; }

        public bool HasDays => days.IsThere;
        /// <summary>After <see cref="Apply"/>, the open question of the journal, or null, is in the parts.</summary>
        public bool HasQuestion => question.IsThere;

        private Part log, village, teachers, quests, days, question;

        /// <summary>One living part: as text when it was taken here, as read JSON when it came in a message.</summary>
        private struct Part
        {
            private string text;
            private JsonValue json;

            public bool IsThere => text != null || json != null;
            public JsonValue Json => json ?? JsonValue.Parse(text, "world");
            public static Part Of(JsonValue json) => new Part { json = json };

            public static Part Of(Action<JsonText> write)
            {
                var written = new JsonText();
                write(written);
                return new Part { text = written.ToString() };
            }

            public void Write(JsonText into, string name)
            {
                if (text != null)
                    into.Name(name).Raw(text);
            }
        }

        /// <summary>
        /// Takes the living parts of the host's game. A part that is null stays out of the message, except the question:
        /// with a log there, no question means that none is open.
        /// </summary>
        public void Take(StoryParts now)
        {
            if (now.Log != null)
                log = Part.Of(now.Log.Write);
            if (now.Village != null)
                village = Part.Of(now.Village.Write);
            if (now.Teachers != null)
                teachers = Part.Of(json =>
                {
                    json.Open('{');
                    foreach (var teacher in now.Teachers.OrderBy(teacher => teacher.Villager.Profile.Id, StringComparer.Ordinal))
                    {
                        CoopDid.WritePlayer(json.Name(teacher.Villager.Profile.Id).Open('{').Name("player"), teacher);
                        teacher.Strategies.Write(json.Name("strategies"));
                        json.Close('}');
                    }
                    json.Close('}');
                });
            if (now.Quests != null)
                quests = Part.Of(now.Quests.Write);
            if (now.Days != null)
                days = Part.Of(now.Days.Write);
            if (now.Question != null)
                question = Part.Of(json => now.Question.Write(json, now.Log));
            else if (now.Log != null)
                question = Part.Of(json => json.Raw("null"));
        }

        public string Write()
        {
            var json = new JsonText().Open('{').Name("t").Value("world").Name("ack").Value(Ack);
            if (Chapter is { } chapter)
                json.Name("chapter").Value(chapter.ToString());
            if (Done is { } done)
                json.Name("done").Value(done.ToString());
            if (More is { } more)
                json.Name("more").Value(more);
            if (Late is { } late)
                json.Name("late").Value(late);
            if (Passing is { } passing)
                json.Name("passing").Value(passing);
            if (Signs != null)
                SaveText.Drawings(json.Name("signs"), Signs.Where(sign => sign.Value.Any(stroke => stroke.Count > 0))
                    .ToDictionary(sign => sign.Key, sign => CoopDid.Thin(sign.Value)));
            if (Variants != null)
                SaveText.Names(json.Name("variants"), Variants);
            log.Write(json, "log");
            village.Write(json, "village");
            teachers.Write(json, "teachers");
            quests.Write(json, "quests");
            days.Write(json, "days");
            question.Write(json, "question");
            if (Book != null)
            {
                json.Name("book").Open('[');
                foreach (var page in Book)
                {
                    json.Open('{').Name("concept").Value(page.Concept).Name("real").Value(page.IsReal);
                    if (page.Drawing != null && page.Drawing.Any(stroke => stroke.Count > 0))
                        SaveText.Drawing(json.Name("drawing"), CoopDid.Thin(page.Drawing));
                    json.Close('}');
                }
                json.Close(']');
            }
            if (Answer is { } answer)
                json.Name("answer").Value(answer.ToString());
            return json.Close('}').ToString();
        }

        public static CoopWorld Parse(JsonValue json)
        {
            var world = new CoopWorld
            {
                Ack = json.Find("ack")?.AsInt() ?? 0,
                Chapter = json.Find("chapter") is { } chapter ? SaveText.ReadName<Chapter>(chapter) : (Chapter?)null,
                Done = json.Find("done") is { } done ? SaveText.ReadName<Chapter>(done) : (Chapter?)null,
                More = json.Find("more")?.AsBool(), Late = json.Find("late")?.AsBool(), Passing = json.Find("passing")?.AsBool(),
                Answer = json.Find("answer") is { IsNull: false } answer ? SaveText.ReadName<Answer>(answer) : (Answer?)null,
                Variants = json.Find("variants")?.Items.Select(item => item.AsString()).ToList(),
                Book = json.Find("book")?.Items.Select(page => new CoopPage
                {
                    Concept = page["concept"].AsString(), IsReal = page["real"].AsBool(),
                    Drawing = page.Find("drawing") is { } drawing ? SaveText.ReadDrawing(drawing) : null
                }).ToList(),
                log = Part.Of(json.Find("log")), village = Part.Of(json.Find("village")), teachers = Part.Of(json.Find("teachers")),
                quests = Part.Of(json.Find("quests")), days = Part.Of(json.Find("days")), question = Part.Of(json.Find("question"))
            };
            if (json.Find("signs") is { } signs)
            {
                var drawings = new Dictionary<string, IReadOnlyList<IReadOnlyList<Point>>>(StringComparer.Ordinal);
                SaveText.ReadDrawings(signs, drawings);
                world.Signs = drawings;
            }
            return world;
        }

        /// <summary>
        /// Puts the signs and the living parts into the guest's game, in the order that Website/COOP.md gives. A part of
        /// the message that the game has no place for is passed over. The village comes with its event
        /// <see cref="VillageSociety.Changed"/>.
        /// </summary>
        public void Apply(StoryParts parts)
        {
            // Signs first: everything after them may name them.
            if (parts.Recognizer != null && Signs != null)
                foreach (var sign in Signs)
                    parts.Recognizer.Adopt(sign.Key, sign.Value);
            if (parts.Log != null && log.IsThere)
                parts.Log.Sync(log.Json);
            if (parts.Village != null && village.IsThere)
                parts.Village.Read(village.Json);
            if (parts.Teachers != null && teachers.IsThere)
            {
                var all = teachers.Json;
                foreach (var teacher in parts.Teachers)
                {
                    if (!(all.Find(teacher.Villager.Profile.Id) is { } json))
                        continue;
                    CoopDid.Check(teacher, null, null, json["player"], json["strategies"]);
                    teacher.Player.Read(json["player"]);
                    teacher.Strategies.Read(json["strategies"]);
                }
            }
            if (parts.Quests != null && quests.IsThere)
                parts.Quests.Read(quests.Json);
            if (parts.Days != null && days.IsThere)
                parts.Days.Read(days.Json);
            if (question.IsThere)
            {
                var json = question.Json;
                parts.Question = json.IsNull ? null : JournalQuestion.Read(json, parts.Log);
            }
        }
    }
}
