using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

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

        private Part log, village, quests, days, question;
        /// <summary>One for each villager, because a lesson changes one of them and each is large.</summary>
        private readonly Dictionary<string, Part> teachers = new Dictionary<string, Part>(StringComparer.Ordinal);

        /// <summary>One living part: as text when it was taken here, as read JSON when it came in a message.</summary>
        private struct Part
        {
            private JsonValue json;

            public string Text { get; private set; }
            public bool IsThere => Text != null || json != null;
            public JsonValue Json => json ?? JsonValue.Parse(Text, "world");
            public static Part Of(JsonValue json) => new Part { json = json };

            public static Part Of(Action<JsonText> write)
            {
                var written = new JsonText();
                write(written);
                return new Part { Text = written.ToString() };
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
                foreach (var teacher in now.Teachers.OrderBy(teacher => teacher.Villager.Profile.Id, StringComparer.Ordinal))
                    teachers[teacher.Villager.Profile.Id] = Part.Of(json =>
                    {
                        CoopDid.WritePlayer(json.Open('{').Name("player"), teacher);
                        teacher.Strategies.Write(json.Name("strategies"));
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

        private const string StoryKey = "{\"story\":";

        /// <summary>Writes into a save which story it is, so that a guest sees when the host has begun another. 0 writes nothing.</summary>
        public static string MarkStory(string save, int story) => story == 0 ? save : StoryKey + story + "," + save.Substring(1);

        /// <summary>The mark of a save, or 0 when it has none.</summary>
        public static int StoryOf(string save)
        {
            if (save == null || !save.StartsWith(StoryKey, StringComparison.Ordinal))
                return 0;
            int end = save.IndexOf(',', StoryKey.Length);
            return end > 0 && int.TryParse(save.Substring(StoryKey.Length, end - StoryKey.Length), out int story) ? story : 0;
        }

        /// <summary>The whole message.</summary>
        public string Write() => Write(new Dictionary<string, string>());

        /// <summary>
        /// The message with only what differs from <paramref name="sent"/>, which then remembers it: the village is large
        /// and the line may be slow. Signs, teachers and pages count one by one. Null when nothing at all is new.
        /// </summary>
        /// <param name="budget">
        /// About how many characters one message may have. What does not fit stays for the next one, in the order in which
        /// the guest needs it.
        /// </param>
        public string Write(IDictionary<string, string> sent, int budget = int.MaxValue)
        {
            var head = new JsonText().Open('{').Name("t").Value("world").Name("ack").Value(Ack);
            if (Chapter is { } chapter)
                head.Name("chapter").Value(chapter.ToString());
            if (Done is { } done)
                head.Name("done").Value(done.ToString());
            if (More is { } more)
                head.Name("more").Value(more);
            if (Late is { } late)
                head.Name("late").Value(late);
            if (Passing is { } passing)
                head.Name("passing").Value(passing);
            if (Answer is { } answer)
                head.Name("answer").Value(answer.ToString());
            string header = head.ToString();

            int size = header.Length;
            bool any = false, isFull = false;
            bool IsNew(string key, string value)
            {
                if (isFull || value == null || sent.TryGetValue(key, out string before) && before == value)
                    return false;
                if (any && size + value.Length > budget)
                {
                    isFull = true;
                    return false;
                }
                sent[key] = value;
                size += value.Length;
                return any = true;
            }

            var body = new StringBuilder();
            void Put(string name, string value) => body.Append(",\"").Append(name).Append("\":").Append(value);
            void Each(string name, IEnumerable<KeyValuePair<string, string>> entries)
            {
                var changed = new JsonText().Open('{');
                bool some = false;
                foreach (var entry in entries)
                    if (IsNew(name + "/" + entry.Key, entry.Value))
                    {
                        changed.Name(entry.Key).Raw(entry.Value);
                        some = true;
                    }
                if (some)
                    Put(name, changed.Close('}').ToString());
            }
            void One(string name, string value)
            {
                if (IsNew(name, value))
                    Put(name, value);
            }

            // Signs first: everything after them may name them.
            if (Signs != null)
                Each("signs", Signs.Where(sign => sign.Value.Any(stroke => stroke.Count > 0))
                    .Select(sign => new KeyValuePair<string, string>(sign.Key, Drawn(sign.Value))));
            if (Variants != null)
            {
                var names = new JsonText();
                SaveText.Names(names, Variants);
                One("variants", names.ToString());
            }
            One("log", log.Text);
            One("village", village.Text);
            Each("teachers", teachers.Select(teacher => new KeyValuePair<string, string>(teacher.Key, teacher.Value.Text)));
            One("quests", quests.Text);
            One("days", days.Text);
            One("question", question.Text);
            if (Book != null)
            {
                var pages = new JsonText().Open('[');
                bool some = false;
                foreach (var page in Book)
                {
                    var json = new JsonText().Open('{').Name("concept").Value(page.Concept).Name("real").Value(page.IsReal);
                    if (page.Drawing != null && page.Drawing.Any(stroke => stroke.Count > 0))
                        json.Name("drawing").Raw(Drawn(page.Drawing));
                    string text = json.Close('}').ToString();
                    if (IsNew("book/" + page.Concept, text))
                    {
                        pages.Raw(text);
                        some = true;
                    }
                }
                if (some)
                    Put("book", pages.Close(']').ToString());
            }

            if (!any && sent.TryGetValue("", out string last) && last == header)
                return null;
            sent[""] = header;
            return header + body + "}";
        }

        private static string Drawn(IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            var json = new JsonText();
            SaveText.Drawing(json, CoopDid.Thin(drawing));
            return json.ToString();
        }

        /// <summary>Lays a newer message over this one, which has not been taken yet: nothing of either may get lost.</summary>
        public void Merge(CoopWorld newer)
        {
            Ack = newer.Ack;
            Chapter = newer.Chapter ?? Chapter;
            Done = newer.Done ?? Done;
            More = newer.More ?? More;
            Late = newer.Late ?? Late;
            Passing = newer.Passing ?? Passing;
            Answer = newer.Answer ?? Answer;
            Variants = newer.Variants ?? Variants;
            if (newer.Signs != null)
            {
                var all = new Dictionary<string, IReadOnlyList<IReadOnlyList<Point>>>(StringComparer.Ordinal);
                foreach (var sign in (Signs ?? all).Concat(newer.Signs).ToList())
                    all[sign.Key] = sign.Value;
                Signs = all;
            }
            if (newer.Book != null)
                Book = (Book ?? Array.Empty<CoopPage>()).Where(page => newer.Book.All(other => other.Concept != page.Concept))
                    .Concat(newer.Book).ToList();
            if (newer.log.IsThere)
                log = newer.log;
            if (newer.village.IsThere)
                village = newer.village;
            foreach (var teacher in newer.teachers)
                teachers[teacher.Key] = teacher.Value;
            if (newer.quests.IsThere)
                quests = newer.quests;
            if (newer.days.IsThere)
                days = newer.days;
            if (newer.question.IsThere)
                question = newer.question;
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
                log = Part.Of(json.Find("log")), village = Part.Of(json.Find("village")),
                quests = Part.Of(json.Find("quests")), days = Part.Of(json.Find("days")), question = Part.Of(json.Find("question"))
            };
            if (json.Find("teachers") is { } all)
                foreach (var teacher in all.Members)
                    world.teachers[teacher.Key] = Part.Of(teacher.Value);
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
            if (parts.Teachers != null)
                foreach (var teacher in parts.Teachers)
                {
                    if (!teachers.TryGetValue(teacher.Villager.Profile.Id, out var part))
                        continue;
                    var json = part.Json;
                    CoopDid.Check(teacher, null, null, json["player"], json["strategies"]);
                    teacher.Player.Read(json["player"]);
                    teacher.Strategies.Read(json["strategies"]);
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
