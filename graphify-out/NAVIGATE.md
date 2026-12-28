# Where to look

All paths start from the repository root (branch `unity-6000.7`, which includes two-player co-op).

Short forms used below: `Core/` = `Assets/_project/AI/Core/`, `Unity/` = `Assets/_project/AI/Unity/`,
`Data/` = `Assets/_project/AI/Data/Resources/ThothAI/`, `Tests/` = `Assets/_project/AI/Tests/EditMode/`.

The basic split: `Core/` holds the rules and models, without scenes. `Unity/` shows them in the game.
`Unity/AIWorld.cs` is where they are joined, one per scene. `Unity/AIData.cs` loads every data file.

## Drawing recognition

| Look here | For |
|---|---|
| `Core/Recognition/PDollarRecognizer.cs` | Decides which sign was drawn |
| `Core/Recognition/Gesture.cs`, `StrokeClip.cs` | Turns strokes into points; drops ink outside the paper |
| `Data/glyph_templates.json`, `Data/more_glyphs.json` | The example drawings of each sign |
| `Unity/SpeakPad.cs` | The pad where the player draws for a villager |
| `Unity/DrawPadStrokeSource.cs` → `Assets/DrawPadController.cs` | How strokes are read from the drawing pad |
| `Unity/StrokeRecorder.cs` → `Assets/_project/Assets/sprites/DictionarySketch.cs` | Drawings made in the dictionary |
| `Unity/RecognizerBench.cs` | Live scores and recording new examples (AITest scene, F7) |
| `Tests/RecognizerTests.cs` | Tests |

Reading **ancient handwriting** in the papyrus scene is a different model (a CNN) and never sees the player's drawings:
`Unity/PapyrusReader.cs`, `Unity/PapyrusScreen.cs`, `Core/Papyrus/Papyrus.cs`.
The web version has this scene when `LocalData/AkuPal` is present at build time (`Unity/Editor/WebBuild.cs` copies it
in), see `Website/CONTRACT.md`. `LocalData/` is not in the repository.

## Villagers' learning

What one villager believes a sign means:

| Look here | For |
|---|---|
| `Core/Agents/VillagerBrain.cs` | One villager's mind: hear, guess, be told right or wrong |
| `Core/Language/Lexicon.cs` | The belief numbers (reinforcement learning) |
| `Core/Language/Pragmatics.cs`, `PlaceModel.cs` | Using the scene and the place to guess better |
| `Core/Agents/Teacher.cs`, `TeachingStrategyBandit.cs`, `PlayerModel.cs` | The villager teaching the player |
| `Core/Agents/Transmission.cs`, `Core/Language/SharedLanguage.cs` | Words passing between villagers |
| `Unity/VillagerMind.cs`, `Unity/MindOverlay.cs`, `Unity/MindDashboard.cs` | Showing it in the game (F9 dashboard) |
| `Data/tuning.json`, `Data/villagers.json`, `Data/concepts.json` | Numbers, people, meanings |

What villagers **decide to do** (daily life and the strike):

| Look here | For |
|---|---|
| `Core/Society/VillageSociety.cs`, `TrustModel.cs` | Who joins the strike, and why |
| `Core/Life/LifeSimulation.cs`, `VillageMemory.cs`, `LearnedLife.cs` | The daily life and what people remember |
| `Core/Learning/` | The trainers and the learned policies |
| `Tools/LifeTraining/`, `Tools/VillageTraining/` | Programs that train them offline |
| `Data/learned_life.json`, `Data/learned_villagers.json` | What training produced |
| `Unity/VillageResidents.cs`, `Unity/VillageLife.cs` | Showing it in the village |

The **small language model** that writes the game's record: `Core/Scribe/LittleScribe.cs` (the model),
`ScribeWriter.cs` (entry point), `MaatVerifier.cs` (checks every line), `ScribeFallback.cs` (templates),
`Unity/ScribeDesk.cs`, `Tools/ScribeTraining/`, `Data/little_scribe.bytes`.

## Story and chapters

| Look here | For |
|---|---|
| `Unity/StoryMode.cs` | Runs the game from beginning to end. Start here |
| `Core/Story/Story.cs` | The chapter list and when a chapter is done |
| `Data/story.json` | Every story text (English and Arabic) |
| `Core/Story/Quests.cs`, `Unity/StoryQuests.cs`, `Data/places.json` | Required quests and where they are |
| `Core/Story/SideQuests.cs`, `Unity/SideQuests.cs`, `Data/side_quests.json` | Side quests |
| `Unity/StoryScreen.cs`, `ChapterEndScreen.cs`, `OfficialScreen.cs`, `StoneScreen.cs`, `MapScreen.cs` | Story screens |
| `Unity/IntroFilm.cs`, `MuseumFilm.cs`, `MuseumHall.cs` | The films |
| `Docs/STORY.md` | The story written out |
| `Tests/StoryTests.cs`, `QuestTests.cs`, `SideQuestTests.cs` | Tests |

Chapters in order: Arrival, FirstWord, WordTravels, Scribe, EmptyBowl, WeAreHungry, Stone.

`StoryMode` is one class split over four files: `StoryMode.cs`, `StoryModeSave.cs`,
`Coop/StoryModeCoop.cs`, and a small part at the end of `AIWorld.cs`.

## Saves

The game decides **what** is saved. Whoever started it decides **where**.

| Step | File |
|---|---|
| What a save holds | `Core/Story/StorySave.cs` |
| Collect and restore it | `Unity/StoryModeSave.cs` |
| When to save | `Unity/SaveKeeper.cs` |
| Where to keep it | `Unity/ThothHost.cs` |
| Game ↔ web page | `Unity/Plugins/ThothHost.jslib` |
| Page side | `Website/public/js/play.js` (`window.ThothHost`), `Website/public/js/saves.js` |
| Server side | `Website/server/saves.js`, routes in `Website/server/api.js` |
| The agreement between them | `Website/CONTRACT.md` |
| Tests | `Tests/SaveTests.cs`, `Website/server/test/saves.test.js` |

Three slots per player. Outside the web page nothing is saved unless the game is started with `-savestory`
(then `story.json` in the game's own data folder).

## Website

| Look here | For |
|---|---|
| `START-GAME.cmd`, `STOP-GAME.cmd` → `Website/tools/start.ps1`, `stop.ps1` | Start and stop |
| `Website/server/index.js` → `app.js` | Server entry, security headers, request routing |
| `Website/server/config.js` | Port, folders, limits |
| `Website/server/api.js` | All `/api` routes |
| `Website/server/accounts.js`, `database.js`, `limits.js`, `admin.js` | Players, database, rate limits, admin commands |
| `Website/server/files.js` | Serves the pages and the game build |
| `Website/public/` | The pages; their scripts are in `public/js/` |
| `Unity/Editor/WebBuild.cs`, `WebImport.cs`, `Website/tools/compress-builds.js` | Making the web build |

Server tests: run `npm test` in `Website/server`.

## Multiplayer (two players, web only)

The host's game decides everything. The server only passes messages between the two.

| Step | File |
|---|---|
| The protocol. Read this first | `Website/COOP.md` |
| Server relay and rooms | `Website/server/coop.js` |
| Page side | `Website/public/js/coop.js` (`window.ThothCoop`), `play.js` |
| Game ↔ web page | `Unity/Plugins/ThothCoop.jslib`, `Unity/Coop/CoopLink.cs` |
| Messages in the game | `Unity/Coop/Coop.cs`, `CoopNumber.cs` |
| Story for two | `Unity/Coop/StoryModeCoop.cs` |
| The shared village state | `Core/Coop/CoopWorld.cs`, `CoopDid.cs` |
| The friend on screen | `Unity/Coop/CoopAvatar.cs`, `CoopHud.cs` |
| Tests and checks | `Tests/CoopTests.cs`, `Website/server/test/coop.test.js`, `fake-friend.js`, `Unity/Editor/CoopCheck.cs` |

## Checks that play the game

`Tests/` covers `Core/`. It cannot see the scene side, so `Unity/Editor/*Check.cs` and `*Smoke.cs` play it
with a virtual mouse (for example `StoryCheck.cs`, `SaveCheck.cs`, `CoopCheck.cs`).

## Other notes

`README.md`, `Docs/HANDOFF.md`, `Docs/PRESENTER_GUIDE.md`, `Docs/SCALABILITY.md`, `Assets/_project/AI/README.md`.

## The graph

- `graph.html`: open in a browser. The graph is large, so each dot is a group of related code, not one file.
  For files and classes, use the wiki.
- `wiki/index.md`: one article for each community.
- `GRAPH_REPORT.md`: most connected nodes and links between areas.
- Ask it a question from the repository root: `graphify query "how is a save restored?"`

The graph is a snapshot of the team's own code taken at about 14:10 on 2026-12-28, before the last co-op fixes; the
data files (`Data/*`) are not in it, and some links are missing. Check the real file before editing. It does not update
itself. To refresh it, build it from a copy of the team's own code only (no asset packs, nothing private).
