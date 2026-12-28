# Two players in one village

The contract between the server (`server/coop.js`), the page (`public/js/coop.js`, `play.js`) and the game. It adds to
[CONTRACT.md](CONTRACT.md). If your part needs something else, don't change this file: say so in your report.

**The host's game is the only truth** for story, quests, villagers, days and saves. The server only passes messages on and
keeps the host's last save. A guest joins, comes back and catches up by loading that save, as a saved story is loaded.
Each player moves their own student; positions are only shown, never used to decide anything.

## Connection

- Host: `GET /ws/coop?role=host` or `...&code=ABCDE`. Without a code the server makes one, or gives the host's room again and
  forgets its old save. With a code the host comes back to the room, or makes it again after a restart of the server.
- Guest: `GET /ws/coop?role=guest&code=ABCDE`.
- Needs the `thoth_session` cookie. When there is an `Origin`, its host must equal `Host`. Plain `http` from the internet is refused.
- Codes are 5 letters from `ABCDEFGHJKMNPQRSTUVWXYZ`, read without regard to case.
- One host and one guest. One room for each host. A room lives 10 minutes without its host.

A refusal is `{"t":"no","why":...}` followed by close code `4000`: `no_room`, `full`, `signed_out`, `too_many`, `other_site`.

| Close code | Meaning | What the page does |
|---|---|---|
| 4000 | refused, after `no` | Shows why. No new try, except for a guest who was in the room before and gets `no_room` (the server restarted and the host is not back yet): try again. |
| 4001 | the same player connected again, for example in a second tab | **No new try**, or the two would push each other out for ever. |
| 1001 | the server is stopping | Try again. |
| 1000 | after `bye` | Nothing. |
| 1002, 1003, 1007, 1009 | broken frame, binary, broken text, message over 2.4 MB | A bug: log it. |
| anything else | the line broke | Try again after 1, 2, 4, up to 15 s. |

## Frames

- Text JSON, and **`"t"` is always the first key**. The server reads only `t` and passes the rest on unchanged.
- Size caps: `state` 2.4 MB, `world` 1 MB, everything else 64 KB. A message over its cap is dropped (and logged once).
- At most 60 messages a second, and 120 at once after a pause; beyond that `pos` is dropped, and 1200 further messages end
  the connection with `too_many`.
- The server pings every 25 s and drops a connection that is silent for 60 s.
- `pos` is dropped when more than 64 KB wait to be sent to the friend.
- An unknown `t`, a `t` from the wrong seat, or (in page and game) a parse error: ignore and log. Never throw.

| `t` | Direction | Fields |
|---|---|---|
| `room` | server → client, first message | `code, role, me, friend` (name or `null`) |
| `friend` | server → client | `on, name`, and `why` (`"lost"` or `"left"`) only when `on` is false |
| `no` | server → client | `why` |
| `hb` | server → client, every 20 s | none. The page does not pass it on, and connects again after 50 s without any message |
| `state` | host page → server → guest page | `state, summary`. Kept by the server: sent after `room` to a guest who joins, and on each update |
| `bye` | page → server | none |
| `away` | page ↔ page | `on` |
| `pos` | both | `x, y, z, r` (yaw in degrees, Unity's `eulerAngles.y`), `v` (speed in m/s), `busy` (true while a pad or card covers this player's game), and from the host `h` (the hour of the day as a share 0 to 1, which the guest takes over). 10 a second when moving, every 2 s when still |
| `talk` | both | `who, on` |
| `did` | both | see below. The host applies it; the guest only shows it as news |
| `ask` | guest → host only | `n, what:"day"`, `n, what:"answer", answer:"Truth"`, or `n, what:"world"` (send everything again) |
| `scene` | host → guest only | `what:"spread", from, to, concept`. Picture only |
| `world` | host → guest only | see below |

**`friend` with `on:true` can arrive when the friend is on already** (the friend's page was loaded again). Treat it as a new
join: the host forgets the guest's counter `n`, and both send what the other needs to know again.

A `friend` is also in `room.friend`: a player who comes second gets no `friend` message.

### did

`n` counts up from 1 for each guest connection and is shared with `ask`. The host ignores an `n` it has seen, and starts again
when the friend joins again.

```json
{"t":"did","n":7,"kind":"taught","who":"meryt","concept":"water","sign":"q_001","drawing":[[0,0,10,5]],"mind":{"lexicon":{},"places":{},"player":{},"strategies":{}}}
{"t":"did","n":8,"kind":"missed","who":"meryt","mind":{}}
{"t":"did","n":9,"kind":"read","who":"amennakht","concept":"water","mind":{}}
{"t":"did","n":10,"kind":"quest","quest":"carryGrain","step":"lift"}
{"t":"did","n":11,"kind":"journal","line":{}}
```

- `step` is `null` when the whole quest is done.
- `line` is the text of a `StoryEvent`.
- `mind` replaces the villager's mind. That is safe because only one player talks with a villager at a time.

### world

Sent on a change, at most once a second, and at once after a `did` or `ask`. **A missing field means "leave it alone".**
Only what changed is sent; `signs`, `teachers` and `book` hold only the changed entries. Everything goes again when the
friend joins, the chapter changes or ends, or the guest asks with `what:"world"` (its village was loaded anew, or a `world` failed). `log`, `village`, `quests`, `days` and
`question` go again after each `did`/`ask` and every 15 s. A full village over 600 000 characters is split over messages.
A `world` whose `ack` is older than the guest's last `did` waits (newer ones are laid over it) for up to 5 s.

```json
{"t":"world","ack":7,"chapter":"Scribe","done":"WordTravels","more":false,"late":false,"passing":false,
 "signs":{"q_001":[[0,0]]},"variants":[],"log":[],"village":{},"teachers":{"meryt":{"player":{},"strategies":{}}},
 "book":[{"concept":"water","real":false,"drawing":[[0,0]]}],"quests":{},"days":{},"question":{},"answer":"Truth"}
```

- `done` is the last chapter whose main loop the host has left.
- Apply in this order: `more`, `signs`, `variants`, `log`, `village`, `teachers`, `quests`, `late`, `days`, `question`, `book`,
  `answer`, then `chapter` and `done`. Signs come first, because `DisplayDrawing` and `DrawingOf` throw on unknown IDs.
- The game holds it back while a local villager is thinking, guessing or waiting for an answer.

## Page ↔ Unity

C# **pulls** messages: no `SendMessage`, it survives scene reloads and queues by itself.

```js
window.ThothCoop = {
  isHost: () => true,
  next: () => "",        // the oldest waiting message, "" when none
  send: (text) => {}
};
```

- It exists before Unity starts, and only in co-op.
- The page queues only the newest `pos` and the newest `world`. It keeps `state` for itself and queues `{"t":"state","chapter":4}` instead.
- `room`, `friend`, `no` and everything else reach the game as they came.

`Plugins/ThothCoop.jslib` (strings are returned with `_malloc`, as in `ThothHost.jslib`):

```csharp
[DllImport("__Internal")] static extern int ThothCoopIsThere();
[DllImport("__Internal")] static extern int ThothCoopIsHost();
[DllImport("__Internal")] static extern string ThothCoopNext();
[DllImport("__Internal")] static extern void ThothCoopSend(string text);
```

## C# seams

```csharp
// Link and friend (Unity/Coop/), namespace Thoth.AI.Game
internal interface ICoopLink { bool IsHost { get; } string Next(); void Send(string text); }
internal sealed class Coop : MonoBehaviour {
    internal static Coop Instance { get; }            // null in single-player
    internal static bool IsOn { get; }  internal static bool IsHost { get; }  internal static bool IsGuest { get; }
    internal static void Use(ICoopLink link);         // checks put a fake friend here; null ends it
    internal string FriendName { get; }  internal bool FriendIsHere { get; }  internal bool FriendIsAway { get; }
    internal Transform Friend { get; }                // null while not shown
    internal string FriendTalksTo { get; }            // villager ID or null
    internal event Action TalkChanged, FriendCame, FriendLeft;
    internal event Action<JsonValue> Received;        // did, ask, scene, world, state
    internal void Send(string text);  internal void Talk(string villager, bool on);
    internal void Say(StoryText news);
}

// Core (Core/), namespace Thoth.AI, all public
PDollarRecognizer: string InventedPrefix { get; set; } = "p_";  bool Adopt(string id, IReadOnlyList<IReadOnlyList<Point>> strokes);
StoryLog:          void Sync(JsonValue json);         // keeps event objects that say the same
QuestBook:         void Write(JsonText json); void Read(JsonValue json); bool Accept(string id, string step);
StoryParts:        QuestBook Quests { get; set; }
public sealed class CoopWorld { /* every field of "world"; null = absent */ public string Write(); public static CoopWorld Parse(JsonValue json); public void Apply(StoryParts parts); }
public sealed class CoopDid   { /* every field of "did" */ public string Write(); public static CoopDid Parse(JsonValue json); public static string MindOf(Teacher teacher); public void ApplyMind(Teacher teacher); }

// AIWorld.cs: a sign that the friend taught a villager
internal void WordFromFriend(string villagerId, string conceptId, string signId,
    IReadOnlyList<IReadOnlyList<Point>> drawing, Transform friend);
```

`WordFromFriend` adopts the sign (`Recognizer.Adopt`) when it is new here, keeps its drawing, puts it into the player's
dictionary and shows the learning effect. `drawing` is `null` for a sign that both games have already; `friend` is `null`
while the friend is not shown, and then there is no effect. It does **not** change the villager's mind: call it first, so
that the sign exists, then `CoopDid.ApplyMind`. Never call `Brain.Hear`, `Answer` or `Teach` for a friend's lesson.

The guest's game uses `InventedPrefix = "q_"`, so that the two games never invent the same sign ID.

## Trying it

```
node --disable-warning=ExperimentalWarning index.js            # PORT and PLAYER_DATA to keep the real players out of it
node test/fake-friend.js --url http://localhost:8080 --host    # prints a room code
node test/fake-friend.js --url http://localhost:8080 --code ABCDE --did
```
