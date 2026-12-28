using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// What one villager believes the player understands: P(c | m) for every sign m, in the same Dirichlet form as a
    /// villager's own <see cref="Lexicon"/>. It only holds what this villager saw the player do.
    /// </summary>
    public sealed class PlayerModel
    {
        private readonly Lexicon lexicon;
        private readonly Dictionary<string, IReadOnlyList<IReadOnlyList<Point>>> ownSigns =
            new Dictionary<string, IReadOnlyList<IReadOnlyList<Point>>>(StringComparer.Ordinal);

        /// <summary>The signs the player drew for this villager, as they were drawn last, in a 100 by 100 box.</summary>
        public IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<Point>>> OwnSigns => ownSigns;
        /// <summary>True when the player has answered a question or used a sign.</summary>
        public bool HasEvidence => lexicon.KnownGlyphs.Count > 0;

        public PlayerModel(LexiconTuning tuning, IEnumerable<string> concepts) =>
            lexicon = new Lexicon(tuning, 1, concepts);

        internal void Extend(IEnumerable<string> more) => lexicon.Extend(more);

        public double Probability(string sign, string concept) => lexicon.Probability(sign, concept);

        /// <summary>The whole distribution for one sign, most likely first.</summary>
        public IReadOnlyList<Belief> Beliefs(string sign) =>
            lexicon.Concepts.Select(concept => new Belief(concept, Probability(sign, concept)))
                .OrderByDescending(belief => belief.Probability).ToList();

        /// <summary>The player read the sign correctly.</summary>
        public void AnsweredRight(string sign, string concept) => lexicon.Teach(sign, concept);

        /// <summary>The player took the sign for something else, so they probably believe that instead.</summary>
        public void AnsweredWrong(string sign, string concept, string answer)
        {
            if (answer == concept)
                throw new ArgumentException("That is the right answer.", nameof(answer));
            lexicon.Fail(sign, concept, new[] { answer });
        }

        /// <summary>The player drew the sign to teach this villager. If you drew it, you know it.</summary>
        public void UsedSign(string sign, string concept, IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            lexicon.Succeed(sign, concept);
            ownSigns[sign] = GlyphTemplateFile.FitToBox(drawing);
        }

        public void Reset()
        {
            lexicon.Reset();
            ownSigns.Clear();
        }

        internal void Write(JsonText json)
        {
            lexicon.Write(json.Open('{').Name("beliefs"));
            SaveText.Drawings(json.Name("signs"), ownSigns);
            json.Close('}');
        }

        internal void Read(JsonValue json)
        {
            lexicon.Read(json["beliefs"]);
            SaveText.ReadDrawings(json["signs"], ownSigns);
        }
    }
}
