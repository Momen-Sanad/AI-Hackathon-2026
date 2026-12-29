using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Thoth.AI
{
    /// <summary>
    /// Prepares Arabic for a text renderer that draws letters one by one from left to right, as TextMesh Pro does.
    /// It picks the joined form of every letter (Unicode Presentation Forms-B), merges lam and alef, and reverses
    /// the line. Vowel marks are left out, because such a renderer cannot place them.
    /// </summary>
    public static class ArabicText
    {
        private const char Tatweel = 'ـ';
        private const char Lam = 'ل';

        // The isolated form of each letter. Final, initial and medial forms follow it in that order.
        private static readonly Dictionary<char, char> JoinsBothSides = new Dictionary<char, char>
        {
            ['ئ'] = 'ﺉ', ['ب'] = 'ﺏ', ['ت'] = 'ﺕ', ['ث'] = 'ﺙ', ['ج'] = 'ﺝ', ['ح'] = 'ﺡ',
            ['خ'] = 'ﺥ', ['س'] = 'ﺱ', ['ش'] = 'ﺵ', ['ص'] = 'ﺹ', ['ض'] = 'ﺽ', ['ط'] = 'ﻁ',
            ['ظ'] = 'ﻅ', ['ع'] = 'ﻉ', ['غ'] = 'ﻍ', ['ف'] = 'ﻑ', ['ق'] = 'ﻕ', ['ك'] = 'ﻙ',
            ['ل'] = 'ﻝ', ['م'] = 'ﻡ', ['ن'] = 'ﻥ', ['ه'] = 'ﻩ', ['ي'] = 'ﻱ'
        };

        // These only join the letter before them, so they have an isolated and a final form.
        private static readonly Dictionary<char, char> JoinsPrevious = new Dictionary<char, char>
        {
            ['آ'] = 'ﺁ', ['أ'] = 'ﺃ', ['ؤ'] = 'ﺅ', ['إ'] = 'ﺇ', ['ا'] = 'ﺍ', ['ة'] = 'ﺓ',
            ['د'] = 'ﺩ', ['ذ'] = 'ﺫ', ['ر'] = 'ﺭ', ['ز'] = 'ﺯ', ['و'] = 'ﻭ', ['ى'] = 'ﻯ'
        };

        private static readonly Dictionary<char, char> LamWith = new Dictionary<char, char>
        {
            ['آ'] = 'ﻵ', ['أ'] = 'ﻷ', ['إ'] = 'ﻹ', ['ا'] = 'ﻻ'
        };

        /// <summary>One line, ready to draw from left to right.</summary>
        public static string ToVisual(string line) => Reverse(Join(line));

        /// <summary>
        /// Breaks a text into lines that fit, then prepares each one. The breaking has to happen first: a renderer
        /// that wraps a reversed line would put the end of the sentence on top.
        /// </summary>
        /// <param name="width">Measures a prepared line.</param>
        public static List<string> ToVisualLines(string text, double maxWidth, Func<string, double> width)
        {
            var lines = new List<string>();
            string line = "";
            foreach (string word in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && width(ToVisual(longer)) > maxWidth)
                {
                    lines.Add(ToVisual(line));
                    line = word;
                }
                else
                    line = longer;
            }
            if (line.Length > 0)
                lines.Add(ToVisual(line));
            return lines;
        }

        /// <summary>Replaces letters with their joined forms. The order stays as it is read.</summary>
        private static string Join(string text)
        {
            var letters = text.Replace("…", "...").Where(letter => !IsVowelMark(letter)).ToArray();
            var joined = new StringBuilder(letters.Length);
            for (int i = 0; i < letters.Length; i++)
            {
                char letter = letters[i];
                bool before = i > 0 && JoinsNext(letters[i - 1]);
                if (letter == Lam && i + 1 < letters.Length && LamWith.TryGetValue(letters[i + 1], out char ligature))
                {
                    joined.Append((char)(ligature + (before ? 1 : 0)));
                    i++;
                }
                else if (JoinsBothSides.TryGetValue(letter, out char isolated))
                {
                    bool after = i + 1 < letters.Length && JoinsBefore(letters[i + 1]);
                    joined.Append((char)(isolated + (before ? after ? 3 : 1 : after ? 2 : 0)));
                }
                else if (JoinsPrevious.TryGetValue(letter, out isolated))
                    joined.Append((char)(isolated + (before ? 1 : 0)));
                else
                    joined.Append(letter == 'ء' ? 'ﺀ' : letter);
            }
            return joined.ToString();
        }

        private static bool JoinsNext(char letter) => letter == Tatweel || JoinsBothSides.ContainsKey(letter);

        private static bool JoinsBefore(char letter) => JoinsNext(letter) || JoinsPrevious.ContainsKey(letter);

        private static bool IsVowelMark(char letter) => letter >= 'ً' && letter <= 'ْ' || letter == 'ٰ';

        /// <summary>Puts the line in drawing order. Numbers and Latin words inside it still run left to right.</summary>
        private static string Reverse(string line)
        {
            var result = new StringBuilder(line.Length);
            int end = line.Length;
            while (end > 0)
            {
                int start = end - 1;
                if (RunsLeftToRight(line, start))
                {
                    // Keep a run such as "3.5" or "Nile River" together, including what is inside it.
                    for (int i = start - 1; i >= 0 && (RunsLeftToRight(line, i) || " .,:-'".IndexOf(line[i]) >= 0); i--)
                        if (RunsLeftToRight(line, i))
                            start = i;
                    result.Append(line, start, end - start);
                }
                else
                    result.Append(Mirror(line[start]));
                end = start;
            }
            return result.ToString();
        }

        /// <summary>
        /// Digits and Latin letters. An underscore belongs to such a word, and so does a hyphen at its end, so that a
        /// player's name such as "zz_e2e_guest" or "zz_" is not turned around. Beside an Arabic letter neither does.
        /// </summary>
        private static bool RunsLeftToRight(string line, int at)
        {
            char letter = line[at];
            if (IsLatin(letter))
                return true;
            if (letter != '_' && letter != '-' || IsArabic(line, at - 1) || IsArabic(line, at + 1))
                return false;
            return letter == '_' || IsInName(line, at - 1) || IsInName(line, at + 1);
        }

        private static bool IsLatin(char letter) => char.IsDigit(letter) || char.IsLetter(letter) && letter < '֐';

        private static bool IsArabic(string line, int at) => at >= 0 && at < line.Length && char.IsLetter(line[at]) && line[at] > '֐';

        private static bool IsInName(string line, int at) =>
            at >= 0 && at < line.Length && (IsLatin(line[at]) || line[at] == '_' || line[at] == '-');

        private static char Mirror(char letter)
        {
            const string pairs = "()[]{}«»<>";
            int i = pairs.IndexOf(letter);
            return i < 0 ? letter : pairs[i % 2 == 0 ? i + 1 : i - 1];
        }
    }
}
