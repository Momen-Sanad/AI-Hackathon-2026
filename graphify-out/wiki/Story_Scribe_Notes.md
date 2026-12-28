# Story Scribe Notes

> 22 nodes · cohesion 0.17

## Key Concepts

- **StoryScribeTests.Play()** (21 connections) — `Assets/_project/AI/Tests/EditMode/StoryScribeTests.cs`
- **StoryMode.SkipChapter()** (16 connections) — `Assets/_project/AI/Unity/StoryMode.cs`
- **StoryScribe.Ask()** (15 connections) — `Assets/_project/AI/Core/Story/StoryScribe.cs`
- **StoryDays.NextDay()** (10 connections) — `Assets/_project/AI/Core/Story/StoryDays.cs`
- **StoryLog.DayPassed()** (10 connections) — `Assets/_project/AI/Core/Story/StoryLog.cs`
- **StoryScribe.Write()** (9 connections) — `Assets/_project/AI/Core/Story/StoryScribe.cs`
- **StoryScribeTests** (9 connections) — `Assets/_project/AI/Tests/EditMode/StoryScribeTests.cs`
- **ScribeRequest.DaysLate()** (8 connections) — `Assets/_project/AI/Core/Scribe/ScribeRequest.cs`
- **StoryScribeTests.MaatLetsTheTemplatesThrough()** (8 connections) — `Assets/_project/AI/Tests/EditMode/StoryScribeTests.cs`
- **VillageLife.ShowDay()** (8 connections) — `Assets/_project/AI/Unity/VillageLife.cs`
- **StoryMode.MovePlayer()** (7 connections) — `Assets/_project/AI/Unity/StoryMode.cs`
- **StoryLog.Add()** (6 connections) — `Assets/_project/AI/Core/Story/StoryLog.cs`
- **StoryLog.Strike()** (6 connections) — `Assets/_project/AI/Core/Story/StoryLog.cs`
- **StoryMode.PrepareDays()** (6 connections) — `Assets/_project/AI/Unity/StoryMode.cs`
- **StoryScribe** (5 connections) — `Assets/_project/AI/Core/Story/StoryScribe.cs`
- **StoryScribeTests.ASkippedStrikeIsNotGivenToTheScribe()** (5 connections) — `Assets/_project/AI/Tests/EditMode/StoryScribeTests.cs`
- **StoryScribeTests.SkippedLessonsBeforeTheStrikeDoNotMatter()** (5 connections) — `Assets/_project/AI/Tests/EditMode/StoryScribeTests.cs`
- **StoryScribeTests.TheScribeCountsTheSameDaysOfLateness()** (5 connections) — `Assets/_project/AI/Tests/EditMode/StoryScribeTests.cs`
- **StoryScribeTests.EveryEventOfTheScribeHappened()** (4 connections) — `Assets/_project/AI/Tests/EditMode/StoryScribeTests.cs`
- **StoryScribeTests.OnlyWhatHasADayIsSent()** (4 connections) — `Assets/_project/AI/Tests/EditMode/StoryScribeTests.cs`
- **QuestBook.IsMainDone()** (3 connections) — `Assets/_project/AI/Core/Story/Quests.cs`
- **StoryScribe.Action()** (3 connections) — `Assets/_project/AI/Core/Story/StoryScribe.cs`

## Relationships

- [Story Log and Tests](Story_Log_and_Tests.md) (22 shared connections)
- [Village Society and Strike](Village_Society_and_Strike.md) (9 shared connections)
- [Scribe Request and Fallback](Scribe_Request_and_Fallback.md) (7 shared connections)
- [Data Files in Tests](Data_Files_in_Tests.md) (6 shared connections)
- [Chapters and Quest Book](Chapters_and_Quest_Book.md) (4 shared connections)
- [Story Event Writer](Story_Event_Writer.md) (4 shared connections)
- [Speak Pad and Villager Mind](Speak_Pad_and_Villager_Mind.md) (4 shared connections)
- [Story Mode Core Flow](Story_Mode_Core_Flow.md) (4 shared connections)
- [Side Quest and Presenter Checks](Side_Quest_and_Presenter_Checks.md) (3 shared connections)
- [Maat Verifier Checks](Maat_Verifier_Checks.md) (3 shared connections)
- [Story Cues and Narration](Story_Cues_and_Narration.md) (3 shared connections)
- [Village Life Display](Village_Life_Display.md) (3 shared connections)

## Source Files

- `Assets/_project/AI/Core/Scribe/ScribeRequest.cs`
- `Assets/_project/AI/Core/Story/Quests.cs`
- `Assets/_project/AI/Core/Story/StoryDays.cs`
- `Assets/_project/AI/Core/Story/StoryLog.cs`
- `Assets/_project/AI/Core/Story/StoryScribe.cs`
- `Assets/_project/AI/Tests/EditMode/StoryScribeTests.cs`
- `Assets/_project/AI/Unity/StoryMode.cs`
- `Assets/_project/AI/Unity/VillageLife.cs`

## Audit Trail

- EXTRACTED: 89 (66%)
- INFERRED: 45 (34%)
- AMBIGUOUS: 0 (0%)

---

*Part of the graphify knowledge wiki. See [index](index.md) to navigate.*