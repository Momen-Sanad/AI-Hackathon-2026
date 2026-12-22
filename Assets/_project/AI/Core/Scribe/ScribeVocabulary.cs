using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Thoth.AI
{
    internal enum Say
    {
        Stop, And, Day, ByDay, Person, Owner, Count, All, Most, Others, From, To, With, They, He, She,
        Learn, Teach, Taught, Give, Pass, Share, Borrow, Complain, Work, Strike, Join,
        NoGrain, Late, JarEmpty, Word, FirstWord, First, Last, Already, Because, Then, Food, His, Her, Filler
    }

    /// <summary>One phrase the verifier understood.</summary>
    internal readonly struct Said
    {
        public readonly Say What;
        public readonly string Id;
        public readonly int Number;
        /// <summary>For "three of five": the five. Otherwise -1.</summary>
        public readonly int OutOf;
        /// <summary>A verb that only makes sense after "the first to".</summary>
        public readonly bool Unfinished;

        public Said(Say what, string id, int number, int outOf, bool unfinished)
        {
            What = what;
            Id = id;
            Number = number;
            OutOf = outOf;
            Unfinished = unfinished;
        }
    }

    /// <summary>
    /// Every phrase a line may use, in one language. Text with any other word cannot be read, and what Ma'at cannot read
    /// she cannot check, so it does not pass. That keeps out invented feelings and modern words without listing them.
    /// </summary>
    internal sealed class ScribeVocabulary
    {
        private sealed class Phrase
        {
            public string[] Words;
            public Say What;
            public string Id;
            public int Number;
            public bool Unfinished;
        }

        private const string AnyNumber = "#";

        private static readonly Dictionary<string, int> NumberWords = Numbers();

        private readonly Dictionary<string, List<Phrase>> phrases = new Dictionary<string, List<Phrase>>(StringComparer.Ordinal);
        private readonly HashSet<string> words = new HashSet<string>(StringComparer.Ordinal);
        private readonly bool arabic;

        public ScribeVocabulary(ScribeRequest request, bool arabic)
        {
            this.arabic = arabic;
            foreach (string id in request.Villagers.Keys)
                Add(Say.Person, arabic ? ScribeFallback.CalledInArabic(request, id) : request.Villagers[id], id);
            if (arabic)
                AddArabic();
            else
                AddEnglish();
            foreach (var list in phrases.Values)
                list.Sort((a, b) => b.Words.Length.CompareTo(a.Words.Length));
        }

        private void AddEnglish()
        {
            Add(Say.Person, "amennakht scribe|scribe amennakht|scribe", "amennakht");
            Add(Say.Person, "tomb worker|worker of tomb", "tomb_worker");
            Add(Say.Person, "stranger|traveller|traveler|newcomer|visitor", ScribeRequest.Player);
            foreach (string word in ScribeFallback.ArabicWords.Keys)
                Add(Say.Word, word, word);
            Add(Say.Filler, "word|words|sign|signs|word for|words for|sign for|signs for|word of|sign of|sign that means|that");
            Add(Say.Filler, "in village|of village|to village|on this day|it is written|so it is written|this is written|it is recorded|i write this down|i wrote this down");
            Add(Say.Day, "day #|on day #");
            Add(Say.ByDay, "by day #");
            Add(Say.And, "and|,");
            Add(Say.Stop, ".|!|;|:");
            Add(Say.From, "from|by");
            Add(Say.To, "to");
            Add(Say.With, "with");
            Add(Say.They, "they");
            Add(Say.He, "he");
            Add(Say.She, "she");
            Add(Say.His, "his food|his grain|his bread|his rations");
            Add(Say.Her, "her food|her grain|her bread|her rations");
            Add(Say.Food, "their food|their grain|food|grain|some grain|some food|bread|rations|some bread|of grain|of food");
            Add(Say.Count, "#|# villagers|# neighbours|# of them|# of #|# of villagers|# people");
            Add(Say.All, "all|all #|all # of them|all # villagers|all of them|everyone|everybody|all villagers|whole village|all of village|entire village");
            Add(Say.Most, "most|most of them|most villagers|most of villagers|most of village");
            Add(Say.Others, "others");
            Add(Say.Already, "had|have|has|had now|have now|had already|have already|by now|by then");
            Add(Say.Then, "then");
            Add(Say.Because, "because|as|since");
            Add(Say.First, "first|was first to|were first to");
            Add(Say.Last, "last|was last to|were last to");
            Add(Say.FirstWord, "first word|first sign|word first");

            Add(Say.Learn, "learned|learnt|understood|received");
            Add(Say.Teach, "taught");
            Add(Say.Taught, "was taught|were taught");
            Add(Say.Pass, "passed|went|travelled|traveled");
            Add(Say.Give, "gave");
            Add(Say.Share, "shared");
            Add(Say.Borrow, "borrowed");
            Add(Say.Complain, "complained|spoke out|made complaint|raised complaint");
            Add(Say.Work, "worked|kept working|still worked|continued to work|went to work|stayed at work|continued working|did work");
            string[] tools = { "put down", "laid down", "set down", "lay down" };
            string[] whose = { "", "his ", "her ", "their " };
            foreach (string own in whose)
            {
                Add(Say.Strike, string.Join("|", tools.Select(verb => $"{verb} {own}tools")), own.Trim());
                Add(Say.Strike, $"stopped {own}work|left {own}work|ceased {own}work", own.Trim());
                Add(Say.Strike, $"stop {own}work|leave {own}work|cease {own}work|lay {own}tools down", own.Trim(), unfinished: true);
            }
            Add(Say.Strike, "stopped working|ceased working|joined strike|were on strike|was on strike|went on strike");
            Add(Say.Strike, "join strike|stop working|go on strike", unfinished: true);
            Add(Say.Join, "joined|joined in stopping work");
            Add(Say.Join, "join", unfinished: true);
            Add(Say.Learn, "learn|understand", unfinished: true);
            Add(Say.Complain, "complain|speak out", unfinished: true);
            Add(Say.Borrow, "borrow", unfinished: true);
            Add(Say.Share, "share", unfinished: true);

            foreach (string grain in new[] { "grain", "rations", "wages", "grain wages", "wage", "grain ration", "wages of grain" })
            {
                Add(Say.NoGrain, $"{grain} did not come|{grain} did not arrive|{grain} had not come|{grain} still had not come|{grain} has not come"
                    + $"|{grain} didn't come|{grain} had not arrived|{grain} still did not come|no {grain} came|{grain} failed to come|{grain} never came");
                Add(Say.Late, $"{grain} was late|{grain} were late|late {grain}|{grain} is late|{grain} are late");
                foreach (string was in new[] { "was ", "were ", "is ", "are ", "now ", "was now ", "were now ", "was already ", "", "came " })
                    Add(Say.Late, $"{grain} {was}# days late|{grain} {was}# day late");
                Add(Say.Late, $"{grain} was day late|{grain} were day late", number: 1);
            }
            foreach (string own in whose)
                Add(Say.JarEmpty, $"{own}grain jar was empty|{own}jar was empty|{own}jar of grain was empty", own.Trim());
        }

        private void AddArabic()
        {
            Add(Say.Person, "أمون نخت الكاتب|الكاتب أمون نخت|أمنخت|أمنخت الكاتب|الكاتب أمنخت|الكاتب", "amennakht");
            Add(Say.Person, "عامل المقبرة|عامل المقابر", "tomb_worker");
            Add(Say.Person, "السقا|سقا المية", "water_carrier");
            Add(Say.Person, "الجنايني|البستاني", "gardener");
            Add(Say.Person, "الغريب", ScribeRequest.Player);
            foreach (var word in ScribeFallback.ArabicWords)
                Add(Say.Word, word.Value, word.Key);
            Add(Say.Word, "جعانين|جوعان", "hungry");
            Add(Say.Word, "كثير", "many");
            Add(Say.Word, "الماء|ماء", "water");
            Add(Say.Filler, "كلمة|كلمات|الكلمة|كلمتين|علامة|العلامة|معنى|يعني|إن|في القرية|من القرية|في البلد|من البلد|مكتوب");
            Add(Say.Day, "يوم #|اليوم #|في يوم #|في اليوم #");
            Add(Say.ByDay, "لحد يوم #|لغاية يوم #");
            Add(Say.And, "و|،|,");
            Add(Say.Stop, ".|!|؛|;|:");
            Add(Say.From, "من");
            Add(Say.To, "ل|إلى");
            Add(Say.With, "مع");
            Add(Say.Food, "أكله|أكلها|أكلهم|أكل|قمح|القمح|عيش|شوية قمح");
            Add(Say.Count, "#|# من #|# منهم|# من أهل القرية");
            Add(Say.All, "كلهم|كل أهل القرية|كل القرية");
            Add(Say.Most, "أغلبهم|معظمهم|أغلب القرية|معظم القرية");
            Add(Say.Others, "الباقيين");
            Add(Say.Already, "بقوا|بقى|كانوا|كان");
            Add(Say.Because, "عشان|علشان|لأن");
            Add(Say.First, "أول واحد|أول واحدة|أول حد|أول من");
            Add(Say.Last, "آخر واحد|آخر واحدة|آخر حد");
            Add(Say.FirstWord, "أول كلمة|أول علامة");

            Add(Say.Learn, "اتعلم|اتعلمت|اتعلموا|تعلم|تعلمت|تعلموا|فهم|فهمت|فهموا");
            Add(Say.Teach, "علم|علمت|علموا");
            Add(Say.Give, "أدى|أدت|أعطى|أعطت|ادى|ادت");
            Add(Say.Share, "قسم|قسمت|قسموا|شارك|شاركت|شاركوا");
            Add(Say.Borrow, "استلف|استلفت|استلفوا");
            Add(Say.Complain, "اشتكى|اشتكت|اشتكوا");
            Add(Say.Work, "اشتغل|اشتغلت|اشتغلوا|راح الشغل|راحت الشغل");
            foreach (string verb in new[] { "ساب", "سابت", "سابوا", "وقف", "وقفت", "وقفوا", "سايبين", "سايب", "ترك", "تركت", "تركوا" })
                Add(Say.Strike, $"{verb} الشغل|{verb} شغله|{verb} شغلها|{verb} شغلهم|{verb} العمل|{verb} عمله|{verb} عملها|{verb} عملهم");
            Add(Say.Strike, "ساب عدته|ساب أدواته|سابت أدواتها|سابوا أدواتهم|حط أدواته|نزل أدواته|بطل شغل|بطلت شغل|بطلوا شغل");

            foreach (string grain in new[] { "القمح", "الأجرة", "الأجور", "أجرة القمح", "أجور القمح", "الغلة" })
            {
                Add(Say.NoGrain, string.Join("|", new[] { "ماجاش", "ما جاش", "ماجاتش", "ما جاتش", "ماوصلش", "ما وصلش", "ماوصلتش", "ما وصلتش",
                    "لسه ماجاش", "لسه ماجاتش", "لسه ماوصلش" }.Select(verb => $"{grain} {verb}")));
                foreach (string late in new[] { "متأخر", "متأخرة", "اتأخر", "اتأخرت", "كان متأخر", "كانت متأخرة", "تأخر", "تأخرت" })
                {
                    Add(Say.Late, $"{grain} {late}|{grain} {late} # أيام|{grain} {late} # يوم");
                    Add(Say.Late, $"{grain} {late} يوم", number: 1);
                    Add(Say.Late, $"{grain} {late} يومين", number: 2);
                }
            }
            foreach (string jar in new[] { "جرة القمح", "الجرة", "جرته", "جرتها" })
                Add(Say.JarEmpty, $"{jar} فاضية|{jar} كانت فاضية|{jar} فضيت");
        }

        private void Add(Say what, string alternatives, string id = null, int number = -1, bool unfinished = false)
        {
            foreach (string alternative in alternatives.Split('|'))
            {
                string[] parts = Split(alternative).ToArray();
                if (parts.Length == 0)
                    continue;
                if (!phrases.TryGetValue(parts[0], out var list))
                    phrases[parts[0]] = list = new List<Phrase>();
                // The first meaning stays, so a villager's own name wins.
                if (list.Any(other => other.Words.SequenceEqual(parts)))
                    continue;
                list.Add(new Phrase { Words = parts, What = what, Id = id, Number = number, Unfinished = unfinished });
                words.UnionWith(parts);
            }
        }

        /// <summary>Reads a whole line. Returns null and the first thing that is not in the vocabulary when it cannot.</summary>
        public List<Said> Read(string line, out string unknown)
        {
            var tokens = Split(line);
            var result = new List<Said>();
            unknown = null;
            int at = 0;
            while (at < tokens.Count)
            {
                Phrase best = null;
                var numbers = new List<int>();
                foreach (string key in new[] { tokens[at], AnyNumber })
                    if (phrases.TryGetValue(key, out var list))
                        foreach (var phrase in list)
                            if ((best == null || phrase.Words.Length > best.Words.Length) && Fits(phrase, tokens, at, out var found))
                            {
                                best = phrase;
                                numbers = found;
                            }
                if (best == null)
                {
                    unknown = tokens[at];
                    return null;
                }
                var what = best.What;
                at += best.Words.Length;
                // "Meryt's": the word or the grain comes from her.
                if (what == Say.Person && at < tokens.Count && tokens[at] == "'s")
                {
                    what = Say.Owner;
                    at++;
                }
                result.Add(new Said(what, best.Id, best.Number >= 0 ? best.Number : numbers.Count > 0 ? numbers[0] : -1,
                    numbers.Count > 1 ? numbers[1] : -1, best.Unfinished));
            }
            return result;
        }

        private static bool Fits(Phrase phrase, List<string> tokens, int at, out List<int> numbers)
        {
            numbers = new List<int>();
            if (at + phrase.Words.Length > tokens.Count)
                return false;
            for (int i = 0; i < phrase.Words.Length; i++)
                if (phrase.Words[i] == AnyNumber && int.TryParse(tokens[at + i], out int number))
                    numbers.Add(number);
                else if (phrase.Words[i] != tokens[at + i])
                    return false;
            return true;
        }

        /// <summary>Words in one spelling, numbers as digits, and punctuation on its own. Quotes and articles are left out.</summary>
        private List<string> Split(string text)
        {
            var tokens = new List<string>();
            var word = new StringBuilder();
            void Finish()
            {
                if (word.Length > 0)
                    AddWord(word.ToString(), tokens);
                word.Clear();
            }

            for (int i = 0; i < text.Length; i++)
            {
                char letter = text[i];
                bool inWord = word.Length > 0 && i + 1 < text.Length && char.IsLetter(text[i + 1]);
                if (letter >= '\u064B' && letter <= '\u0652' || letter == '\u0640' || letter == '\u0670')
                    continue;
                if ((letter == '\'' || letter == '\u2019') && inWord)
                    word.Append('\'');
                else if (char.IsDigit(letter))
                {
                    if (word.Length > 0 && !char.IsDigit(word[0]))
                        Finish();
                    word.Append((char)('0' + (int)char.GetNumericValue(letter)));
                }
                else if (char.IsLetter(letter))
                {
                    if (word.Length > 0 && char.IsDigit(word[0]))
                        Finish();
                    word.Append(OneSpelling(char.ToLowerInvariant(letter)));
                }
                else
                {
                    Finish();
                    if (letter == '—' || letter == '–')
                        tokens.Add(".");
                    else if (!char.IsWhiteSpace(letter) && "\"'\u2018\u2019\u201C\u201D«»-".IndexOf(letter) < 0)
                        tokens.Add(letter.ToString());
                }
            }
            Finish();
            return tokens;
        }

        private static char OneSpelling(char letter) => letter switch
        {
            'أ' => 'ا', 'إ' => 'ا', 'آ' => 'ا', 'ى' => 'ي', 'ة' => 'ه', _ => letter
        };

        private void AddWord(string word, List<string> tokens)
        {
            if (!arabic && (word == "the" || word == "a" || word == "an"))
                return;
            if (word.EndsWith("'s", StringComparison.Ordinal) && word.Length > 2)
            {
                AddWord(word.Substring(0, word.Length - 2), tokens);
                tokens.Add("'s");
                return;
            }
            // Arabic writes "and" and "to" as one letter in front of the next word.
            if (arabic && words.Count > 0 && word.Length > 2 && !words.Contains(word) && !NumberWords.ContainsKey(word)
                && (word[0] == 'و' || word[0] == 'ل'))
            {
                string rest = word.Substring(1);
                string joined = word[0] == 'ل' && rest[0] == 'ل' ? "ا" + rest : rest;
                if (words.Contains(joined) || NumberWords.ContainsKey(joined))
                {
                    tokens.Add(word.Substring(0, 1));
                    word = joined;
                }
            }
            if (!NumberWords.TryGetValue(word, out int number))
            {
                tokens.Add(word);
                return;
            }
            // "twenty one" is one number.
            if (number < 10 && !arabic && tokens.Count > 0 && (tokens[tokens.Count - 1] == "20" || tokens[tokens.Count - 1] == "30"))
                tokens[tokens.Count - 1] = (int.Parse(tokens[tokens.Count - 1]) + number).ToString();
            else
                tokens.Add(number.ToString());
        }

        private static Dictionary<string, int> Numbers()
        {
            var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
            string[] english = ("one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen "
                                + "seventeen eighteen nineteen twenty").Split(' ');
            for (int i = 0; i < english.Length; i++)
                numbers[english[i]] = i + 1;
            numbers["thirty"] = 30;
            string[] arabicWords = "اتنين تلاته اربعه خمسه سته سبعه تمانيه تسعه عشره".Split(' ');
            for (int i = 0; i < arabicWords.Length; i++)
                numbers[arabicWords[i]] = i + 2;
            string[] beforeDays = "تلات اربع خمس ست سبع تمن تسع عشر".Split(' ');
            for (int i = 0; i < beforeDays.Length; i++)
                numbers[beforeDays[i]] = i + 3;
            return numbers;
        }
    }
}
