# THOTH & MA'AT: the AI

The player draws signs, and each villager learns what they mean. This file grows with each phase.

## Phase 1: reading drawings

| Part | Where | What it does |
|---|---|---|
| `PDollarRecognizer` | `Core/Recognition` | Compares a drawing with known signs and scores each from 0 to 1. |
| `StrokeRecorder` | `Unity` | Remembers the strokes drawn on the team's `DictionarySketch`. |
| `IStrokeSource` | `Unity` | The only thing the AI knows about a drawing pad. A new pad needs one adapter. |
| `RecognizerBench` | `Unity` | The test screen in `AITest.unity`. |

`Core` is plain C# with no Unity code. `Unity` only plays and shows what the core decides.

**How a drawing is scored.** This is the $P point-cloud recognizer (Vatavu, Anthony and Wobbrock, 2012):

1. Spread 32 points along the strokes, then scale and centre them. Stroke order and direction are forgotten.
2. Match the points to each known sign, nearest first, from several starting points. Keep the smallest mean distance `d`.
3. `score = exp(-(d / distanceScale)^2)`

| Score | Meaning |
|---|---|
| 0.80 and above | Confident |
| 0.65 to 0.80 | Unsure |
| Below 0.65 | The player invented a new sign. It is remembered from this one example. |

We changed two things from the paper. Every stroke keeps at least one point, so the dot in the sun sign is not lost.
A few small tilts are also tried, because $P does not handle rotation by itself.

**Signs have no built-in meaning.** Their IDs describe the shape (`g_wave`, not `water`). Villagers must learn the
meaning, so the recognizer cannot give it away.

## Data files

They are in `Data/Resources/ThothAI`.

| File | Contents |
|---|---|
| `tuning.json` | Every number you may want to change. |
| `glyph_templates.json` | Example drawings for each sign. |

## Trying it

Open `Assets/Scenes/AITest.unity` and press Play.

| Key | Action |
|---|---|
| Enter | Say the sign. An unknown drawing becomes a new sign. |
| Backspace | Clear the paper. |
| Tab | Choose which sign to record. |
| F8 | Save the drawing as an example of that sign (Editor only). |

The **Thoth AI** menu can rebuild the scene or reset the recorded examples.

## Later: using Rana's HUD

Nothing calls these yet, and the HUD scripts are unchanged.

- **`ResourceMetersController.ModifyMaat(float delta)`** changes the Ma'at meter, which goes from 0 to 100. It could rise
  when a villager understands a word or passes it on, and drop when the player confirms a wrong meaning. The amounts
  belong in `tuning.json`.
- **`DayTimeHudController.NextDay()`** starts a new day. Nightly forgetting (`N *= 1 - d`) should run once for each
  villager at that moment. The method raises no event, so the code that calls `NextDay()` should also call the AI.
  `AdvanceTime()` can pass midnight too, so it needs the same care.
- **Key clash:** `DayTimeHudController` uses `T` and `N` as debug keys in the village scene, so word spreading uses `F5`.
