using System;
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
        /// <summary>The guest is put beside the host and not into them.</summary>
        private static readonly Vector3 GuestAside = new(1.1f, 0, -0.5f);

        /// <summary>True when the host's save cannot be put into the guest's village. Then it is not tried again and again.</summary>
        private static bool cannotFollow;

        private Coop coop;
        /// <summary>The last chapter whose main part the host has left: its own, or for the guest what the host said.</summary>
        private Chapter mainDone, hostDone;
        /// <summary>The chapter that the host's last world was in.</summary>
        private Chapter hostChapter;
        /// <summary>The "n" of the last "did" or "ask" of the guest.</summary>
        private int ack;
        /// <summary>A world that waits until the guest's villager has finished.</summary>
        private CoopWorld pending;
        private string sentWorld, heardQuestion;
        private float builtAt, sentWorldAt;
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
            sentWorld = null;
            sendNow = true;
        }

        private void TickCoop()
        {
            JoinCoop();
            if (!coop || IsReturning)
                return;
            if (Coop.IsHost)
                SendWorld();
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
            if (!coop.FriendIsHere || Now == Chapter.Title || !sendNow && Time.unscaledTime - builtAt < WorldEvery)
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
            string text = message.Write();
            // The same again after a while, in case one was lost or the guest has loaded the village anew.
            if (text == sentWorld && Time.unscaledTime - sentWorldAt < WorldAgain)
                return;
            sentWorld = text;
            sentWorldAt = Time.unscaledTime;
            coop.Send(text);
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
                if (Quests && Quests.FromFriend(did.QuestId, did.Step))
                    Touch();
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

        private void FriendAsks(JsonValue message)
        {
            string what = message["what"].AsString();
            if (what == "day" && Now == Chapter.WeAreHungry && days is { IsOver: false } && !isPassing)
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
                if (!isNew || IsReturning)
                    return;
                if (type == "did")
                    FriendDid(message);
                else
                    FriendAsks(message);
            }
            else if (Coop.IsGuest && type == "world")
                pending = CoopWorld.Parse(message);
            else if (Coop.IsGuest && type == "state")
                CatchUp((Chapter)message["chapter"].AsInt());
        }

        /// <summary>Loads the host's last save when the guest is too far from it to follow step by step.</summary>
        private void CatchUp(Chapter theirs)
        {
            if (isCatchingUp || cannotFollow || ThothHost.Store == null || IsReturning)
                return;
            // A world that still waits may say that this chapter is over. Then the story goes on without loading.
            if (!(theirs > Now + 1 || theirs == Now + 1 && hostDone < Now && !(pending?.Done >= Now) || theirs < Now - 1))
                return;
            isCatchingUp = true;
            ThothHost.Use(ThothHost.Store);
            Open(Opening.Story);
        }

        private void TakeWorld()
        {
            var villager = world.Pad.Villager;
            // Nothing changes under a conversation that waits for an answer.
            if (pending == null || villager && (villager.Brain.Now.State is MindState.Thinking or MindState.Guessing or MindState.AwaitingConfirm
                || villager.Teacher.Now.State is LessonState.Showing or LessonState.AwaitingAnswer))
                return;
            var next = pending;
            pending = null;
            if (CoopNumber.IsOld(next.Ack))
                return;
            try
            {
                Take(next);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("The host's village cannot be taken over: " + exception.Message);
            }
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
