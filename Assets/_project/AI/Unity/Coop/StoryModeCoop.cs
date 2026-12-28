using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The story of two. The host's game decides what happens, and sends its village as "world". The guest takes it over,
    /// follows from chapter to chapter, and asks the host for what only the host may do. See Website/COOP.md. In a game of
    /// one nothing here runs.
    /// </summary>
    internal sealed partial class StoryMode
    {
        private const float WorldEvery = 1, WorldAgain = 15;
        /// <summary>In characters. The server drops a world over 1 MB, so a large one goes in two or three.</summary>
        private const int WorldBudget = 600_000;
        /// <summary>The parts without drawings, which are sent again now and then in case the guest's game has drifted.</summary>
        private static readonly string[] SmallParts = { "log", "village", "quests", "days", "question" };
        /// <summary>The guest is put beside the host and not into them.</summary>
        private static readonly Vector3 GuestAside = new(1.1f, 0, -0.5f);

        /// <summary>True when the host's save cannot be put into the guest's village. Then it is not tried again and again.</summary>
        private static bool cannotFollow;

        private Coop coop;
        /// <summary>Which story this is, kept in its save. It changes when the host starts one anew. 0 in a game of one.</summary>
        private int storyMark;
        /// <summary>
        /// The host's new story is not yet where it begins: film, cards or the chapters before a chosen one. The guest hears
        /// nothing of it until its first save is out, and what they still do in the old story is not taken.
        /// </summary>
        private bool isAwaited;
        /// <summary>The last chapter whose main part the host has left: its own, or for the guest what the host said.</summary>
        private Chapter mainDone, hostDone;
        /// <summary>The chapter that the host's last world was in.</summary>
        private Chapter hostChapter;
        /// <summary>The "n" of the last "did" or "ask" of the guest.</summary>
        private int ack;
        /// <summary>A world that waits until the guest's villager has finished.</summary>
        private CoopWorld pending;
        /// <summary>What the guest has been sent, so that only what changed goes again.</summary>
        private readonly Dictionary<string, string> sentParts = new();
        private string heardQuestion, sentStep;
        /// <summary>Steps of the guest whose turn had not come here yet.</summary>
        private readonly List<(string quest, string step)> theirSteps = new();
        /// <summary>The question that is open in the host's journal, for a guest who has closed their card.</summary>
        private JournalQuestion theirQuestion;
        private float builtAt, againAt, askedAnewAt = -WorldAgain;
        private bool sendNow, answeredByFriend, answeredHere, isCatchingUp;

        /// <summary>True when the main part of this chapter is over. A guest waits for the host to say so.</summary>
        private bool IsOver(in StoryFacts facts) => Coop.IsGuest ? hostDone >= Now : progress.IsMainDone(facts);

        /// <summary>True when the friend stands with this villager or talks with them.</summary>
        private bool FriendIsAt(VillagerMind villager) => Coop.IsHost && (Coop.Instance.FriendTalksTo == villager.Brain.Profile.Id
            || Coop.Instance.Friend is { } friend
            && Vector3.ProjectOnPlane(villager.transform.position - friend.position, Vector3.up).magnitude < MeetDistance);

        private void JoinCoop()
        {
            if (ReferenceEquals(coop, Coop.Instance))
                return;
            LeaveCoop();
            coop = Coop.Instance;
            if (!coop)
                return;
            coop.Received += FromFriend;
            coop.FriendCame += SendWorldAnew;
            SendWorldAnew();
            // This village was loaded just now, and the host only sends what changes.
            if (Coop.IsGuest)
                AskHost("world");
        }

        private void LeaveCoop()
        {
            if (!ReferenceEquals(coop, null))
            {
                coop.Received -= FromFriend;
                coop.FriendCame -= SendWorldAnew;
            }
            coop = null;
        }

        private void SendWorldAnew()
        {
            // The friend may have loaded their page again, and counts from one.
            ack = 0;
            sentParts.Clear();
            sendNow = true;
        }

        private void TickCoop()
        {
            JoinCoop();
            if (!coop || IsReturning)
                return;
            if (Coop.IsHost)
            {
                TakeSteps();
                SendWorld();
            }
            else
                TakeWorld();
        }

        /// <summary>A new story is saved at once, because the guest waits for the first save.</summary>
        private void SaveForFriend()
        {
            if (!Coop.IsHost || ThothHost.Store == null)
                return;
            var (state, summary) = Save();
            ThothHost.Store.Save(state, summary);
        }

        // ---------------------------------------------------------------- The host

        private void SendWorld()
        {
            if (!coop.FriendIsHere || Now == Chapter.Title || isAwaited || !sendNow && Time.unscaledTime - builtAt < WorldEvery)
                return;
            sendNow = false;
            builtAt = Time.unscaledTime;
            var parts = Parts();
            parts.Question = Screen.Asked ?? openQuestion;
            if (parts.Question is { True: { IsConfirmed: true } })
                parts.Question = null;
            var message = new CoopWorld
            {
                Ack = ack, Chapter = Now, Done = mainDone > Chapter.Title ? mainDone : (Chapter?)null,
                More = world.HasMoreSigns, Late = world.Village.RationsLate, Passing = isPassing,
                Answer = Official ? Official.Chosen : null,
                Signs = world.Signs, Variants = world.Spreading.Variants.ToList(),
                Book = world.BookPages().Select(page => new CoopPage
                {
                    Concept = page.Concept, IsReal = page.Drawing == null, Drawing = page.Drawing
                }).ToList()
            };
            message.Take(parts);
            // When the story moves on, the guest gets everything, so that nothing is missing in the next chapter.
            string step = $"{Now} {mainDone}";
            if (step != sentStep)
            {
                sentStep = step;
                sentParts.Clear();
            }
            if (Time.unscaledTime >= againAt)
            {
                againAt = Time.unscaledTime + WorldAgain;
                Resend(SmallParts);
            }
            string text = message.Write(sentParts, WorldBudget);
            if (text == null)
                return;
            if (text.Length > 50_000)
                Debug.Log($"[Thoth AI] Sent the friend a village of {text.Length} characters.");
            coop.Send(text);
        }

        private void Resend(params string[] parts)
        {
            foreach (string part in parts)
                sentParts.Remove(part);
        }

        /// <summary>The guest did a step of a quest or wrote a line of the journal. Their lessons are taken by AIWorld.</summary>
        private void FriendDid(JsonValue message)
        {
            string kind = message["kind"].AsString();
            if (kind != CoopDid.Quest && kind != CoopDid.Journal)
                return;
            var did = CoopDid.Parse(message);
            if (kind == CoopDid.Quest)
            {
                theirSteps.Add((did.QuestId, did.Step));
                TakeSteps();
            }
            else if (did.ConfirmIn(Log))
            {
                if (Screen.Asked is { True: { IsConfirmed: true } })
                    Screen.CloseAsk();
                if (openQuestion is { True: { IsConfirmed: true } })
                    openQuestion = null;
                world.Sound.Cue("truth_feather");
                Restless();
                Touch();
            }
        }

        /// <summary>
        /// A lesson and the step after it can arrive together, before this game has seen that the lesson finished the quest in
        /// front of the step. Such a step waits here until its turn comes, and goes when its quest is over.
        /// </summary>
        private void TakeSteps()
        {
            if (!Quests || theirSteps.Count == 0)
                return;
            if (IsRunning && !CoversGame)
                Look();
            theirSteps.RemoveAll(theirs =>
            {
                if (Quests.FromFriend(theirs.quest, theirs.step))
                {
                    Touch();
                    sendNow = true;
                    return true;
                }
                return Quests.Book.All.All(quest => quest.Id != theirs.quest) || Quests.Book.StateOf(theirs.quest) != QuestState.Open
                    || theirs.step != null && Quests.Book.HasStep(theirs.quest, theirs.step);
            });
        }

        private void FriendAsks(JsonValue message)
        {
            string what = message["what"].AsString();
            if (what == "world")
                sentParts.Clear();
            else if (what == "day" && Now == Chapter.WeAreHungry && days is { IsOver: false } && !isPassing)
            {
                // The guest stands at the temple, so the gathering has begun.
                AtGathering = true;
                LetDayPass();
            }
            else if (what == "answer" && Official && Official.Chosen == null && Now == Chapter.WeAreHungry
                && Enum.TryParse(message["answer"].AsString(), out Answer answer))
            {
                Official.Decide(answer);
                answeredByFriend = true;
                Touch();
            }
        }

        // ---------------------------------------------------------------- The guest

        private static void AskHost(string what, string answer = null)
        {
            var message = new JsonText().Open('{').Name("t").Value("ask").Name("n").Value(CoopNumber.Next()).Name("what").Value(what);
            if (answer != null)
                message.Name("answer").Value(answer);
            Coop.Instance.Send(message.Close('}').ToString());
        }

        /// <summary>A choice before the official. The guest's goes to the host, and comes back in the world.</summary>
        private bool AskedTheHost(Answer answer)
        {
            // A host who has gone past the official takes no answer, so the guest chooses for themselves.
            if (!Coop.IsGuest || hostChapter > Chapter.WeAreHungry)
                return false;
            AskHost("answer", answer.ToString());
            return true;
        }

        private void FromFriend(JsonValue message)
        {
            string type = message["t"].AsString();
            if (Coop.IsHost && (type == "did" || type == "ask"))
            {
                int number = message["n"].AsInt();
                bool isNew = number != ack;
                ack = number;
                sendNow = true;
                if (!isNew || IsReturning || isAwaited)
                    return;
                // The guest's game may differ now from what it was sent, also where the host's did not change.
                Resend(SmallParts);
                if (message.Find("who") is { IsNull: false } who)
                    Resend("teachers/" + who.AsString());
                if (type == "did")
                    FriendDid(message);
                else
                    FriendAsks(message);
            }
            else if (Coop.IsGuest && type == "world")
            {
                CoopWorld next;
                try
                {
                    next = CoopWorld.Parse(message);
                }
                catch
                {
                    AskAnew();
                    throw;
                }
                // One that still waits has parts that the newer one does not bring again.
                if (pending == null)
                    pending = next;
                else
                    pending.Merge(next);
            }
            else if (Coop.IsGuest && type == "state")
                CatchUp((Chapter)message["chapter"].AsInt());
        }

        /// <summary>Loads the host's last save when the guest is too far from it to follow step by step.</summary>
        private void CatchUp(Chapter theirs)
        {
            if (isCatchingUp || cannotFollow || ThothHost.Store == null || IsReturning)
                return;
            // A host who has started a chapter from the map or the presenter's page tells another story, forwards or back.
            bool isAnother = CoopWorld.StoryOf(ThothHost.Store.Load()) != storyMark;
            // A world that still waits may say that this chapter is over. Then the story goes on without loading.
            if (!isAnother && !(theirs > Now + 1 || theirs == Now + 1 && hostDone < Now && !(pending?.Done >= Now) || theirs < Now - 1))
                return;
            isCatchingUp = true;
            ThothHost.Use(ThothHost.Store);
            Open(Opening.Story);
        }

        private void TakeWorld()
        {
            var villager = world.Pad.Villager;
            // Nothing changes under a conversation that waits for an answer.
            // One that the host made before seeing the guest's last step waits for the next one.
            if (pending == null || CoopNumber.IsOld(pending.Ack)
                || villager && (villager.Brain.Now.State is MindState.Thinking or MindState.Guessing or MindState.AwaitingConfirm
                    || villager.Teacher.Now.State is LessonState.Showing or LessonState.AwaitingAnswer))
                return;
            var next = pending;
            pending = null;
            try
            {
                Take(next);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("The host's village cannot be taken over: " + exception.Message);
                AskAnew();
            }
        }

        /// <summary>A world was lost, and its parts do not come again by themselves. Not so often that a bad one loops.</summary>
        private void AskAnew()
        {
            if (Time.unscaledTime - askedAnewAt < WorldAgain)
                return;
            askedAnewAt = Time.unscaledTime;
            AskHost("world");
        }

        private void Take(CoopWorld next)
        {
            // The later words first, because everything else may name them.
            hostChapter = next.Chapter ?? hostChapter;
            if (next.More == true)
                world.OpenMoreSigns();
            world.TakeSigns(next.Signs, next.Variants);
            if (next.HasDays)
                days ??= new StoryDays(world.Village.Society, Log);
            var parts = Parts();
            int day = world.Village.Society.Day;
            // What comes from the host does not count as something that this player did.
            var (since, wasStuck) = (goalSince, stuck);
            next.Apply(parts);
            goalSince = since;
            stuck = wasStuck;
            checkAt = 0;
            if (next.Late is { } late && late != world.Village.RationsLate)
                world.Village.RationsLate = late;
            if (days != null && world.Village.Society.Day != day)
            {
                world.Sound.Cue("a_day_passes");
                world.Village.ShowDay();
                if (days.IsOver)
                {
                    arrivedLate = true;
                    StartCoroutine(world.Village.ShowGathering());
                }
            }
            isPassing = next.Passing ?? isPassing;
            if (next.HasQuestion)
                TakeQuestion(parts.Question);
            if (next.Book != null)
                foreach (var page in next.Book.Where(page => page.IsReal || page.Drawing != null))
                    world.TakePage(page.Concept, page.IsReal ? null : page.Drawing);
            if (next.Answer is { } answer && Official && Official.Chosen == null)
            {
                if (IsWithOfficial)
                    Official.Decide(answer);
                else
                    Official.Return(answer, false, Log);
                answeredByFriend = true;
            }
            if (next.Done is { } done && done > hostDone)
                hostDone = done;
        }

        /// <summary>The journal asks both, and it is the host's journal.</summary>
        private void TakeQuestion(JournalQuestion question)
        {
            theirQuestion = question;
            if (question == null)
            {
                openQuestion = null;
                heardQuestion = null;
                // After a right answer of their own, the card closes by itself in a moment.
                if (Screen.Asked != null && !answeredHere)
                    Screen.CloseAsk();
                return;
            }
            var line = question.True;
            string key = $"{question.Villager} {question.Day} {line.Kind} {line.Who} {line.Concept} {line.Action}";
            if (key == heardQuestion)
                return;
            heardQuestion = key;
            answeredHere = wasAsked = false;
            if (Now == Chapter.WeAreHungry)
                Screen.Ask(question);
            else
                openQuestion = question;
        }
    }
}
