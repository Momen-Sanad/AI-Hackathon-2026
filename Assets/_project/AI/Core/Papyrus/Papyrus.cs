using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Thoth.AI
{
    /// <summary>One sign that an ancient scribe wrote, from AKU-PAL. The pictures are not in this project.</summary>
    public sealed class PapyrusSign
    {
        /// <summary>The picture's name without its ending, for example "water_1".</summary>
        public string Id { get; }
        /// <summary>The picture for the player.</summary>
        public string Picture { get; }
        /// <summary>The same sign as the network sees it, 48 by 48.</summary>
        public string Input { get; }
        /// <summary>What Egyptologists read.</summary>
        public string Concept { get; }
        public string Gardiner { get; }
        /// <summary>The collection and its number, in English.</summary>
        public string Manuscript { get; }
        public string Date { get; }
        public string Source { get; }
        /// <summary>What the network said outside Unity. Only the checks compare with it.</summary>
        public IReadOnlyList<(string gardiner, double probability)> Expected { get; }

        private PapyrusSign(JsonValue json)
        {
            Picture = json["file"].AsString();
            Input = json["input"].AsString();
            Id = Picture.Substring(0, Picture.LastIndexOf('.'));
            Concept = json["concept"].AsString();
            Gardiner = json["gardiner"].AsString();
            Manuscript = PapyrusCatalogue.InEnglish(json["manuscript"].AsString());
            Date = PapyrusCatalogue.ShortDate(json["date"].AsString());
            Source = json["source"].AsString();
            Expected = json["top3"].Items.Select(item => item.Items.ToList())
                .Select(pair => (pair[0].AsString(), pair[1].AsDouble())).ToList();
        }

        public static IReadOnlyList<PapyrusSign> ParseAll(string json) =>
            JsonValue.Parse(json, "signs").Items.Select(item => new PapyrusSign(item)).ToList();
    }

    /// <summary>AKU-PAL describes its manuscripts in German. These are the words in it that the scene needs in English.</summary>
    internal static class PapyrusCatalogue
    {
        private static readonly (string german, string english)[] Words =
        {
            ("Neues Reich", "New Kingdom"), ("Ramses", "Ramesses"), ("III.", "III"), ("II.", "II"), ("IV.", "IV"), (" I.", " I"), ("Sethos", "Seti"), ("Regierungsjahr", "year"),
            ("Kairo", "Cairo"), ("Prag,", "Prague,"), ("Brüssel", "Brussels"), ("London, British Museum", "London, British Museum")
        };

        internal static string InEnglish(string text) =>
            Words.Aggregate(Regex.Replace(text, @"(\d+)\. Dynastie", "$1th Dynasty"), (all, word) => all.Replace(word.german, word.english));

        /// <summary>Without the month and day. The end of a range does not repeat what its beginning said.</summary>
        internal static string ShortDate(string text)
        {
            var ends = text.Split('–').Select(part => InEnglish(Regex.Replace(part, @", (Monat|Jahreszeit|Tag) [^,–]*", "").Trim()))
                .Where(part => part != "").Distinct().Select(part => part.Split(new[] { ", " }, StringSplitOptions.None)).ToList();
            if (ends.Count < 2)
                return string.Join(", ", ends.SelectMany(part => part));
            int same = ends[0].Zip(ends[1], (a, b) => a == b).TakeWhile(equal => equal).Count();
            string rest = string.Join(", ", ends[1].Skip(same));
            return string.Join(", ", ends[0]) + (rest == "" ? "" : " to " + rest);
        }
    }

    /// <summary>What the network says about one sign: its three likeliest answers, and whether it is sure enough to say one.</summary>
    public sealed class PapyrusReading
    {
        public IReadOnlyList<(string gardiner, string concept, double probability)> Top { get; }
        /// <summary>Below this the network says "I'm not sure", and the player reads the sign.</summary>
        public bool IsSure { get; }

        public PapyrusReading(IReadOnlyList<float> probabilities, IReadOnlyList<(string gardiner, string concept)> labels, double sure)
        {
            if (probabilities.Count != labels.Count)
                throw new ArgumentException($"{probabilities.Count} probabilities for {labels.Count} labels.");
            Top = labels.Select((label, i) => (label.gardiner, label.concept, (double)probabilities[i]))
                .OrderByDescending(item => item.Item3).Take(3).ToList();
            IsSure = Top[0].probability >= sure;
        }

        /// <summary>Gardiner number and meaning, in the order of the network's outputs.</summary>
        public static IReadOnlyList<(string gardiner, string concept)> ParseLabels(string json) =>
            JsonValue.Parse(json, "labels")["classes"].Items.OrderBy(item => item["index"].AsInt())
                .Select(item => (item["gardiner"].AsString(), item["concept"].AsString())).ToList();
    }

    /// <summary>
    /// The machine and the player read a papyrus together. It says what it is sure of. The player reads the rest, with the
    /// words they know: those from the village, and those that were read on this papyrus before.
    /// </summary>
    public sealed class PapyrusSession
    {
        private const int MaxTries = 3;

        private readonly List<string> words;
        private int tries;

        public PapyrusSign Sign { get; private set; }
        public PapyrusReading Reading { get; private set; }
        /// <summary>True when the meaning of this sign is settled.</summary>
        public bool IsRead { get; private set; }
        public int ByMachine { get; private set; }
        public int ByPlayer { get; private set; }
        /// <summary>The words that the player can choose from, never fewer than two.</summary>
        public IReadOnlyList<string> Choices => words;

        /// <param name="known">The words the player learned in the village.</param>
        public PapyrusSession(IEnumerable<string> known) => words = known.Distinct().ToList();

        public void Show(PapyrusSign sign, PapyrusReading reading)
        {
            (Sign, Reading, IsRead, tries) = (sign, reading, false, 0);
            // It may be sure and still wrong, so the count follows the truth.
            if (!reading.IsSure && CanPlayerRead)
                return;
            IsRead = true;
            if (IsMachineRight && reading.IsSure)
                ByMachine++;
            Learn();
        }

        /// <summary>A question needs the answer among the words, and at least one other.</summary>
        private bool CanPlayerRead => words.Count > 1 && words.Contains(Sign.Concept);
        public bool IsMachineRight => Reading.Top[0].concept == Sign.Concept;

        /// <returns>True for the right word. After three wrong ones the sign counts as read, but not by the player.</returns>
        public bool Choose(string concept)
        {
            if (IsRead)
                return false;
            bool right = concept == Sign.Concept;
            if (right)
                ByPlayer++;
            if (right || ++tries >= MaxTries)
            {
                IsRead = true;
                Learn();
            }
            return right;
        }

        private void Learn()
        {
            if (!words.Contains(Sign.Concept))
                words.Add(Sign.Concept);
        }
    }

    /// <summary>The papyrus scene between chapters 4 and 5.</summary>
    public sealed class PapyrusTuning
    {
        /// <summary>Off, or without the local folder, the story goes from chapter 4 to 5.</summary>
        public bool Enabled { get; }
        public double Sure { get; }
        public IReadOnlyList<string> Signs { get; }

        internal PapyrusTuning(JsonValue json)
        {
            Enabled = json["enabled"].AsBool();
            Sure = json["sure"].AsDouble();
            Signs = json["signs"].Items.Select(sign => sign.AsString()).ToList();
            if (Sure <= 0 || Sure > 1 || Signs.Count == 0)
                throw new AIDataException("tuning.papyrus has a value out of range.");
        }
    }
}
