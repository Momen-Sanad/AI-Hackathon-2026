using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// A game of two. Null in a game of one, and then nothing of it exists. It stays when the village loads again, so whoever
    /// listens to it has to stop listening when their scene goes (OnDestroy).
    /// </summary>
    [DefaultExecutionOrder(100)]
    internal sealed class Coop : MonoBehaviour
    {
        private const float MovingEvery = 0.1f, StillEvery = 2f;
        private const int MessagesPerFrame = 64;

        internal static Coop Instance { get; private set; }
        internal static bool IsOn => Instance;
        internal static bool IsHost => Instance && Instance.link.IsHost;
        internal static bool IsGuest => Instance && !Instance.link.IsHost;

        private ICoopLink link;
        private AIWorld world;
        private CoopAvatar avatar;
        private string myTalk;
        private Vector3 sentPlace;
        private float sentYaw, sentSpeed, sentAt = -10;
        private bool sentBusy;

        /// <summary>The other player's name, or null before there was one.</summary>
        internal string FriendName { get; private set; }
        internal bool FriendIsHere { get; private set; }
        /// <summary>Their page is hidden for the moment.</summary>
        internal bool FriendIsAway { get; private set; }
        /// <summary>The friend in the village. Null while not shown.</summary>
        internal Transform Friend => avatar && avatar.IsShown ? avatar.transform : null;
        /// <summary>The ID of the villager the friend is busy with, or null.</summary>
        internal string FriendTalksTo { get; private set; }
        internal bool FriendIsBusy { get; private set; }
        private string leftVillager;
        private float leftAt;
        /// <summary>What the HUD has not shown yet.</summary>
        internal Queue<StoryText> News { get; } = new();

        internal event Action TalkChanged, FriendCame, FriendLeft;
        /// <summary>did, ask, scene, world and state: what concerns the story and the villagers.</summary>
        internal event Action<JsonValue> Received;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            Instance = null;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (BrowserLink.IsThere)
                Use(new BrowserLink());
#endif
        }

        /// <summary>Starts a game of two over this link. Null ends it.</summary>
        internal static void Use(ICoopLink link)
        {
            if (Instance)
            {
                var old = Instance;
                Instance = null;
                old.Leave();
                if (Application.isPlaying)
                    Destroy(old.gameObject);
                else
                    DestroyImmediate(old.gameObject);
            }
            if (link == null)
                return;
            var coop = new GameObject("ThothCoop").AddComponent<Coop>();
            DontDestroyOnLoad(coop.gameObject);
            coop.link = link;
            Instance = coop;
            // A window without focus would pause, and the friend would see nothing move.
            Application.runInBackground = true;
        }

        private void Leave()
        {
            if (avatar)
                Destroy(avatar.gameObject);
            if (world && world.transform.Find("Friend HUD") is { } hud)
                Destroy(hud.gameObject);
        }

        internal void Send(string text)
        {
            try
            {
                link.Send(text);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Nothing reached the other player: " + exception.Message);
            }
        }

        /// <summary>I begin or end to talk with a villager. Meanwhile the friend leaves them alone.</summary>
        internal void Talk(string villager, bool on)
        {
            if (on)
                myTalk = villager;
            else if (myTalk == villager)
                myTalk = null;
            var message = Message("talk").Name("who").Value(villager).Name("on").Value(on);
            Send(message.Close('}').ToString());
        }

        /// <summary>
        /// True for a moment after the friend stopped talking with this villager. What they taught may still be on its way, and
        /// a lesson of the guest would send back a mind without it.
        /// </summary>
        internal bool JustTalkedWith(string villager) => leftVillager == villager && Time.unscaledTime - leftAt < 1.5f;

        /// <summary>A short line about what the friend did.</summary>
        internal void Say(StoryText news)
        {
            if (news == null)
                return;
            while (News.Count >= 4)
                News.Dequeue();
            News.Enqueue(news);
        }

        private static JsonText Message(string type) => new JsonText().Open('{').Name("t").Value(type);

        private void Update()
        {
            var now = AIWorld.Instance;
            // A saved game has to stand in the village before anything may change it.
            if (!now || !now.Player || !now.Story || now.Story.IsReturning)
                return;
            if (!ReferenceEquals(now, world))
            {
                Enter(now);
                // Everything in the village starts first, and only then the messages come.
                return;
            }
            for (int i = 0; i < MessagesPerFrame; i++)
            {
                string text = link.Next();
                if (string.IsNullOrEmpty(text) || !Read(text))
                    break;
            }
            SendPlace();
        }

        private void Enter(AIWorld entered)
        {
            world = entered;
            if (myTalk != null)
                Talk(myTalk, false);
            avatar = CoopAvatar.Create(world, this);
            CoopHud.Create(world, this);
            sentAt = -10;
        }

        /// <returns>False when nothing more should be read in this frame.</returns>
        private bool Read(string text)
        {
            try
            {
                var message = JsonValue.Parse(text, "coop");
                string type = message["t"].AsString();
                switch (type)
                {
                    case "pos":
                        // One that was on its way when the friend left shows nobody.
                        if (!FriendIsHere)
                            break;
                        FriendIsBusy = message.Find("busy")?.AsBool() ?? false;
                        avatar.Move(new Vector3((float)message["x"].AsDouble(), (float)message["y"].AsDouble(), (float)message["z"].AsDouble()),
                            (float)message["r"].AsDouble());
                        if (IsGuest && message.Find("h") is { IsNull: false } hour)
                            TakeHour((float)hour.AsDouble());
                        break;
                    case "room":
                        if (message.Find("friend") is { IsNull: false } there)
                            Arrive(there.AsString(), anew: false);
                        else
                            Gone(null);
                        break;
                    case "friend":
                        string name = message.Find("name") is { IsNull: false } called ? called.AsString() : FriendName;
                        if (message["on"].AsBool())
                            Arrive(name, anew: true);
                        else
                            Gone(message.Find("why")?.AsString());
                        break;
                    case "away":
                        FriendIsAway = message["on"].AsBool();
                        break;
                    case "talk":
                        string who = message["who"].AsString();
                        if (message["on"].AsBool())
                            FriendTalksTo = who;
                        else if (FriendTalksTo == who)
                        {
                            FriendTalksTo = null;
                            (leftVillager, leftAt) = (who, Time.unscaledTime);
                        }
                        Raise(TalkChanged);
                        break;
                    case "no":
                        Say(Refusal(message["why"].AsString()));
                        break;
                    case "did":
                        Tell(message);
                        Pass(message);
                        break;
                    case "ask":
                    case "scene":
                    case "world":
                        Pass(message);
                        break;
                    case "state":
                        Pass(message);
                        // It may load the village again. What comes after it is for the new one.
                        return false;
                    default:
                        Debug.Log("A message of an unknown kind from the other player: " + type);
                        break;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("A message from the other player cannot be read: " + exception.Message);
            }
            return true;
        }

        /// <param name="anew">
        /// The friend joined. They may be here already, when their page was loaded again: then it counts as a new join too.
        /// </param>
        private void Arrive(string name, bool anew)
        {
            bool isNew = !FriendIsHere;
            // Something of what the guest sent may have been lost, and a host that loaded anew counts from nothing.
            if (!link.IsHost)
                CoopNumber.Forget();
            FriendName = name;
            FriendIsHere = true;
            FriendIsAway = false;
            // What the other needs to know is sent again, also when only my own connection was made anew.
            sentAt = -10;
            if (myTalk != null)
                Talk(myTalk, true);
            if (isNew)
                Say(CoopHud.Line("{name} is with you now", "{name} معاك دلوقتي", name));
            else if (!anew)
                return;
            // A page that was loaded again talks with nobody. One that only connected again says it once more.
            else if (FriendTalksTo != null)
            {
                FriendTalksTo = null;
                Raise(TalkChanged);
            }
            Raise(FriendCame);
        }

        private void Gone(string why)
        {
            if (!FriendIsHere)
                return;
            FriendIsHere = false;
            FriendIsAway = false;
            FriendIsBusy = false;
            avatar.Hide();
            Say(why == "left"
                ? CoopHud.Line("{name} left the game", "{name} خرج من اللعبة", FriendName)
                : CoopHud.Line("The connection to {name} was lost", "الاتصال مع {name} اتقطع", FriendName));
            if (FriendTalksTo != null)
            {
                FriendTalksTo = null;
                Raise(TalkChanged);
            }
            Raise(FriendLeft);
        }

        private void Tell(JsonValue did)
        {
            string kind = did["kind"].AsString();
            if (kind == "quest")
                Say(CoopHud.Line("{name} did a step of a task", "{name} عمل خطوة في المهمة", FriendName));
            if (kind != "taught" && kind != "read")
                return;
            string who = did["who"].AsString(), id = did["concept"].AsString();
            var villager = world.Minds.FirstOrDefault(mind => mind.Brain.Profile.Id == who);
            var concept = world.Concepts.FirstOrDefault(item => item.Id == id);
            if (!villager || concept == null)
                return;
            var line = kind == "taught"
                ? CoopHud.Line("{name} taught {villager} “{word}”", "{name} علّم {villager} كلمة «{word}»", FriendName)
                : CoopHud.Line("{name} learned “{word}” from {villager}", "{name} اتعلم كلمة «{word}» من {villager}", FriendName);
            var name = villager.Brain.Profile.Name;
            Say(line.With(("villager", new StoryText(name, name)), ("word", new StoryText(concept.English, concept.Arabic))));
        }

        private static StoryText Refusal(string why) => why switch
        {
            "no_room" => new StoryText("There is no game with that code", "مفيش لعبة بالكود ده"),
            "full" => new StoryText("That game has two players already", "اللعبة دي فيها اتنين خلاص"),
            "signed_out" => new StoryText("Please sign in again", "سجّل دخولك تاني"),
            "too_many" => new StoryText("Too many tries. Wait a little.", "محاولات كتير. استنى شوية."),
            _ => new StoryText("This page cannot connect", "الصفحة دي مش قادرة تتصل")
        };

        private void Pass(JsonValue message)
        {
            if (Received == null)
                return;
            foreach (Action<JsonValue> listener in Received.GetInvocationList())
                try
                {
                    listener(message);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
        }

        private static void Raise(Action happened)
        {
            if (happened == null)
                return;
            foreach (Action listener in happened.GetInvocationList())
                try
                {
                    listener();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
        }

        /// <summary>Both screens show the same time of day. Small differences are left alone, so that nothing jumps.</summary>
        private void TakeHour(float theirs)
        {
            if (!world.Village || world.Village.Hour < 0)
                return;
            if (Mathf.Abs(Mathf.Repeat(theirs - world.Village.Hour + 0.5f, 1) - 0.5f) > 0.03f)
                world.Village.Hour = theirs;
        }

        private void SendPlace()
        {
            if (!FriendIsHere)
                return;
            var player = world.Player;
            var place = player.position;
            float yaw = player.eulerAngles.y;
            float speed = player.TryGetComponent<NavMeshAgent>(out var agent) ? agent.velocity.magnitude : 0;
            bool busy = world.Pad.IsOpen || world.Story.CoversGame;
            // The last step of a walk is sent at once too, so that the friend sees them stop.
            bool changed = speed > 0.05f || sentSpeed > 0.05f || busy != sentBusy
                || (place - sentPlace).sqrMagnitude > 0.0004f || Mathf.Abs(Mathf.DeltaAngle(yaw, sentYaw)) > 2;
            if (Time.unscaledTime - sentAt < (changed ? MovingEvery : StillEvery))
                return;
            (sentAt, sentPlace, sentYaw, sentSpeed, sentBusy) = (Time.unscaledTime, place, yaw, speed, busy);
            var message = Message("pos")
                .Name("x").Value(Math.Round(place.x, 2)).Name("y").Value(Math.Round(place.y, 2)).Name("z").Value(Math.Round(place.z, 2))
                .Name("r").Value(Math.Round(yaw, 1)).Name("v").Value(Math.Round(speed, 2)).Name("busy").Value(busy);
            if (IsHost && world.Village && world.Village.Hour >= 0)
                message.Name("h").Value(Math.Round(world.Village.Hour, 3));
            Send(message.Close('}').ToString());
        }
    }
}
