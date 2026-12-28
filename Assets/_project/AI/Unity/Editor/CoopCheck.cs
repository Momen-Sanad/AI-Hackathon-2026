using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EgyptianVillage;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static System.FormattableString;
using static Thoth.AI.Game.Editor.PlayModeCheck;
using Object = UnityEngine.Object;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// A game of two with a pretended friend. First as the host, then as the guest, who teaches Meryt a word and asks her for
    /// water. What the guest's game sends is then given to the host's game, and what the host's game sends back is given to the
    /// guest, so both speak the real messages of Website/COOP.md.
    /// Unity -batchmode -executeMethod Thoth.AI.Game.Editor.CoopCheck.Run
    /// </summary>
    internal static class CoopCheck
    {
        private const string Menu = "MainMenu";
        private const string Friend = "Sara";

        public static void Run() => Begin("storycoop", "Assets/Scenes/MainMenu.unity");

        /// <summary>The other player, as far as the game can see them.</summary>
        private sealed class FakeFriend : ICoopLink
        {
            private readonly Queue<string> inbox = new();
            public readonly List<string> Sent = new();

            public FakeFriend(bool isHost) => IsHost = isHost;
            public bool IsHost { get; }
            public string Next() => inbox.Count > 0 ? inbox.Dequeue() : "";
            public void Send(string text) => Sent.Add(text);
            public void Say(string text) => inbox.Enqueue(text);
            public IEnumerable<string> Of(string type) => Sent.Where(text => text.StartsWith("{\"t\":\"" + type + "\""));
        }

        private sealed class Page : ISaveStore
        {
            public string State;
            public int Saves;

            public Page(string state = "") => State = state;
            public string Load() => State;
            public void Ready() { }
            public bool CanLeave => true;
            public void Leave() { }

            public void Save(string state, string summary)
            {
                State = state;
                Saves++;
            }
        }

        private static AIWorld World => AIWorld.Instance;
        private static StoryMode Story => World.Story;
        private static VillageInteractionUI Player => Object.FindFirstObjectByType<VillageInteractionUI>();
        private static VillagerMind Meryt => World.Minds.First(mind => mind.Brain.Profile.Id == "meryt");
        private static double Water => SharedLanguage.Belief(Meryt.Brain, "water");

        public static IEnumerator Check()
        {
            IntroFilm.Try = IntroFilm.Trial.Off;
            Page page;
            FakeFriend link;

            Log("== the host begins a new story");
            Coop.Use(link = new FakeFriend(true));
            ThothHost.Use(page = new Page());
            var play = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(item => item.name == "PlayButton");
            yield return Click(Centre(play));
            yield return Until(() => World && Story.Screen && Story.Screen.IsTitleVisible, 30, "the title");
            yield return Wait(2.5f);
            yield return Click(Centre(Story.Screen.BeginButton));
            yield return Until(() => World && Story.Screen.IsCardVisible, 30, "the first card");
            Require(page.Saves == 0, "the friend is not let in before the host is in the village");
            yield return Skim();
            yield return Until(() => page.Saves > 0, 5, "then it is saved at once, because the friend waits for it");

            Log("== the friend comes and walks");
            yield return Join(link);
            yield return Walk(link);
            yield return Until(() => link.Of("pos").Any(), 5, "the host says where they are");
            yield return Until(() => link.Of("world").Any(text => Read(text)["chapter"].AsString() == "Arrival"), 40, "the host sends the village");

            Log("== the host stands before the first word");
            StoryMode.Open(StoryMode.Opening.Story, Chapter.FirstWord);
            yield return Until(() => World && Story.Screen && Story.Now == Chapter.FirstWord && Story.Screen.IsCardVisible, 60, "the card of the first word");
            yield return Skim();
            yield return Wait(2);
            GameObject.Find("ThothHost").SendMessage("SaveNow");
            string hostState = page.State;
            Require(StorySave.Parse(hostState).Chapter == Chapter.FirstWord, "the host's save is in the first word");

            Log("== as the guest, with the host's village");
            yield return Leave();
            var guest = new FakeFriend(false);
            yield return Return(guest, hostState);
            yield return Skim();
            yield return Join(guest);
            yield return Walk(guest);
            yield return Capture("coop-guest");
            yield return Approach();
            yield return FriendCard(guest);
            yield return OpenPad(World, Player, "Meryt");
            yield return Wait(1.2f);
            Require(guest.Of("talk").Any(text => Read(text)["who"].AsString() == "meryt" && Read(text)["on"].AsBool()), "the host hears that Meryt is busy");
            bool Taught() => guest.Of("did").Any(text => Read(text)["kind"].AsString() == CoopDid.Taught && Read(text)["concept"].AsString() == "water");
            for (int lesson = 0; lesson < 6 && !(Taught() && Water >= 0.6); lesson++)
                yield return StoryCheck.Teach(Meryt, "water", new Func<float, Vector2>[] { Wave }, null);
            Require(Taught() && Water >= 0.6, $"the guest taught water: {Water:P0}");
            if (Story.Quests)
            {
                yield return AskForWater();
                Require(guest.Of("did").Any(text => Read(text)["kind"].AsString() == CoopDid.Quest && Read(text)["quest"].AsString() == "askWater"),
                    "the guest's step of the quest goes to the host");
                Require(Story.Now == Chapter.FirstWord, "the guest waits for the host to end the chapter");
            }
            var dids = guest.Of("did").ToList();
            Log($"   {dids.Count} messages \"did\", the largest {dids.Max(text => System.Text.Encoding.UTF8.GetByteCount(text))} bytes");
            Require(dids.All(text => System.Text.Encoding.UTF8.GetByteCount(text) < 65536), "each is small enough for the server");

            Log("== the host takes the guest's lesson and step");
            yield return Leave();
            var host = new FakeFriend(true);
            yield return Return(host, hostState);
            yield return Skim();
            yield return Join(host);
            yield return Walk(host);
            Require(Water < 0.6, $"the host's Meryt does not know water yet: {Water:P0}");
            foreach (string did in dids)
                host.Say(did);
            yield return Until(() => Water >= 0.6, 10, "the friend's word reaches Meryt");
            string sign = dids.Select(Read).First(did => did.Find("sign") != null)["sign"].AsString();
            Require(World.Signs.ContainsKey(sign), "with the drawing of " + sign);
            if (Story.Quests)
                yield return Until(() => Story.Quests.Book.StateOf("askWater") == QuestState.Done, 10, "the guest's quest step counts");
            yield return Capture("coop-host");
            string Ended() => host.Of("world").FirstOrDefault(text => Read(text).Find("done") is { } done && done.AsString() == "FirstWord");
            yield return Until(() => Ended() != null, 30, "the host says that the first word is over");
            string village = Ended();
            Log($"   \"world\": {System.Text.Encoding.UTF8.GetByteCount(village)} bytes");
            Require(Read(village)["ack"].AsInt() == Read(dids[^1])["n"].AsInt(), "it has seen the guest's last message");

            Log("== the guest follows to the next chapter");
            yield return Leave();
            var follower = new FakeFriend(false);
            yield return Return(follower, hostState);
            yield return Skim();
            yield return Join(follower);
            follower.Say(village);
            for (float end = Time.realtimeSinceStartup + 90; Story.Now == Chapter.FirstWord && Time.realtimeSinceStartup < end;)
            {
                var ends = Story.Endings;
                yield return Click(ends && ends.Now != ChapterEndScreen.Phase.None && ends.SkipButton && ends.SkipButton.isActiveAndEnabled
                    ? Centre(ends.SkipButton) : new Vector2(800, 200));
                yield return Wait(0.5f);
            }
            Require(Story.Now == Chapter.WordTravels, "the guest is in the next chapter: " + Story.Now);
            Require(Water >= 0.6, $"and Meryt knows water there too: {Water:P0}");
            yield return Capture("coop-follow");

            yield return Leave();
            Require(!Coop.IsOn, "the game of two has ended");
        }

        private static JsonValue Read(string text) => JsonValue.Parse(text, "coop");

        /// <summary>Loads a saved game, as the page does for a game of two.</summary>
        private static IEnumerator Return(FakeFriend link, string state)
        {
            Coop.Use(link);
            ThothHost.Use(new Page(state));
            yield return Until(() => World && Story.Screen && !Story.IsReturning && Story.Now == Chapter.FirstWord, 40, "the saved village is back");
            yield return Wait(0.5f);
        }

        private static IEnumerator Leave()
        {
            Coop.Use(null);
            ThothHost.Use(null);
            SceneManager.LoadScene(Menu);
            yield return Until(() => SceneManager.GetActiveScene().name == Menu && !World, 20, "the game is closed");
            yield return null;
        }

        private static IEnumerator Join(FakeFriend link)
        {
            // Everything in the village starts first.
            yield return Wait(0.5f);
            link.Say("{\"t\":\"friend\",\"on\":true,\"name\":\"" + Friend + "\"}");
            yield return Until(() => Coop.Instance.FriendIsHere && Coop.Instance.FriendName == Friend, 10, "the friend is here");
        }

        private static string Place(Vector3 at, float speed) =>
            Invariant($"{{\"t\":\"pos\",\"x\":{at.x:0.##},\"y\":{at.y:0.##},\"z\":{at.z:0.##},\"r\":90,\"v\":{speed},\"busy\":false}}");

        /// <summary>The friend appears beside the player and walks a few steps.</summary>
        private static IEnumerator Walk(FakeFriend link)
        {
            var start = World.Player.position + new Vector3(1.4f, 0, -0.6f);
            link.Say(Place(start, 0));
            yield return Until(() => Coop.Instance.Friend && Vector3.Distance(Coop.Instance.Friend.position, start) < 0.3f, 10, "the friend stands there");
            var end = start;
            for (int step = 1; step <= 10; step++)
            {
                end = start + new Vector3(0, 0, -0.2f * step);
                link.Say(Place(end, 2));
                yield return Wait(0.1f);
            }
            yield return Until(() => Vector3.Distance(Coop.Instance.Friend.position, end) < 0.3f, 5, "the friend walked there");
            Require(Object.FindObjectsByType<VillageInteractionUI>(FindObjectsSortMode.None).Length == 1, "only one of the two is the player");
        }

        /// <summary>The friend is far away, one direction after another. The card at the edge never lies on a villager's name.</summary>
        private static IEnumerator FriendCard(FakeFriend link)
        {
            var card = new Rect(0, 0, 280, 100);
            var one = new[] { new Rect(100, 40, 244, 42) };
            Require(CoopHud.Clear(card, one, -200, 200) == -64, "a card on a name moves just below it, the nearer side");
            Require(CoopHud.Clear(card, one, -50, 200) == 86, "and above it when there is no room below");
            Require(CoopHud.Clear(card, new[] { new Rect(400, 40, 244, 42) }, -200, 200) == 0, "a card beside a name stays");

            var before = Coop.Instance.Friend.position;
            var arrow = Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(item => item.name == "Go to friend");
            var canvas = (RectTransform)arrow.parent;
            var toMeryt = Vector3.ProjectOnPlane(Meryt.transform.position - World.Player.position, Vector3.up).normalized;
            int shown = 0;
            var middle = new Vector2(Screen.width / 2f, Screen.height / 2f);
            for (int turn = 0; turn <= 50; turn++)
            {
                // Seen from nearer, Meryt's name stands further out, where the card goes.
                if (turn is 17 or 34)
                {
                    yield return Scroll(middle, 240);
                    yield return Wait(1);
                }
                // Every 17th is straight behind Meryt.
                var at = World.Player.position + 14 * (turn % 17 < 16 ? Quaternion.Euler(0, turn % 17 * 22.5f, 0) * Vector3.forward : toMeryt);
                link.Say(Place(at, 0));
                yield return Until(() => Vector3.Distance(Coop.Instance.Friend.position, at) < 0.5f, 10, "the friend is far away");
                yield return Wait(0.3f);
                if (!arrow.gameObject.activeInHierarchy)
                    continue;
                shown++;
                var covered = Player.ShownNames.Where(name => CoopHud.Within(canvas, name).Overlaps(CoopHud.Within(canvas, arrow))).Select(name => name.name).ToList();
                Require(covered.Count == 0, $"the card to the friend covers no name, direction {turn}: {string.Join(", ", covered)}");
            }
            Require(shown > 24, $"the card was up {shown} times");
            yield return Capture("coop-card");
            yield return Scroll(middle, -480);
            link.Say(Place(before, 0));
            yield return Until(() => Vector3.Distance(Coop.Instance.Friend.position, before) < 0.3f, 10, "the friend is back");
        }

        /// <summary>Clicks the cards away.</summary>
        private static IEnumerator Skim()
        {
            yield return Until(() => Story.Screen.IsCardVisible || !Story.CoversGame, 10, "a card");
            for (int i = 0; i < 12 && Story.CoversGame; i++)
            {
                yield return Click(new Vector2(800, 200));
                yield return Wait(0.4f);
            }
            Require(!Story.CoversGame, "the village");
            yield return Wait(0.8f);
        }

        private static IEnumerator Approach()
        {
            var spot = new Vector3(1.0f, 0, -2.8f);
            if (Vector3.Distance(Player.transform.position, spot) > 6)
                yield return Travel(World, Player, spot, () => Vector3.Distance(Player.transform.position, spot) < 3);
            yield return WalkTo(World, Player, spot);
        }

        /// <summary>The guest draws the sign for water again, now that Meryt knows it.</summary>
        private static IEnumerator AskForWater()
        {
            yield return Until(() => Story.Screen.Goal.StartsWith("Use your sign"), 10, "the goal: ask for water");
            for (int time = 0; time < 4 && Story.Quests.Book.StateOf("askWater") != QuestState.Done; time++)
            {
                yield return Draw(Wave);
                yield return Click(Centre(World.Pad.SpeakButton));
                yield return Until(() => Meryt.Brain.Now.State is MindState.AwaitingConfirm or MindState.Confused, 12, "she answers");
                yield return Wait(0.3f);
                for (int guess = 0; guess < 4 && Meryt.Brain.Now.State == MindState.AwaitingConfirm; guess++)
                {
                    bool right = Meryt.Brain.Now.Guess == "water";
                    yield return Click(Centre(right ? World.Pad.YesButton : World.Pad.NoButton));
                    yield return Wait(0.8f);
                    if (right)
                        break;
                    yield return Until(() => Meryt.Brain.Now.State != MindState.Thinking, 12, "she thinks again");
                }
            }
            Require(Story.Quests.Book.StateOf("askWater") == QuestState.Done, "she gives the guest water");
        }
    }
}
