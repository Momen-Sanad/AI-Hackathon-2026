using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Thoth.AI
{
    /// <summary>What Ma'at says about one line.</summary>
    public sealed class Verdict
    {
        public bool Passed => Reason == null;
        /// <summary>Why the line may not be shown, or null when it may.</summary>
        public string Reason { get; }
        /// <summary>The cited events the line really tells, in the order of the game. Empty when it did not pass.</summary>
        public IReadOnlyList<string> Events { get; }

        internal Verdict(string reason, IReadOnlyList<string> events)
        {
            Reason = reason;
            Events = events;
        }
    }

    /// <summary>
    /// Ma'at weighs every line before it is shown. She reads it phrase by phrase, turns each sentence into claims (who did
    /// what, to whom, with which word, on which day, and how many), and lets it pass only when a cited event proves each
    /// claim. A word she does not know is a claim she cannot check, so that line does not pass either. No model is
    /// involved: the same line always gets the same answer.
    /// </summary>
    public sealed class MaatVerifier
    {
        public const int MaxEnglish = 160, MaxArabic = 130;

        // The vocabulary would stop these too. They are listed so that the reason is clear, and stays if the vocabulary grows.
        private static readonly Regex Forbidden = new Regex(
            @"\b(famine|starv|drought|plague|revolution|revolt|rebel|uprising|riot|overthr|king\b|kings\b|pharaoh|ramesses|ramses|ptolemy|rosetta"
            + @"|kill|murder|died|death|war\b|slave)|مجاع|ثور[ةه]|تمرد|انقلاب|الملك|فرعون|رمسيس|بطليموس|رشيد|قتل|حرب|عبيد",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private readonly ScribeRequest request;
        private readonly ScribeVocabulary english;
        private readonly ScribeVocabulary arabic;

        public MaatVerifier(ScribeRequest request)
        {
            this.request = request ?? throw new ArgumentNullException(nameof(request));
            english = new ScribeVocabulary(request, arabic: false);
            arabic = new ScribeVocabulary(request, arabic: true);
        }

        public Verdict CheckEnglish(string line, IEnumerable<string> events) => Check(line, events, english, MaxEnglish);

        public Verdict CheckArabic(string line, IEnumerable<string> events) => Check(line, events, arabic, MaxArabic);

        private Verdict Check(string line, IEnumerable<string> ids, ScribeVocabulary vocabulary, int longest)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(line))
                    throw new Lie("the line is empty");
                if (line.Length > longest)
                    throw new Lie($"the line is longer than {longest} letters");
                var claim = Forbidden.Match(line);
                if (claim.Success)
                    throw new Lie($"forbidden claim: {claim.Value}");
                var cited = new List<ScribeEvent>();
                foreach (string id in (ids ?? Enumerable.Empty<string>()).Distinct())
                    cited.Add(request.Find(id) ?? throw new Lie($"there is no event {id}"));
                if (cited.Count == 0)
                    throw new Lie("the line names no event");
                var said = vocabulary.Read(line, out string unknown);
                if (said == null)
                    throw new Lie($"\"{unknown}\" is a word Ma'at cannot check");
                var proof = new Weighing(request, cited).Weigh(said);
                return new Verdict(null, request.Events.Where(proof.Contains).Select(item => item.Id).ToList());
            }
            catch (Lie lie)
            {
                return new Verdict(lie.Message, Array.Empty<string>());
            }
        }

        private sealed class Lie : Exception
        {
            public Lie(string reason) : base(reason)
            {
            }
        }

        /// <summary>Somebody in a sentence, or a number of people.</summary>
        private sealed class Someone
        {
            public string Id;
            public Say Kind;
            public int Number;
            public int OutOf;
            /// <summary>From, To or With, or Person for nothing in front.</summary>
            public Say Before = Say.Person;
            public bool AfterAnd;
        }

        private sealed class Claim
        {
            public Say Verb;
            public List<Someone> Subjects;
            public readonly List<Someone> Objects = new List<Someone>();
            public readonly List<string> Words = new List<string>();
            public int? Day;
            public bool DayIsItsOwn, UpToDay, First, Last, FirstWord, Food, JoinsOthers;
            /// <summary>"his" or "her" in front of the tools or the grain, or null.</summary>
            public string Owner;
        }

        /// <summary>Reads one line from left to right. Every phrase has to end up in a claim, and every claim needs its proof.</summary>
        private sealed class Weighing
        {
            private readonly ScribeRequest request;
            private readonly List<ScribeEvent> cited;
            private readonly HashSet<ScribeEvent> proof = new HashSet<ScribeEvent>();
            private readonly List<int> daysInOrder = new List<int>();
            private readonly List<(Say what, int number, string owner, int? day, bool isReason)> aboutGrain =
                new List<(Say, int, string, int?, bool)>();
            
            private Claim claim;
            private int? day;
            private bool upToDay, upToNow, first, last, firstWord, then, dayWaits, because;

            private Say? pronoun;
            private bool and;
            private Say before = Say.Person;
            private List<Someone> waiting = new List<Someone>();
            private List<string> waitingWords = new List<string>();
            private List<Someone> lastSubjects;

            public Weighing(ScribeRequest request, List<ScribeEvent> cited)
            {
                this.request = request;
                this.cited = cited;
            }

            public HashSet<ScribeEvent> Weigh(List<Said> line)
            {
                for (int i = 0; i < line.Count; i++)
                {
                    var next = i + 1 < line.Count ? line[i + 1].What : Say.Stop;
                    Hear(line[i], next);
                }
                EndSentence();
                if (dayWaits)
                    throw new Lie("it names a day on which nothing happens");
                foreach (var (what, number, owner, when, isReason) in aboutGrain)
                    WeighGrain(what, number, owner, when, isReason);
                if (proof.Count == 0)
                    throw new Lie("the line tells none of its events");
                if (then && daysInOrder.Zip(daysInOrder.Skip(1), (a, b) => a >= b).Any(wrong => wrong))
                    throw new Lie("the order is wrong");
                return proof;
            }

            private void Hear(Said said, Say next)
            {
                if (before != Say.Person && said.What != Say.Person && said.What != Say.Owner && said.What != Say.Others)
                    throw new Lie("it is not clear who is meant");
                switch (said.What)
                {
                    case Say.Stop:
                        EndSentence();
                        break;
                    case Say.And:
                        and = true;
                        return;
                    case Say.Day:
                    case Say.ByDay:
                        HearDay(said.Number, said.What == Say.ByDay);
                        return;
                    case Say.From:
                    case Say.To:
                    case Say.With:
                        before = said.What;
                        return;
                    case Say.Person:
                    case Say.Owner:
                    case Say.Count:
                    case Say.All:
                    case Say.Most:
                        HearSomeone(said);
                        break;
                    case Say.They:
                    case Say.He:
                    case Say.She:
                        if (pronoun != null || waiting.Count > 0)
                            throw new Lie("it is not clear who is meant");
                        pronoun = said.What;
                        break;
                    case Say.Others:
                        if (claim == null || claim.Verb != Say.Join && claim.Verb != Say.Strike)
                            throw new Lie("it is not clear who the others are");
                        claim.JoinsOthers = true;
                        before = Say.Person;
                        break;
                    case Say.Word:
                        (claim != null && waiting.Count == 0 ? claim.Words : waitingWords).Add(said.Id);
                        break;
                    case Say.FirstWord:
                        if (claim == null)
                            firstWord = true;
                        else
                            claim.FirstWord = true;
                        break;
                    case Say.Food:
                    case Say.His:
                    case Say.Her:
                        if (claim == null)
                            throw new Lie("it does not say what happened to the grain");
                        claim.Food = true;
                        if (said.What != Say.Food)
                            claim.Owner = said.What == Say.Her ? "her" : "his";
                        break;
                    case Say.First:
                        first = true;
                        break;
                    case Say.Last:
                        last = true;
                        break;
                    case Say.Already:
                        upToNow = true;
                        return;
                    case Say.Then:
                        if (next == Say.Late || next == Say.NoGrain || next == Say.JarEmpty)
                            throw new Lie("the order is wrong");
                        then = true;
                        break;
                    case Say.Because:
                        // The only reasons the game knows are about grain. "Because Meryt asked" would be an invention.
                        if (next != Say.Late && next != Say.NoGrain && next != Say.JarEmpty)
                            throw new Lie("the reason is not in the events");
                        because = true;
                        break;
                    case Say.NoGrain:
                    case Say.Late:
                    case Say.JarEmpty:
                        aboutGrain.Add((said.What, said.Number, said.Id, claim?.Day ?? day, because));
                        because = false;
                        dayWaits = false;
                        break;
                    case Say.Filler:
                        break;
                    default:
                        HearVerb(said);
                        break;
                }
                and = false;
            }

            private void HearDay(int number, bool upTo)
            {
                if (dayWaits)
                    throw new Lie("it names a day on which nothing happens");
                if (claim != null && and)
                    Finish();
                if (claim != null)
                {
                    if (claim.DayIsItsOwn)
                        throw new Lie("one deed has two days");
                    claim.Day = number;
                    claim.DayIsItsOwn = true;
                    claim.UpToDay = upTo;
                }
                else
                    dayWaits = true;
                day = number;
                upToDay = upTo;
            }

            private void HearSomeone(Said said)
            {
                var someone = new Someone
                {
                    Id = said.Id, Kind = said.What == Say.Owner ? Say.Person : said.What, Number = said.Number, OutOf = said.OutOf,
                    Before = said.What == Say.Owner ? Say.From : before, AfterAnd = and
                };
                // "with Meryt and the gardener": the word in front counts for both.
                var list = claim != null ? claim.Objects : waiting;
                if (and && someone.Before == Say.Person && list.Count > 0)
                    someone.Before = list[list.Count - 1].Before;
                list.Add(someone);
                before = Say.Person;
            }

            private void HearVerb(Said said)
            {
                if (said.Unfinished && !first && !last)
                    throw new Lie("it only says what somebody might do");
                var subjects = waiting;
                bool joinedByAnd = and;
                if (claim != null)
                {
                    // "Meryt taught Amennakht and the tomb worker joined": the last one named starts the new deed.
                    var newcomer = claim.Objects.LastOrDefault();
                    if (pronoun == null && !joinedByAnd && newcomer != null && newcomer.AfterAnd)
                    {
                        claim.Objects.Remove(newcomer);
                        newcomer.Before = Say.Person;
                        subjects = new List<Someone> { newcomer };
                    }
                    Finish();
                }
                if (subjects.Count == 0)
                {
                    if (pronoun != null)
                        subjects = Meant(pronoun.Value);
                    else if (joinedByAnd && lastSubjects != null)
                        subjects = lastSubjects;
                    else if (said.What != Say.Pass)
                        throw new Lie("it does not say who did it");
                }
                else if (pronoun != null)
                    throw new Lie("it is not clear who is meant");
                claim = new Claim
                {
                    Verb = said.What, Subjects = subjects, Day = day, UpToDay = upToDay || upToNow, First = first, Last = last,
                    FirstWord = firstWord, Owner = string.IsNullOrEmpty(said.Id) ? null : said.Id
                };
                claim.Words.AddRange(waitingWords);
                waiting = new List<Someone>();
                waitingWords = new List<string>();
                pronoun = null;
                first = last = firstWord = upToNow = dayWaits = false;
            }

            private List<Someone> Meant(Say word)
            {
                bool fits = lastSubjects != null && lastSubjects.Count > 0 && (word == Say.They
                    ? lastSubjects.Count > 1 || lastSubjects[0].Kind != Say.Person
                    : lastSubjects.Count == 1 && lastSubjects[0].Kind == Say.Person && lastSubjects[0].Id != ScribeRequest.Player
                      && lastSubjects[0].Id == "meryt" == (word == Say.She));
                return fits ? lastSubjects : throw new Lie("it is not clear who is meant");
            }

            private void EndSentence()
            {
                Finish();
                if (waiting.Count > 0 || waitingWords.Count > 0 || pronoun != null || first || last || firstWord
                    || before != Say.Person)
                    throw new Lie("it names something without saying what happened");
                upToNow = false;
                and = false;
            }

            private void Finish()
            {
                if (claim == null)
                    return;
                Prove(claim);
                lastSubjects = claim.Subjects.Count > 0 ? claim.Subjects : null;
                claim = null;
            }

            private void Prove(Claim deed)
            {
                List<Someone> who = deed.Subjects, target = new List<Someone>();
                var verb = deed.Verb;
                if ((verb == Say.Give || verb == Say.Share) && deed.Words.Count > 0)
                    verb = Say.Teach;
                else if (verb == Say.Give)
                    verb = deed.Food ? Say.Share : throw new Lie("it does not say what was given");
                if (verb != Say.Pass && deed.Subjects.Any(person => person.Before != Say.Person))
                    throw new Lie("it is not clear who did it");
                if (deed.JoinsOthers && verb != Say.Join && verb != Say.Strike)
                    throw new Lie("it is not clear who the others are");
                if (deed.Food && verb != Say.Share && verb != Say.Borrow)
                    throw new Lie("it says something about grain that did not happen");

                string[] actions;
                switch (verb)
                {
                    case Say.Learn:
                    case Say.Taught:
                        actions = new[] { ScribeEvent.Understood, ScribeEvent.TaughtBy };
                        target = Only(deed.Objects, Say.From);
                        break;
                    case Say.Teach:
                        actions = new[] { ScribeEvent.Understood, ScribeEvent.TaughtBy };
                        target = deed.Subjects;
                        who = Only(deed.Objects, Say.Person, Say.To, deed.Verb == Say.Share ? Say.With : Say.To);
                        if (who.Count == 0)
                            throw new Lie("it does not say who learned");
                        break;
                    case Say.Pass:
                        actions = new[] { ScribeEvent.TaughtBy, ScribeEvent.Understood };
                        if (deed.Words.Count == 0)
                            throw new Lie("it does not say what was passed on");
                        if (deed.Subjects.Count > 0)
                        {
                            target = Only(deed.Subjects, Say.Person);
                            who = Only(deed.Objects, Say.To);
                        }
                        else
                        {
                            Only(deed.Objects, Say.From, Say.To);
                            target = deed.Objects.Where(person => person.Before == Say.From).ToList();
                            who = deed.Objects.Where(person => person.Before == Say.To).ToList();
                        }
                        if (who.Count == 0 || target.Count == 0)
                            throw new Lie("it does not say who learned from whom");
                        break;
                    case Say.Share:
                        actions = new[] { ScribeEvent.SharesFood };
                        target = Only(deed.Objects, Say.Person, Say.With, Say.To);
                        break;
                    case Say.Borrow:
                        actions = new[] { ScribeEvent.BorrowsGrain };
                        target = Only(deed.Objects, Say.From);
                        break;
                    case Say.Complain:
                        actions = new[] { ScribeEvent.Complains };
                        Only(deed.Objects);
                        break;
                    case Say.Work:
                        actions = new[] { ScribeEvent.Works };
                        Only(deed.Objects);
                        break;
                    default:
                        actions = new[] { ScribeEvent.JoinsStrike };
                        ProveJoined(deed, Only(deed.Objects, Say.Person, Say.With));
                        break;
                }
                if (deed.Words.Count > 0 && actions[0] != ScribeEvent.Understood && actions[0] != ScribeEvent.TaughtBy)
                    throw new Lie("it speaks of a word nobody learned there");
                if (deed.Owner == "his" || deed.Owner == "her")
                {
                    var owners = verb == Say.Borrow ? target : who;
                    if (owners.Count != 1 || owners[0].Kind != Say.Person || owners[0].Id == "meryt" != (deed.Owner == "her"))
                        throw new Lie("it is not clear whose it was");
                }
                if (target.Any(person => person.Kind != Say.Person))
                    throw new Lie("it is not clear who is meant");

                bool Fits(ScribeEvent item) => actions.Contains(item.Action)
                                               && (deed.Day == null || (deed.UpToDay ? item.Day <= deed.Day : item.Day == deed.Day));
                var found = who.Any(person => person.Kind != Say.Person)
                    ? ProveNumber(deed, who, target, Fits)
                    : ProvePeople(deed, who, target, Fits);

                if (deed.First || deed.FirstWord)
                    ProveFirst(deed, actions, found);
                if (deed.Last)
                    ProveLast(actions, found);
                proof.UnionWith(found);
                daysInOrder.Add(found.Max(item => item.Day));
            }

            private List<ScribeEvent> ProvePeople(Claim deed, List<Someone> who, List<Someone> target, Func<ScribeEvent, bool> fits)
            {
                var found = new List<ScribeEvent>();
                foreach (string person in who.Select(item => item.Id))
                foreach (string other in target.Select(item => item.Id).DefaultIfEmpty(null))
                foreach (string word in deed.Words.DefaultIfEmpty(null))
                {
                    var proofs = cited.Where(item => fits(item) && item.Who == person && (other == null || item.Target == other)
                                                     && (word == null || item.Word == word)).ToList();
                    if (proofs.Count == 0)
                        throw new Lie($"no cited event says that about {person}"
                                      + (other == null ? "" : $" and {other}") + (word == null ? "" : $" and \"{word}\"")
                                      + (deed.Day == null ? "" : $" on day {deed.Day}"));
                    found.AddRange(proofs);
                }
                return found;
            }

            /// <summary>"Three of the five", "most", "all": counted in the whole game, and every one of them has to be cited.</summary>
            private List<ScribeEvent> ProveNumber(Claim deed, List<Someone> who, List<Someone> target, Func<ScribeEvent, bool> fits)
            {
                if (who.Count != 1 || target.Count > 0 || deed.Words.Count > 0)
                    throw new Lie("the number cannot be checked");
                var number = who[0];
                var found = cited.Where(fits).ToList();
                if (deed.Day == null && found.Count > 0)
                {
                    // Without a day the number means everybody until the last one who is cited.
                    int until = found.Max(item => item.Day);
                    fits = Until(fits, until);
                }
                int citedPeople = found.Select(item => item.Who).Distinct().Count();
                int people = request.Events.Where(fits).Select(item => item.Who).Distinct().Count();
                int village = request.Villagers.Count;
                bool right = citedPeople == people && people > 0 && (number.OutOf < 0 || number.OutOf == village);
                if (number.Kind == Say.All)
                    right &= people == village && (number.Number < 0 || number.Number == village);
                else if (number.Kind == Say.Most)
                    right &= people > village / 2.0;
                else
                    right &= number.Number == people;
                return right ? found : throw new Lie($"the number is wrong: {people} of {village}, and {citedPeople} are cited");
            }

            private static Func<ScribeEvent, bool> Until(Func<ScribeEvent, bool> fits, int until) => item => fits(item) && item.Day <= until;

            private void ProveJoined(Claim deed, List<Someone> joined)
            {
                var strikes = cited.Where(item => item.Action == ScribeEvent.JoinsStrike
                                                  && (deed.Day == null || item.Day <= deed.Day)).ToList();
                foreach (var person in joined)
                {
                    var earlier = strikes.Where(item => item.Who == person.Id).ToList();
                    if (person.Kind != Say.Person || earlier.Count == 0)
                        throw new Lie($"no cited event says that {person.Id ?? "they"} had stopped work");
                    proof.UnionWith(earlier);
                }
                if (deed.JoinsOthers && request.Strikers(deed.Day ?? int.MaxValue)
                        .All(item => deed.Subjects.Any(person => person.Id == item.Who)))
                    throw new Lie("nobody else had stopped work");
            }

            private void ProveFirst(Claim deed, string[] actions, List<ScribeEvent> found)
            {
                if (deed.FirstWord && deed.Words.Count == 0)
                    throw new Lie("it does not say which word came first");
                var earliest = found.Min(item => item.Day);
                var rivals = request.Events.Where(item => actions.Contains(item.Action) && !found.Contains(item) && item.Day <= earliest);
                if (deed.FirstWord)
                {
                    // The first word is the first in the list: words can be learned on the same day.
                    var start = request.Events.First(item => item.IsLearning);
                    if (deed.Words.Distinct().Count() != 1 || start.Word != deed.Words[0])
                        throw new Lie("that was not the first word");
                    if (!deed.First)
                        return;
                }
                if (deed.Words.Count > 0)
                    rivals = rivals.Where(item => deed.Words.Contains(item.Word));
                if (rivals.Any(item => found.All(own => own.Who != item.Who) || item.Day < earliest) || found.Any(item => item.Day != earliest))
                    throw new Lie("somebody else was first");
            }

            private void ProveLast(string[] actions, List<ScribeEvent> found)
            {
                var everybody = request.Strikers(int.MaxValue);
                if (actions[0] != ScribeEvent.JoinsStrike || everybody.Count != request.Villagers.Count
                    || everybody.Where(item => item.Day == everybody.Max(other => other.Day)).Any(item => !found.Contains(item))
                    || found.Any(item => item.Day != everybody.Max(other => other.Day)))
                    throw new Lie("somebody else was last");
            }

            private void WeighGrain(Say what, int number, string owner, int? when, bool isReason)
            {
                if (when == null)
                {
                    // No day is named, so the rest of the line has to give one.
                    var days = (proof.Count > 0 ? proof : new HashSet<ScribeEvent>(cited)).Select(item => item.Day).Distinct().ToList();
                    if (days.Count != 1)
                        throw new Lie("it is not clear on which day the grain was late");
                    when = days[0];
                }
                if (what == Say.JarEmpty)
                {
                    if (!proof.Any(item => item.Day == when && item.Reason == "the grain jar is empty"
                                           && (owner != "his" || item.Who != "meryt") && (owner != "her" || item.Who == "meryt")))
                        throw new Lie("no cited event says that the jar was empty");
                    return;
                }
                int late = request.DaysLate(when.Value);
                if (late == 0)
                    throw new Lie("the grain was not late on that day");
                if (number >= 0 && number != late)
                    throw new Lie($"the grain was {late} days late, not {number}");
                // "Because the grain was late" is only true of a deed whose own reason says so.
                if (isReason && (proof.Count == 0 || proof.Any(item => item.Reason == null || !item.Reason.Contains("late"))))
                    throw new Lie("the events give another reason");
                proof.UnionWith(cited.Where(item => item.Action == ScribeEvent.WagesLate && item.Day == when));
            }

            private static List<Someone> Only(List<Someone> people, params Say[] allowed) =>
                people.All(person => allowed.Contains(person.Before)) ? people : throw new Lie("it is not clear who did what to whom");
        }
    }
}
