using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>Who wrote a text on the stone.</summary>
    public enum ScribeAuthor { Template, Model }

    /// <summary>One line of the player's record.</summary>
    public sealed class ScribeLine
    {
        public string English { get; }
        public string Arabic { get; }
        /// <summary>The IDs of the events this line tells.</summary>
        public IReadOnlyList<string> Events { get; }
        public ScribeAuthor EnglishBy { get; }
        public ScribeAuthor ArabicBy { get; }
        /// <summary>Why Ma'at did not let the model's line through, or null.</summary>
        public string Rejected { get; }
        /// <summary>What the model wrote before Ma'at replaced it, or null. For the jury, never for the stone.</summary>
        public string RejectedEnglish { get; }

        public ScribeLine(string english, string arabic, IEnumerable<string> events, ScribeAuthor englishBy = ScribeAuthor.Template,
            ScribeAuthor arabicBy = ScribeAuthor.Template, string rejected = null, string rejectedEnglish = null)
        {
            English = english;
            Arabic = arabic;
            Events = events.ToList();
            EnglishBy = englishBy;
            ArabicBy = arabicBy;
            Rejected = rejected;
            RejectedEnglish = rejectedEnglish;
        }

        internal ScribeLine Replacing(string reason, string english) =>
            new ScribeLine(English, Arabic, Events, EnglishBy, ArabicBy, reason, english);
    }

    /// <summary>The finished record, at most six lines.</summary>
    public sealed class ScribeRecord
    {
        public const int MaxLines = 6;

        public IReadOnlyList<ScribeLine> Lines { get; }
        /// <summary>Lines the model wrote and Ma'at accepted.</summary>
        public int Accepted => Lines.Count(line => line.EnglishBy == ScribeAuthor.Model);
        /// <summary>Lines the model wrote and Ma'at replaced.</summary>
        public int Replaced => Lines.Count(line => line.Rejected != null);
        /// <summary>The model that was asked, or null.</summary>
        public string Model { get; }
        public double Seconds { get; }
        /// <summary>Why there was no usable answer from the model, or null. The record is then all templates.</summary>
        public string Problem { get; }

        public ScribeRecord(IEnumerable<ScribeLine> lines, string model = null, double seconds = 0, string problem = null)
        {
            Lines = lines.Take(MaxLines).ToList();
            Model = model;
            Seconds = seconds;
            Problem = problem;
        }

        public static ScribeRecord Parse(string json)
        {
            var file = JsonValue.Parse(json, "scribe_record");
            return new ScribeRecord(file["lines"].Items.Select(line => new ScribeLine(line["english"].AsString(), line["arabic"].AsString(),
                    line["events"].Items.Select(id => id.AsString()), Author(line["englishBy"]), Author(line["arabicBy"]),
                    Text(line["rejected"]), Text(line["rejectedEnglish"]))),
                Text(file["model"]), file["seconds"].AsDouble(), Text(file["problem"]));
        }

        public string ToJson()
        {
            var json = new JsonText().Open('{').Name("model").Value(Model).Name("seconds").Value(System.Math.Round(Seconds, 3))
                .Name("problem").Value(Problem).Name("accepted").Value(Accepted).Name("replaced").Value(Replaced).Name("lines").Open('[');
            foreach (var line in Lines)
            {
                json.Open('{').Name("english").Value(line.English).Name("arabic").Value(line.Arabic).Name("events").Open('[');
                foreach (string id in line.Events)
                    json.Value(id);
                json.Close(']').Name("englishBy").Value(Name(line.EnglishBy)).Name("arabicBy").Value(Name(line.ArabicBy))
                    .Name("rejected").Value(line.Rejected).Name("rejectedEnglish").Value(line.RejectedEnglish).Close('}');
            }
            return json.Close(']').Close('}').ToString();
        }

        private static string Name(ScribeAuthor author) => author == ScribeAuthor.Model ? "model" : "template";
        private static ScribeAuthor Author(JsonValue json) => json.AsString() == "model" ? ScribeAuthor.Model : ScribeAuthor.Template;
        private static string Text(JsonValue json) => json.IsNull ? null : json.AsString();
    }
}
