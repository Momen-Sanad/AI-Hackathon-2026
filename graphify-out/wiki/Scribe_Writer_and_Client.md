# Scribe Writer and Client

> 35 nodes · cohesion 0.12

## Key Concepts

- **ScribeWriter** (20 connections) — `Assets/_project/AI/Core/Scribe/ScribeWriter.cs`
- **ScribeClient** (19 connections) — `Assets/_project/AI/Core/Scribe/ScribeClient.cs`
- **ScribeWriter.Write()** (19 connections) — `Assets/_project/AI/Core/Scribe/ScribeWriter.cs`
- **ScribeClient.Body()** (12 connections) — `Assets/_project/AI/Core/Scribe/ScribeClient.cs`
- **ModelLine** (11 connections) — `Assets/_project/AI/Core/Scribe/ScribeClient.cs`
- **ScribeClient.Ask()** (11 connections) — `Assets/_project/AI/Core/Scribe/ScribeClient.cs`
- **ScribeWriter.Line()** (11 connections) — `Assets/_project/AI/Core/Scribe/ScribeWriter.cs`
- **ScribeWriter.WriteSlowly()** (11 connections) — `Assets/_project/AI/Core/Scribe/ScribeWriter.cs`
- **ScribeWriter.Write()** (10 connections) — `Assets/_project/AI/Core/Scribe/ScribeWriter.cs`
- **LittleScribeTests** (8 connections) — `Assets/_project/AI/Tests/EditMode/LittleScribeTests.cs`
- **LittleScribeTests.Load()** (8 connections) — `Assets/_project/AI/Tests/EditMode/LittleScribeTests.cs`
- **ScribeClient.WarmUp()** (7 connections) — `Assets/_project/AI/Core/Scribe/ScribeClient.cs`
- **ScribeWriter.WarmUp()** (7 connections) — `Assets/_project/AI/Core/Scribe/ScribeWriter.cs`
- **LittleScribeTests.CancellingGivesTheTemplates()** (7 connections) — `Assets/_project/AI/Tests/EditMode/LittleScribeTests.cs`
- **LittleScribeTests.ItWritesAtLeastAsManyTrueLinesAsTheLargeModel()** (7 connections) — `Assets/_project/AI/Tests/EditMode/LittleScribeTests.cs`
- **LittleScribeTests.TheSameGameGetsTheSameRecord()** (7 connections) — `Assets/_project/AI/Tests/EditMode/LittleScribeTests.cs`
- **LittleScribeTests.WithoutThreadsItWritesTheSame()** (7 connections) — `Assets/_project/AI/Tests/EditMode/LittleScribeTests.cs`
- **CancellationToken** (7 connections)
- **ScribeBench.Main()** (7 connections) — `Tools/ScribeBench/Program.cs`
- **LittleScribe.Parse()** (6 connections) — `Assets/_project/AI/Core/Scribe/LittleScribe.cs`
- **ScribeClient.Facts()** (6 connections) — `Assets/_project/AI/Core/Scribe/ScribeClient.cs`
- **ScribeClient.Post()** (5 connections) — `Assets/_project/AI/Core/Scribe/ScribeClient.cs`
- **ScribeClient.Read()** (5 connections) — `Assets/_project/AI/Core/Scribe/ScribeClient.cs`
- **ScribeClient.Options()** (4 connections) — `Assets/_project/AI/Core/Scribe/ScribeClient.cs`
- **LittleScribeTests.ABrokenFileSaysSo()** (4 connections) — `Assets/_project/AI/Tests/EditMode/LittleScribeTests.cs`
- *... and 10 more nodes in this community*

## Relationships

- [Scribe Request and Fallback](Scribe_Request_and_Fallback.md) (25 shared connections)
- [Scribe Tests](Scribe_Tests.md) (17 shared connections)
- [Training Village](Training_Village.md) (8 shared connections)
- [Little Scribe Model](Little_Scribe_Model.md) (7 shared connections)
- [Story Log and Tests](Story_Log_and_Tests.md) (6 shared connections)
- [Maat Verifier Checks](Maat_Verifier_Checks.md) (5 shared connections)
- [Shared Namespaces and Imports](Shared_Namespaces_and_Imports.md) (5 shared connections)
- [JSON Writer for Saves](JSON_Writer_for_Saves.md) (4 shared connections)
- [Scribe Records and Desk](Scribe_Records_and_Desk.md) (4 shared connections)
- [Data Files in Tests](Data_Files_in_Tests.md) (4 shared connections)
- [Story Script Loading](Story_Script_Loading.md) (2 shared connections)
- [Stroke Points and Sign Cards](Stroke_Points_and_Sign_Cards.md) (2 shared connections)

## Source Files

- `Assets/_project/AI/Core/Scribe/LittleScribe.cs`
- `Assets/_project/AI/Core/Scribe/ScribeClient.cs`
- `Assets/_project/AI/Core/Scribe/ScribeWriter.cs`
- `Assets/_project/AI/Tests/EditMode/LittleScribeTests.cs`
- `Tools/ScribeBench/Program.cs`

## Audit Trail

- EXTRACTED: 139 (83%)
- INFERRED: 28 (17%)
- AMBIGUOUS: 0 (0%)

---

*Part of the graphify knowledge wiki. See [index](index.md) to navigate.*