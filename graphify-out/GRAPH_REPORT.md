# Graph Report - corpus  (2026-12-28)

## Corpus Check
- 300 files · ~288,814 words
- Verdict: corpus is large enough that graph structure adds value.
- Unclassified: 6 file(s) not represented in the graph (top: .css 5, .props 1)

## Summary
- 5696 nodes · 18875 edges · 188 communities (150 shown, 38 thin omitted)
- Extraction: 86% EXTRACTED · 14% INFERRED · 0% AMBIGUOUS · INFERRED: 2715 edges (avg confidence: 0.85)
- Token cost: 0 input · 0 output (split not recorded; the two note readers used 264,377 tokens in total)

## Community Hubs (Navigation)
- Speak Pad and Villager Mind
- Shared Namespaces and Imports
- Unity Imports and UI Base
- Village Society and Strike
- Side Quest Script and Book
- UI Kit Building Blocks
- Life Simulation People
- Dictionary Panel UI
- Play Mode Check Helpers
- Training Village
- Side Quest Runtime
- AI World and Glyph Labels
- Teacher Teaches Player
- Stone Ending and Story Text
- Village Residents and Bubbles
- Story Mode Core Flow
- Story Script Loading
- Save and Co-op Checks
- Papyrus Screen and Glyph Panel
- Villager Brain
- Life Trainer and Events
- Chapters and Quest Book
- World Texts in Glyphs
- Stroke Points and Sign Cards
- Life Script and Rules
- Story Screen and Co-op HUD
- JSON Writer for Saves
- Arabic Text and Speech Lines
- Side Quest and Presenter Checks
- Sign Recognizer
- JSON Reader
- Museum Hall and Night
- Lexicon and Pragmatics
- AI Data Loading and Places
- Required Story Quests
- Co-op World State
- Data Files in Tests
- Play Page Script
- Story Log and Tests
- Map Screen
- Play Mode Checks
- Villager Body Movement
- Papyrus Reading Session
- Scribe Request and Fallback
- Scribe Verifier Vocabulary
- Story Save and Host
- Isometric Occlusion
- Presenter Page and Waypoint
- Server Test Helpers
- Web Contracts and Pages
- Museum Film
- Village Smoke Checks
- Village Interaction UI
- Home Page Script
- Villager Arms and Atmosphere
- Editor AI Test Menu
- Learned Daily Life
- Map Sheet Drawing
- Guide Page Script
- Rising Village Mood
- Concepts and Speaker
- Intro Film
- Learning Things Menu
- Scribe Writer and Client
- Learning Check Questions
- Scene Object Builders
- Agent and Villager Profiles
- Official Screen and Truth Tags
- Chapter End Screen
- Village Life Display
- Save Round-Trip Tests
- Scribe Records and Desk
- Bottom Button Bar
- Web Build and Import
- Word Transmission
- Villager Rig Builder
- Co-op Server Relay
- Maat Verifier Checks
- Chapter and Feature Tuning
- Mind Dashboard
- Start Guide
- AI Test Scene Camera
- Village Memory
- Trust in the Official
- Story Days and Journal
- Server Accounts and API
- Difficulty and Player Help
- Build Self Check
- Core Tuning Settings
- Scribe Tests
- Village Map
- Story Music Playback
- Maat Weighing
- Life, Menu and Stay Checks
- Co-op Page Connection
- Presentation Tuning
- Story Scribe Notes
- Story Event Writer
- Scribe Training Scripts
- Language and Village Menus
- Quarrels and Deeds
- Player Dictionary Writing
- Save Keeper
- Mind Overlay
- Saves Page Script
- Day and Time HUD
- Draw Pad Strokes
- Chapter Summary
- Side Quest Tests
- Co-op Session
- Interactable Objects
- Main Menu
- Co-op Guest Actions
- Co-op Word and Sign Events
- Person Profile Fields
- Server Static Files
- Click and Touch Movement
- Society Tuning
- Keys and Commands
- Bottom Bar Check
- Dictionary Sketch Canvas
- Fake Friend and Build Tools
- READMEs and AI Overview
- Recognizer Bench
- Guide and Story Pages
- Server Save Slots
- Teaching Strategy Bandit
- Recognizer Tuning and Variation
- Little Scribe Model
- Presenter Guide and Demo
- Resource Meters
- Daily Life Tests
- Server App and Database
- Village Society Design Notes
- Sound Tuning
- Story Score and Sound Tests
- Browser Save Store
- Story Check Modes
- Pointer Input
- Scribe Vocabulary Splitting
- Papyrus CNN and Web Notes
- Co-op Friend Avatar
- Site Page Helpers
- Recognition Results
- Camera Controls
- Villager Mind States
- Simulation Tuning
- Knowledge Effects
- Transmission Tuning
- Web Shader Stripping
- UI Mesh Drawing
- Scalability Measurements
- Teaching Tuning
- Music Crossfade
- Stroke Recorder
- Player Learning Curve
- Browser Co-op Link
- Main Menu Particles
- Dictionary Canvas Priority
- Lexicon Tuning
- Story Event Kinds
- Scribe Model Evaluation Notes
- Bar Modes
- Play Page Saver
- Hand Noise Tuning
- Startup Init Hooks
- Player Knowledge Panel
- Server Admin Commands
- Music and Sound Notes
- Guide Tuning
- Side Quest Ways
- Speech Tuning
- Papyrus Tuning
- Story Openings
- Brain Tuning
- Pragmatics Tuning
- Shared Language Tuning
- Quest Notes
- Life Check Days
- Story Check Normal

## God Nodes (most connected - your core abstractions)
1. `AIWorld` - 275 edges
2. `StoryMode` - 176 edges
3. `Point` - 151 edges
4. `StoryText` - 148 edges
5. `Person` - 143 edges
6. `VillagerMind` - 106 edges
7. `LifeSimulation` - 104 edges
8. `AIDataException` - 92 edges
9. `VillageInteractionUI` - 91 edges
10. `Concept` - 87 edges

## Surprising Connections (you probably didn't know these)
- `Limits: look-alike signs, less certainty with more words, RL needs retraining` --references--> `PDollarRecognizer`  [INFERRED]
  Docs/SCALABILITY.md → Assets/_project/AI/Core/Recognition/PDollarRecognizer.cs
- `Drawing matching: 32 points, 80% known, below 65% new` --references--> `PDollarRecognizer`  [INFERRED]
  Website/public/guide.html → Assets/_project/AI/Core/Recognition/PDollarRecognizer.cs
- `Learning check: same three questions before and after` --references--> `LearningScreen`  [INFERRED]
  Docs/PRESENTER_GUIDE.md → Assets/_project/AI/Unity/LearningScreen.cs
- `Chapter quests and seven memory pieces` --references--> `StoryQuests`  [INFERRED]
  Docs/STORY.md → Assets/_project/AI/Unity/StoryQuests.cs
- `How to play: walk, choose, point, draw, speak, answer` --references--> `DrawPadController`  [INFERRED]
  Website/public/guide.html → Assets/DrawPadController.cs

## Import Cycles
- None detected.

## Hyperedges (group relationships)
- **Scribe record pipeline: notes, templates, model, verifier** — assets_project_ai_core_story_storyscribe_thoth_ai_storyscribe, assets_project_ai_core_scribe_scribefallback_thoth_ai_scribefallback, assets_project_ai_readme_little_scribe, assets_project_ai_readme_maat [EXTRACTED 1.00]
- **Draw, recognise, interpret and learn pipeline** — assets_project_ai_readme_pdollar, assets_project_ai_readme_lexicon, assets_project_ai_readme_rsa, assets_project_ai_readme_conversation [EXTRACTED 1.00]
- **Four answers to the official** — docs_story_answer_names, docs_story_answer_truth, docs_story_answer_lie, docs_story_answer_silence [EXTRACTED 1.00]
- **Saving and loading a story between game, page and server** — website_contract_thothhost, website_public_js_play, website_contract_rest_api, website_contract_save_slots, website_contract_offline_pending_save, assets_project_ai_unity_thothhost_thoth_ai_game_thothhost [EXTRACTED 1.00]
- **Two player join and sync** — website_coop_websocket_connection, website_coop_message_frames, website_coop_thothcoop, website_server_coop, website_public_js_coop, assets_project_ai_unity_coop_coop_thoth_ai_game_coop [EXTRACTED 1.00]
- **From a drawing to the checked strike record** — website_public_guide_sign_matching, website_public_guide_belief_counting, website_public_guide_neighbour_teaching, website_public_guide_strike_decision, website_public_guide_scribe_and_maat [INFERRED 0.85]

## Communities (188 total, 38 thin omitted)

### Community 0 - "Speak Pad and Villager Mind"
Cohesion: 0.03
Nodes (46): ConceptObject, All, ClickRadius, MarkerPosition, Middle, ObjectId, Owner, IStrokeSource (+38 more)

### Community 3 - "Village Society and Strike"
Cohesion: 0.04
Nodes (53): LearnedChoice, Day, Differs, Learned, Ours, Villager, LearnedNeighbours, Decide (+45 more)

### Community 4 - "Side Quest Script and Book"
Cohesion: 0.04
Nodes (56): Spot, Entry, QuestSpot, Id, Name, SavedSide, Card, Id (+48 more)

### Community 5 - "UI Kit Building Blocks"
Cohesion: 0.09
Nodes (4): BeliefRow, HieroglyphRenderer, UIKit, Letters

### Community 6 - "Life Simulation People"
Cohesion: 0.06
Nodes (38): LifeSimulation, DayPart, DayShare, DaysLate, IsNight, IsQuiet, Memory, PastQuarrels (+30 more)

### Community 7 - "Dictionary Panel UI"
Cohesion: 0.05
Nodes (10): DictionaryController, IconRect, IsAnyOpen, IsOpen, CustomSprites, DictionaryPanelView, DiscardDrawing, SaveDrawing (+2 more)

### Community 8 - "Play Mode Check Helpers"
Cohesion: 0.12
Nodes (8): SoundCheck, StoryCheck, Player, Quests, Rising, Story, World, StrikeCheck

### Community 9 - "Training Village"
Cohesion: 0.07
Nodes (26): LearnedPolicy, KeepsThresholds, VillageState, HandWrittenPolicy, IVillagePolicy, PayRule, RandomPolicy, TrainingVillage (+18 more)

### Community 10 - "Side Quest Runtime"
Cohesion: 0.07
Nodes (22): BakerRun, Baker, BasketLook, BasketRun, CanLookAgain, QuarrelRun, Record, SideGoal (+14 more)

### Community 11 - "AI World and Glyph Labels"
Cohesion: 0.03
Nodes (50): AIWorld, ArabicFont, Bar, CanShareWord, Concepts, Dashboard, Effects, Experience (+42 more)

### Community 12 - "Teacher Teaches Player"
Cohesion: 0.06
Nodes (29): PlayerModel, HasEvidence, OwnSigns, SignOption, Drawing, Probability, Sign, Utility (+21 more)

### Community 13 - "Stone Ending and Story Text"
Cohesion: 0.06
Nodes (31): StoryText, Arabic, English, Labels, MirrorRow, IsSkipped, Real, Truth (+23 more)

### Community 14 - "Village Residents and Bubbles"
Cohesion: 0.06
Nodes (23): LifeTalk, All, TalkLine, Speaker, Text, LifeBubbles, Visible, Talk (+15 more)

### Community 15 - "Story Mode Core Flow"
Cohesion: 0.04
Nodes (40): StoryMode, HoldsFriendBack, Amennakht, AsksForThing, AtGathering, CoversGame, Endings, Film (+32 more)

### Community 16 - "Story Script Loading"
Cohesion: 0.04
Nodes (53): DifficultyPreset, ActThreshold, Help, HungerPerDay, MutationProbability, DifficultyTuning, MistakesForMore, SuccessesForLess (+45 more)

### Community 17 - "Save and Co-op Checks"
Cohesion: 0.05
Nodes (23): ICoopLink, IsHost, CoopCheck, Meryt, Player, Story, Water, World (+15 more)

### Community 18 - "Papyrus Screen and Glyph Panel"
Cohesion: 0.05
Nodes (19): Choice, GlyphCell, GlyphPanel, CloseButton, IsOpen, Reading, MapPicture, Disc (+11 more)

### Community 19 - "Villager Brain"
Cohesion: 0.09
Nodes (17): MindSnapshot, Beliefs, GlyphId, Guess, IsConfident, Place, PlaceBoost, State (+9 more)

### Community 20 - "Life Trainer and Events"
Cohesion: 0.06
Nodes (30): LifeTrainer, Learned, LifeEventKind, Apologized, Calmed, Fell, GotUpAlone, GreetsWarmly (+22 more)

### Community 21 - "Chapters and Quest Book"
Cohesion: 0.09
Nodes (18): QuestBook, All, Notes, Pieces, Chapter, Arrival, EmptyBowl, FirstWord (+10 more)

### Community 22 - "World Texts in Glyphs"
Cohesion: 0.06
Nodes (25): PlayerVocabulary, Reading, Lines, Summary, Total, Understood, ReadSign, Concept (+17 more)

### Community 23 - "Stroke Points and Sign Cards"
Cohesion: 0.08
Nodes (12): GlyphTemplateFile, Gesture, Cloud, Samples, Point, SeedGlyphs, StrokeClip, SignCard (+4 more)

### Community 24 - "Life Script and Rules"
Cohesion: 0.04
Nodes (44): LifeRules, BumpChance, BumpFall, BumpWithin, CalmWithin, DaySeconds, GreetAgain, HelpFrom (+36 more)

### Community 25 - "Story Screen and Co-op HUD"
Cohesion: 0.05
Nodes (30): CoopHud, DifficultyPicker, Buttons, HelpNotice, IsVisible, StoryScreen, Asked, BeginButton (+22 more)

### Community 27 - "Arabic Text and Speech Lines"
Cohesion: 0.07
Nodes (19): ArabicText, LineCache, Lines, SpeechEvent, Asking, Confused, LearnedFromOther, PlayerCorrect (+11 more)

### Community 28 - "Side Quest and Presenter Checks"
Cohesion: 0.11
Nodes (11): PresenterCheck, Learning, Page, Story, World, SideQuestCheck, Book, Player (+3 more)

### Community 29 - "Sign Recognizer"
Cohesion: 0.10
Nodes (10): LearningCurve, Step, GlyphTemplates, Drawings, Id, HandNoise, PDollarRecognizer, GlyphIds (+2 more)

### Community 30 - "JSON Reader"
Cohesion: 0.08
Nodes (10): Part, IsThere, Json, Text, JsonValue, IsFlag, IsNull, Items (+2 more)

### Community 31 - "Museum Hall and Night"
Cohesion: 0.07
Nodes (8): MuseumHall, FirstSign, Papyrus, Picture, VillageNight, Darkness, Warmth, VillagePlaces

### Community 32 - "Lexicon and Pragmatics"
Cohesion: 0.11
Nodes (11): Lexicon, Concepts, KnownGlyphs, PlaceModel, KnownPlaces, Pragmatics, SceneContext, NearbyObjects (+3 more)

### Community 33 - "AI Data Loading and Places"
Cohesion: 0.06
Nodes (14): Place, English, Id, Radius, X, Z, PlaceLessons, ThingSpot (+6 more)

### Community 34 - "Required Story Quests"
Cohesion: 0.09
Nodes (14): StoryQuests, AnswerShown, AskButton, AskTarget, Book, Carries, Destination, Height (+6 more)

### Community 35 - "Co-op World State"
Cohesion: 0.10
Nodes (18): CoopPage, Concept, Drawing, IsReal, CoopWorld, Ack, Answer, Book (+10 more)

### Community 36 - "Data Files in Tests"
Cohesion: 0.11
Nodes (3): TestData, ProjectFolder, Tuning

### Community 37 - "Play Page Script"
Cohesion: 0.09
Nodes (42): address, askGame(), canvas, checkPlayer(), coopBefore, copyInvitation(), drawCoop(), drawProgress() (+34 more)

### Community 38 - "Story Log and Tests"
Cohesion: 0.12
Nodes (7): StoryLog, Events, HasSkipped, IsSkipping, ChapterEndTests, Game, StoryTests

### Community 39 - "Map Screen"
Cohesion: 0.08
Nodes (12): MapScreen, BookButton, BookText, CloseButton, IsOpen, IsPassing, Reached, Selected (+4 more)

### Community 40 - "Play Mode Checks"
Cohesion: 0.08
Nodes (7): AITestSmoke, MoreSignsCheck, World, PlayModeCheck, Name, Report, ThreeBars

### Community 41 - "Villager Body Movement"
Cohesion: 0.08
Nodes (14): PlaceDemo, IsInLibrary, Note, Member, VillagerBody, Arms, Facing, IsInside (+6 more)

### Community 42 - "Papyrus Reading Session"
Cohesion: 0.08
Nodes (25): PapyrusCatalogue, PapyrusReading, IsSure, Top, PapyrusSession, ByMachine, ByPlayer, CanPlayerRead (+17 more)

### Community 43 - "Scribe Request and Fallback"
Cohesion: 0.11
Nodes (14): ScribeFallback, ScribeEvent, Action, Day, Id, IsLearning, Reason, Target (+6 more)

### Community 44 - "Scribe Verifier Vocabulary"
Cohesion: 0.05
Nodes (42): Say, All, Already, And, Because, Borrow, ByDay, Complain (+34 more)

### Community 45 - "Story Save and Host"
Cohesion: 0.06
Nodes (31): SavedPage, Concept, CreatedAt, Drawing, Id, Png, Translation, StorySave (+23 more)

### Community 46 - "Isometric Occlusion"
Cohesion: 0.11
Nodes (9): IndoorCutaway, AlwaysVisible, AttachedToShell, CutawayMesh, HideWhenObstructing, Shell, Fade, KeepsFloor (+1 more)

### Community 47 - "Presenter Page and Waypoint"
Cohesion: 0.06
Nodes (22): Bubble, ObjectMarker, Target, PresenterPage, CloseButton, HidesScreen, IsOpen, LearningButton (+14 more)

### Community 48 - "Server Test Helpers"
Cohesion: 0.11
Nodes (21): readConfig(), repo, connect(), pair(), quickServer(), rawPlayer(), sleep(), css (+13 more)

### Community 49 - "Web Contracts and Pages"
Cohesion: 0.08
Nodes (30): Website contract, Accounts and thoth_session cookie, Folder ownership per agent, Claim: the papyrus scene is part of the web version, JSON API under /api, Three save slots with summary, window.ThothHost page to game bridge, Two players in one village (co-op contract) (+22 more)

### Community 50 - "Museum Film"
Cohesion: 0.11
Nodes (16): Actor, Face, IsHere, MuseumFilm, Dark, Gold, IsOver, Length (+8 more)

### Community 51 - "Village Smoke Checks"
Cohesion: 0.15
Nodes (3): MotionWatch, PlayerLessonCheck, VillageSmoke

### Community 52 - "Village Interaction UI"
Cohesion: 0.11
Nodes (9): LanguageCheck, GlyphSpeechVillager, Body, Bubble, Place, InteractableObject, InteractableVillager, VillageInteractionUI (+1 more)

### Community 53 - "Home Page Script"
Cohesion: 0.12
Nodes (37): along(), answer(), arc(), ask(), at(), beliefs(), bringMerytIntoSight(), calm (+29 more)

### Community 54 - "Villager Arms and Atmosphere"
Cohesion: 0.11
Nodes (9): Arm, Hand, Length, Shoulder, VillagerArms, IsBusy, Nod, PointingWay (+1 more)

### Community 56 - "Learned Daily Life"
Cohesion: 0.10
Nodes (18): LearnedLife, LifeSenses, Count, Doing, Buy, Calm, Down, Fetch (+10 more)

### Community 57 - "Map Sheet Drawing"
Cohesion: 0.11
Nodes (12): MapSheet, People, Picture, Sheet, ShowsTarget, SideMarkCount, SideSize, MiniMap (+4 more)

### Community 58 - "Guide Page Script"
Cohesion: 0.07
Nodes (33): answer(), bars, beliefs(), button, choice(), choices, columns, contents (+25 more)

### Community 59 - "Rising Village Mood"
Cohesion: 0.08
Nodes (17): VillageMood, Baskets, Life, Light, TradeSeconds, Wind, Worry, RisingTests (+9 more)

### Community 60 - "Concepts and Speaker"
Cohesion: 0.09
Nodes (17): Speaker, Concept, Arabic, ArabicTransliteration, Egyptian, English, Gardiner, Hieroglyph (+9 more)

### Community 61 - "Intro Film"
Cohesion: 0.07
Nodes (23): Ending, Failed, None, Skipped, Watched, IntroFilm, CoversAll, End (+15 more)

### Community 63 - "Scribe Writer and Client"
Cohesion: 0.12
Nodes (10): ModelLine, Arabic, English, Events, ScribeClient, Http, Settings, ScribeWriter (+2 more)

### Community 64 - "Learning Check Questions"
Cohesion: 0.09
Nodes (20): LearningQuestion, Answers, Id, Right, Text, LearningResults, Pairs, Players (+12 more)

### Community 66 - "Agent and Villager Profiles"
Cohesion: 0.06
Nodes (29): VillagerProfile, ForgettingRate, Id, LearningRate, Literacy, Name, Rationality, Society (+21 more)

### Community 67 - "Official Screen and Truth Tags"
Cohesion: 0.09
Nodes (17): Truth, Attested, Imagined, Inferred, TruthLabel, About, Kind, OfficialScreen (+9 more)

### Community 68 - "Chapter End Screen"
Cohesion: 0.09
Nodes (21): TrailerShot, From, Line, Seconds, Size, To, ChapterEndScreen, Caption (+13 more)

### Community 69 - "Village Life Display"
Cohesion: 0.09
Nodes (12): VillageLife, AllLabelsAreApart, Arrived, GatheringPoint, IsFraming, IsTitleVisible, LabelsAreApart, LearnedDecide (+4 more)

### Community 70 - "Save Round-Trip Tests"
Cohesion: 0.14
Nodes (5): JournalLuck, Used, Dictionary, Game, SaveTests

### Community 71 - "Scribe Records and Desk"
Cohesion: 0.07
Nodes (24): ScribeAuthor, Model, Template, ScribeLine, Arabic, ArabicBy, English, EnglishBy (+16 more)

### Community 72 - "Bottom Button Bar"
Cohesion: 0.09
Nodes (14): BottomBar, Clear, Height, IsAsking, IsDayVisible, IsTipVisible, IsVisible, Levels (+6 more)

### Community 73 - "Web Build and Import"
Cohesion: 0.08
Nodes (8): SoundImport, WebBuild, WebImport, WebIntroFilmBuild, callbackOrder, FilmReel, Clip, Unity desktop and phone web builds under /game

### Community 74 - "Word Transmission"
Cohesion: 0.13
Nodes (9): SharedWord, Concept, LearnedGlyph, Mutated, ShownGlyph, Transmission, SharedLanguageTests, Shared (+1 more)

### Community 75 - "Villager Rig Builder"
Cohesion: 0.18
Nodes (3): Bone, Part, VillagerRig

### Community 76 - "Co-op Server Relay"
Cohesion: 0.10
Nodes (18): CODE, createCoop(), accept(), join(), leave(), refuse(), relay(), removeRoom() (+10 more)

### Community 77 - "Maat Verifier Checks"
Cohesion: 0.14
Nodes (6): MaatVerifier, Someone, Verdict, Events, Passed, Reason

### Community 78 - "Chapter and Feature Tuning"
Cohesion: 0.07
Nodes (28): FeatureTuning, AllChapters, ChapterEndings, ChapterMap, ChapterPlaces, DailyLife, Difficulty, Film (+20 more)

### Community 79 - "Mind Dashboard"
Cohesion: 0.17
Nodes (6): MindDashboard, Current, IsOpen, LearningButton, Sections, ShowsLearning

### Community 80 - "Start Guide"
Cohesion: 0.10
Nodes (9): Glow, Strength, Target, StartGuide, IsReading, SharedLanguageText, ShowsThing, ShowsVillager (+1 more)

### Community 81 - "AI Test Scene Camera"
Cohesion: 0.11
Nodes (5): AITestMenu, WindowsBuild, Target, LessonCamera, Top

### Community 82 - "Village Memory"
Cohesion: 0.13
Nodes (16): LifeStory, Surprise, What, Mind, Telling, Listener, Mouths, Of (+8 more)

### Community 83 - "Trust in the Official"
Cohesion: 0.14
Nodes (8): Answer, Lie, Names, Silence, Truth, TrustModel, Villagers, TrustTests

### Community 84 - "Story Days and Journal"
Cohesion: 0.08
Nodes (19): StoryDays, IsOver, ShouldAsk, ShouldStop, JournalQuestion, Choices, Day, True (+11 more)

### Community 86 - "Server Accounts and API"
Cohesion: 0.16
Nodes (22): BusyError, checkPassword(), cleanUsername(), COST, createAccounts(), derive(), hashPassword(), hashQueue (+14 more)

### Community 87 - "Difficulty and Player Help"
Cohesion: 0.12
Nodes (14): PlayerHelp, Difficulty, LastChange, Level, ShowsFootprints, ShowsHints, ShowsMinds, ShowsWaypoint (+6 more)

### Community 89 - "Core Tuning Settings"
Cohesion: 0.08
Nodes (24): PlaceTuning, Prior, RecorderTuning, MinPointDistance, Tuning, Brain, Difficulty, Features (+16 more)

### Community 90 - "Scribe Tests"
Cohesion: 0.22
Nodes (6): ScribeSettings, FakeOllama, Address, Received, ScribeTests, Game

### Community 91 - "Village Map"
Cohesion: 0.09
Nodes (20): ChapterStop, About, Chapter, Place, X, Z, Landmark, Id (+12 more)

### Community 92 - "Story Music Playback"
Cohesion: 0.09
Nodes (17): StoryMusic, Ahead, Calm, Cutoff, Drift, Hush, Instead, IsMuted (+9 more)

### Community 93 - "Maat Weighing"
Cohesion: 0.27
Nodes (4): Claim, Lie, Weighing, Said

### Community 94 - "Life, Menu and Stay Checks"
Cohesion: 0.11
Nodes (11): LifeCheck, Life, Residents, World, MenuCheck, StayCheck, Story, World (+3 more)

### Community 95 - "Co-op Page Connection"
Cohesion: 0.15
Nodes (15): CODE, FOR_GAME, openCoop(), connect(), dropped(), flush(), friendGone(), link (+7 more)

### Community 96 - "Presentation Tuning"
Cohesion: 0.09
Nodes (22): PresentationTuning, AmberFrom, BarSeconds, GestureSeconds, GoldFrom, HeadTiltDegrees, HeadTurnDegrees, LessonSeconds (+14 more)

### Community 98 - "Story Event Writer"
Cohesion: 0.14
Nodes (13): StoryEvent, Action, Concept, Count, Day, DaysLate, IsConfirmed, IsSkipped (+5 more)

### Community 100 - "Language and Village Menus"
Cohesion: 0.16
Nodes (7): WorldSign, MeaningEnglish, Name, Signs, LanguageMenu, VillageMenu, GlyphScroll

### Community 101 - "Quarrels and Deeds"
Cohesion: 0.10
Nodes (19): DeedKind, Carried, Helped, MadePeace, PassedBy, Taught, QuarrelRecord, A (+11 more)

### Community 102 - "Player Dictionary Writing"
Cohesion: 0.17
Nodes (4): PlayerDictionary, DictionaryStorage, Changes, Now

### Community 103 - "Save Keeper"
Cohesion: 0.10
Nodes (3): SaveKeeper, CanSave, Saves

### Community 104 - "Mind Overlay"
Cohesion: 0.11
Nodes (13): MindOverlay, AboveHead, Anchor, Bubble, HasBars, IsTeaching, IsVisible, MindHeight (+5 more)

### Community 105 - "Saves Page Script"
Cohesion: 0.20
Nodes (20): ago(), arabicCount(), askFirst(), chapterOf(), chapters, drawStone(), drawTimes(), ending (+12 more)

### Community 106 - "Day and Time HUD"
Cohesion: 0.18
Nodes (4): DayTimeHudController, CurrentDay, NormalizedDayProgress, TotalDays

### Community 107 - "Draw Pad Strokes"
Cohesion: 0.16
Nodes (5): DrawPadController, Strokes, DrawPadStrokeSource, Locked, Strokes

### Community 108 - "Chapter Summary"
Cohesion: 0.12
Nodes (17): ChapterStart, Chapter, Events, Notes, Trust, ChapterSummary, Chapter, Choice (+9 more)

### Community 110 - "Co-op Session"
Cohesion: 0.13
Nodes (12): Coop, Friend, FriendIsAway, FriendIsBusy, FriendIsHere, FriendName, FriendTalksTo, Instance (+4 more)

### Community 111 - "Interactable Objects"
Cohesion: 0.16
Nodes (3): IsInteractable, DisplayName, LabelPosition

### Community 113 - "Co-op Guest Actions"
Cohesion: 0.15
Nodes (12): CoopDid, Concept, Drawing, HasMind, Kind, Line, Mind, N (+4 more)

### Community 115 - "Person Profile Fields"
Cohesion: 0.11
Nodes (19): PersonProfile, About, Carries, Cloth, Company, Day, Home, Id (+11 more)

### Community 116 - "Server Static Files"
Cohesion: 0.17
Nodes (16): brotli, COMPRESS, createBuilds(), createPages(), send(), squeezer(), extensionOf(), gzip (+8 more)

### Community 117 - "Click and Touch Movement"
Cohesion: 0.16
Nodes (4): VillageClickMovement, VillageTouch, IsTouching, How to play: walk, choose, point, draw, speak, answer

### Community 118 - "Society Tuning"
Cohesion: 0.11
Nodes (18): SocietyTuning, CanSpare, FullStore, HungerPerDay, HungerWeight, MaatHunger, MaatLateness, MaatStrike (+10 more)

### Community 119 - "Keys and Commands"
Cohesion: 0.22
Nodes (3): AIDebugHotkeys, Commands, IsExporting

### Community 120 - "Bottom Bar Check"
Cohesion: 0.25
Nodes (4): BarCheck, Bar, Player, World

### Community 121 - "Dictionary Sketch Canvas"
Cohesion: 0.16
Nodes (3): DictionarySketch, HasInk, Locked

### Community 122 - "Fake Friend and Build Tools"
Cohesion: 0.13
Nodes (13): address, argv, bare, came(), counts, leave(), send(), socket (+5 more)

### Community 123 - "READMEs and AI Overview"
Cohesion: 0.24
Nodes (4): AI README (models, phases, data), Project README (THOTH & MA'AT), AI Hackathon 2026 (Arab Open University, AI Summit 2026), THOTH & MA'AT: language-building social simulation in Deir el-Medina, c. 1157 BCE

### Community 124 - "Recognizer Bench"
Cohesion: 0.21
Nodes (6): RecognizerBench, Canvas, DrawingPaper, IsOpen, Source, Verdict

### Community 125 - "Guide and Story Pages"
Cohesion: 0.17
Nodes (14): Seven chapters in save summaries, Guide: story, how to play, the AI, history, Amennakht (real Scribe of the Tomb), Deir el-Medina strike, year 29 of Ramesses III, Easy, Normal, Hard and Adaptive levels, Meryt (imagined woman at the well), Claim: the papyrus scene is left out on the web, Rosetta Stone (+6 more)

### Community 126 - "Server Save Slots"
Cohesion: 0.23
Nodes (12): createLocks(), createQueue(), checkSave(), cleanSummary(), createSaves(), folderName(), isWindowsDevice(), packState() (+4 more)

### Community 127 - "Teaching Strategy Bandit"
Cohesion: 0.27
Nodes (6): TeachingStrategy, Bring, Mime, Point, Redraw, TeachingStrategyBandit

### Community 128 - "Recognizer Tuning and Variation"
Cohesion: 0.14
Nodes (9): RecognizerTuning, ConfidentThreshold, DistanceScale, Epsilon, MaxLearnedExamples, NewGlyphThreshold, RotationSearchDegrees, SampleCount (+1 more)

### Community 129 - "Little Scribe Model"
Cohesion: 0.19
Nodes (4): Layer, LittleScribe, Name, Weights

### Community 130 - "Presenter Guide and Demo"
Cohesion: 0.16
Nodes (11): MuseumCheck, Presenter guide, 5-minute demo script, Learning check: same three questions before and after, Presenter page: seven prepared moments, Five optional side quests that change nothing about the strike, Lie to protect them: no grain, falsified record, Give the names: everyone eats, trust collapses (+3 more)

### Community 131 - "Resource Meters"
Cohesion: 0.21
Nodes (5): ResourceMetersController, Grammery, Maat, MaxGrammery, MaxMaat

### Community 133 - "Server App and Database"
Cohesion: 0.21
Nodes (9): CONTENT_POLICY, createApp(), handle(), setSecurityHeaders(), backupDaily(), openDatabase(), describeClient(), networkOf() (+1 more)

### Community 134 - "Village Society Design Notes"
Cohesion: 0.18
Nodes (7): RisingStory, True answers for judges, Chapter end pages and trailers built from the game log, Story and daily life (Arabic), Plot: a student invents signs that end up carved on the museum stone, Chapter quests and seven memory pieces, Village light, baskets and talk rise with the story

### Community 135 - "Sound Tuning"
Cohesion: 0.14
Nodes (14): SoundTuning, Birds, Ducked, DullHertz, Effects, Enabled, FadeSeconds, Film (+6 more)

### Community 137 - "Browser Save Store"
Cohesion: 0.23
Nodes (3): BrowserStore, CanLeave, IsThere

### Community 138 - "Story Check Modes"
Cohesion: 0.08
Nodes (7): BasketCheck, StoryEasy, StoryEnding, StoryFilm, StoryHard, StoryMistakes, StoryStarts

### Community 141 - "Papyrus CNN and Web Notes"
Cohesion: 0.15
Nodes (11): Never commit AKU-PAL images or builds containing them, Browser version with Node.js server, accounts and saves, engines, node, name, private, scripts, load (+3 more)

### Community 143 - "Site Page Helpers"
Cohesion: 0.24
Nodes (8): api(), ApiError, both(), drawHeader(), link(), me(), setLanguage(), signOut()

### Community 144 - "Recognition Results"
Cohesion: 0.17
Nodes (11): GlyphScore, Recognition, BestScore, GlyphId, Level, Ranked, RecognitionLevel, Confident (+3 more)

### Community 146 - "Villager Mind States"
Cohesion: 0.18
Nodes (11): MindState, AwaitingConfirm, Confused, Guessing, Idle, Learned, Listening, Teaching (+3 more)

### Community 147 - "Simulation Tuning"
Cohesion: 0.18
Nodes (11): SimulationTuning, Games, Interactions, RightObjectChance, Signs, Student, StudentTuning, Games (+3 more)

### Community 150 - "Transmission Tuning"
Cohesion: 0.20
Nodes (10): TransmissionTuning, KnowThreshold, MutationProbability, Seed, Variation, VariationTuning, MaxBend, MaxStretch (+2 more)

### Community 153 - "Scalability Measurements"
Cohesion: 0.20
Nodes (7): Can it grow? (scalability measurements), Limits: look-alike signs, less certainty with more words, RL needs retraining, Measured cost with 10, 50 and 100 villagers, Proposal for the seven words from 20 to 27 (not built), net8.0, Roadmap: 27 words, free sentences, bigger village, real-player learning check, Microsoft.NET.Sdk

### Community 154 - "Teaching Tuning"
Cohesion: 0.22
Nodes (9): TeachingTuning, ContextWeight, Exploration, InkCost, KnowThreshold, LearnedThreshold, MaxTries, Seed (+1 more)

### Community 156 - "Stroke Recorder"
Cohesion: 0.31
Nodes (3): StrokeRecorder, Locked, Strokes

### Community 158 - "Browser Co-op Link"
Cohesion: 0.32
Nodes (3): BrowserLink, IsHost, IsThere

### Community 161 - "Lexicon Tuning"
Cohesion: 0.29
Nodes (7): LexiconTuning, Failure, FailureSpread, Prior, Social, Success, Teach

### Community 162 - "Story Event Kinds"
Cohesion: 0.29
Nodes (7): StoryEventKind, Choice, Joined, Passed, Read, Strike, Taught

### Community 163 - "Scribe Model Evaluation Notes"
Cohesion: 0.38
Nodes (5): Five example scribe records (qwen3.5:4b), Example strike records: model lines and lines Ma'at replaced, Large language model setup (comparison only), qwen3.5:4b on Ollama, kept only for comparison, ScribeBench: 20 example games through the large model

### Community 164 - "Bar Modes"
Cohesion: 0.29
Nodes (7): Mode, Free, Hidden, Official, Pad, Stay, Story

### Community 167 - "Hand Noise Tuning"
Cohesion: 0.33
Nodes (6): HandNoiseTuning, MaxRotationDegrees, MaxScale, MaxStretch, MinScale, Wobble

### Community 169 - "Player Knowledge Panel"
Cohesion: 0.33
Nodes (4): PlayerKnowledgePanel, IsVisible, Title, VisibleHeight

### Community 170 - "Server Admin Commands"
Cohesion: 0.33
Nodes (5): randomPassword(), accounts, [command, username], { dataFolder }, db

### Community 172 - "Guide Tuning"
Cohesion: 0.40
Nodes (5): GuideTuning, Thing, ThingRadius, Villager, VillagerRadius

### Community 173 - "Side Quest Ways"
Cohesion: 0.40
Nodes (5): Way, Alone, Apology, None, Together

### Community 174 - "Speech Tuning"
Cohesion: 0.50
Nodes (4): SpeechTuning, BubbleSeconds, GlyphSeconds, Seed

### Community 175 - "Papyrus Tuning"
Cohesion: 0.50
Nodes (4): PapyrusTuning, Enabled, Signs, Sure

### Community 177 - "Story Openings"
Cohesion: 0.50
Nodes (4): Opening, FreePlay, Story, Title

### Community 178 - "Brain Tuning"
Cohesion: 0.67
Nodes (3): BrainTuning, ActThreshold, MaxTries

### Community 179 - "Pragmatics Tuning"
Cohesion: 0.67
Nodes (3): PragmaticsTuning, NearbyBoost, PointedBoost

### Community 180 - "Shared Language Tuning"
Cohesion: 0.67
Nodes (3): SharedLanguageTuning, Belief, Villagers

### Community 181 - "Quest Notes"
Cohesion: 0.67
Nodes (3): QuestNote, Events, Text

## Ambiguous Edges - Review These
- `Claim: the papyrus scene is part of the web version` → `Claim: the papyrus scene is left out on the web`  [AMBIGUOUS]
  Website/public/guide.html · relation: conceptually_related_to

## Knowledge Gaps
- **1462 isolated node(s):** `CurrentDay`, `TotalDays`, `NormalizedDayProgress`, `Strokes`, `Grammery` (+1457 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 1807 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **38 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `AIWorld` connect `AI World and Glyph Labels` to `Recognizer Tuning and Variation`, `Speak Pad and Villager Mind`, `Unity Imports and UI Base`, `Side Quest Script and Book`, `UI Kit Building Blocks`, `Play Mode Check Helpers`, `Training Village`, `Teacher Teaches Player`, `Stone Ending and Story Text`, `Village Residents and Bubbles`, `Story Mode Core Flow`, `Story Script Loading`, `Scribe Vocabulary Splitting`, `Papyrus Screen and Glyph Panel`, `Co-op Friend Avatar`, `Knowledge Effects`, `Save and Co-op Checks`, `World Texts in Glyphs`, `Stroke Points and Sign Cards`, `Story Screen and Co-op HUD`, `Arabic Text and Speech Lines`, `Side Quest and Presenter Checks`, `Sign Recognizer`, `Museum Hall and Night`, `AI Data Loading and Places`, `Required Story Quests`, `Map Screen`, `Play Mode Checks`, `Villager Body Movement`, `Player Knowledge Panel`, `Story Save and Host`, `Isometric Occlusion`, `Presenter Page and Waypoint`, `Web Contracts and Pages`, `Village Smoke Checks`, `Village Interaction UI`, `Villager Arms and Atmosphere`, `Map Sheet Drawing`, `Rising Village Mood`, `Concepts and Speaker`, `Learning Things Menu`, `Learning Check Questions`, `Scene Object Builders`, `Agent and Villager Profiles`, `Official Screen and Truth Tags`, `Chapter End Screen`, `Village Life Display`, `Bottom Button Bar`, `Mind Dashboard`, `Start Guide`, `AI Test Scene Camera`, `Difficulty and Player Help`, `Build Self Check`, `Core Tuning Settings`, `Story Music Playback`, `Life, Menu and Stay Checks`, `Language and Village Menus`, `Player Dictionary Writing`, `Save Keeper`, `Mind Overlay`, `Co-op Session`, `Co-op Word and Sign Events`, `Keys and Commands`, `Bottom Bar Check`, `READMEs and AI Overview`?**
  _High betweenness centrality (0.120) - this node is a cross-community bridge._
- **What connects `CurrentDay`, `TotalDays`, `NormalizedDayProgress` to the rest of the system?**
  _1462 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Speak Pad and Villager Mind` be split into smaller, more focused modules?**
  _Cohesion score 0.028708133971291867 - nodes in this community are weakly interconnected._
- **Why does `StoryMode` connect `Story Mode Core Flow` to `Speak Pad and Villager Mind`, `Shared Namespaces and Imports`, `Unity Imports and UI Base`, `Dictionary Panel UI`, `Play Mode Check Helpers`, `AI World and Glyph Labels`, `Scribe Vocabulary Splitting`, `Stone Ending and Story Text`, `Story Script Loading`, `Save and Co-op Checks`, `Papyrus Screen and Glyph Panel`, `Knowledge Effects`, `Chapters and Quest Book`, `Stroke Points and Sign Cards`, `Story Screen and Co-op HUD`, `JSON Writer for Saves`, `Side Quest and Presenter Checks`, `Museum Hall and Night`, `AI Data Loading and Places`, `Required Story Quests`, `Co-op World State`, `Story Log and Tests`, `Villager Body Movement`, `Story Save and Host`, `Presenter Page and Waypoint`, `Story Openings`, `Villager Arms and Atmosphere`, `Rising Village Mood`, `Intro Film`, `Learning Things Menu`, `Scene Object Builders`, `Official Screen and Truth Tags`, `Chapter End Screen`, `Save Round-Trip Tests`, `Scribe Records and Desk`, `AI Test Scene Camera`, `Trust in the Official`, `Story Days and Journal`, `Story Cues and Narration`, `Build Self Check`, `Life, Menu and Stay Checks`, `Story Scribe Notes`, `Save Keeper`, `Chapter Summary`, `Co-op Session`, `Co-op Word and Sign Events`, `Keys and Commands`?**
  _High betweenness centrality (0.059) - this node is a cross-community bridge._
- **Should `Shared Namespaces and Imports` be split into smaller, more focused modules?**
  _Cohesion score 0.05843768634466309 - nodes in this community are weakly interconnected._
- **Why does `StorySave` connect `Story Save and Host` to `Shared Namespaces and Imports`, `Agent and Villager Profiles`, `Co-op World State`, `Side Quest Script and Book`, `Save Round-Trip Tests`, `Player Dictionary Writing`, `Training Village`, `Story Mode Core Flow`, `Web Contracts and Pages`, `Trust in the Official`, `Chapters and Quest Book`, `Difficulty and Player Help`, `Stroke Points and Sign Cards`, `JSON Writer for Saves`, `JSON Reader`?**
  _High betweenness centrality (0.057) - this node is a cross-community bridge._

### Low-confidence Hints
_AMBIGUOUS edges — the extractor was unsure. Verify before acting on these._

- **What is the exact relationship between `Claim: the papyrus scene is part of the web version` and `Claim: the papyrus scene is left out on the web`?**
  _Edge tagged AMBIGUOUS (relation: conceptually_related_to) - confidence is low._