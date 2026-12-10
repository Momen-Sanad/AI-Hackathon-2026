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

## Phase 2: learning what signs mean

Each villager has a `Lexicon`: a weight `N[sign, concept]` for every pairing they have experienced.

```
P(c | g)           = (N[g,c] + 0.5) / sum over all concepts of (N[g,c'] + 0.5)
L1(c | g, context)  is proportional to  P(c | g)^λ × prior(c | context)
```

The second line is the listener in `Pragmatics`. A concept gets a small boost when one of its objects is nearby, and a
bigger one when the player points at it.

| What happens | Change to `N` |
|---|---|
| The player confirms a guess | + 1.0 × η |
| The villager was confident, and right | + 0.6 × η as well |
| The player rejects a guess | × 0.7, and the other concepts in view gain 0.2 × η |
| A neighbour teaches the word | + 0.4 × η |
| One night passes | × (1 - d). Built and tested, not used in the demo. |

η, λ and d are each villager's learning rate, rationality and forgetting rate, from `villagers.json`.

Spreading a rejected guess over the alternatives is Mohammed Soliman's idea, from his `BayesianLexicon`. Without it, a
wrong first guess would change nothing, because its weight is still zero, and the villager would repeat it forever.

`VillagerBrain` runs the conversation: listen, think, guess, wait for yes or no, then understood or confused. A villager
acts on a belief of 0.60 or more, and otherwise asks. They try two meanings before giving up.

**Learning curve.** The tests play 40 simulated games with shaky drawings and write `Logs/learning_curve.csv`.
`accuracy` is the share of the 5 concepts that Meryt then understands from the drawing alone. She reaches 98% after 30
lessons.

## Phase 3: seeing a villager think

```
TeachableVillager  ->  SpeakPad  ->  PDollarRecognizer  ->  VillagerBrain  ->  VillagerMind (moves the body)
 (name label)         (drawing)       (which sign?)        (which meaning?)  ->  MindOverlay (shows the bars)
```

- **`AIWorld`**: one per scene. Loads the data and holds the recognizer, the pad and the dictionary link.
- **`SpeakPad`**: draws on Rana's `DrawPadController`, through `DrawPadStrokeSource`. Tick *Use Dictionary Sketch* on
  `AIWorld` to draw on `DictionarySketch` instead. An invisible sheet behind the pad stops click-to-walk and camera
  moves. A click on that sheet points at the nearest thing.
- **`ConceptObject`**: put it on anything a sign can refer to, with an ID from the `objects` lists in `concepts.json`.
- **`VillagerMind`**: turns, thinks for 0.6 seconds, then looks at the thing. When sure, the villager walks to it, if they
  have a `NavMeshAgent`.
- **`MindOverlay`**: the top three meanings. Grey is below 65%, amber from 65%, gold from 80%.

When a word is understood, the drawing goes into the team's dictionary. It also becomes an extra example for the
recognizer until the game closes (the newest 5 for each sign), so the recognizer adapts to the player's hand. Keeping
only a few is Mohammed Soliman's idea, from his `PointCloudRecognizer`.

Two small additions were made to existing scripts: `DrawPadController.Strokes` (read only) and
`DictionaryController.AddExternal`.

## Phase 4: what villagers say

Villagers speak Egyptian Arabic in a speech bubble, with an English subtitle. It is text only: there is no sound.

- **`lines_cache.json`** holds the lines, under keys such as `meryt.water.asking`. They were written in advance. **No
  language model is called**, and there is no API key or network code. Each line has the three fields that a live model
  would return (`arabic`, `transliteration`, `english`), and `request` records the limits for such a call: 40 words,
  temperature 0.7, 4 seconds, then this cache.
- **`VillagerLines`** picks a line: villager and concept, then villager and `any`, then `any` and concept, then
  `any.any`. A villager never says the same line twice in a row.
- **`ArabicText`** prepares Arabic for TextMesh Pro, which draws letters one by one from left to right. It picks the
  joined form of each letter, merges lam and alef, breaks long lines and then reverses them. Vowel marks are left out.

| Event | When |
|---|---|
| `asking` | The villager guesses without being sure. |
| `understood` | The villager acts on a confident guess, or the player confirms an unsure one. |
| `confused` | Both guesses were wrong. |
| `taught_other`, `learned_from_other` | A word spreads (phase 5). |

**Font:** [Noto Naskh Arabic](https://github.com/notofonts/arabic), copyright 2022 The Noto Project Authors, under the
SIL Open Font License 1.1 (`Fonts/NotoNaskhArabic-OFL.txt`). The TextMesh Pro version is made in memory when the game
starts, so no shared font asset changes.

## Data files

They are in `Data/Resources/ThothAI`.

| File | Contents |
|---|---|
| `tuning.json` | Every number you may want to change. |
| `glyph_templates.json` | Example drawings for each sign. |
| `concepts.json` | The five meanings, their Arabic words and real hieroglyphs. |
| `villagers.json` | How each villager learns. |
| `lines_cache.json` | What villagers say, written in advance. |

## Trying it

Open `Assets/Scenes/AITest.unity` and press Play. Click the ground to walk to Meryt, then click her name. Draw a wave,
press **Speak**, and answer with the tick or the cross. To teach a word for something that is not beside her, click that
thing first to point at it.

| Key | Action |
|---|---|
| F1 | Show or hide what villagers are thinking. |
| F2 | Make every villager forget everything. |
| Enter | Speak. |
| Esc | Close the pad. |
| F7 | Open or close the recognizer bench. |

On the recognizer bench:

| Key | Action |
|---|---|
| Enter | Say the sign. An unknown drawing becomes a new sign. |
| Backspace | Clear the paper. |
| Tab | Choose which sign to record. |
| F8 | Save the drawing as an example of that sign (Editor only). |

The **Thoth AI** menu can rebuild the scene or reset the recorded examples. `AITestSmoke.Run` plays a whole lesson by
itself in batch mode and saves pictures in `Logs/`.

## Later: using Rana's HUD

Nothing calls these yet, and the HUD scripts are unchanged.

- **`ResourceMetersController.ModifyMaat(float delta)`** changes the Ma'at meter, which goes from 0 to 100. It could rise
  when a villager understands a word or passes it on, and drop when the player confirms a wrong meaning. The amounts
  belong in `tuning.json`.
- **`DayTimeHudController.NextDay()`** starts a new day. Nightly forgetting (`N *= 1 - d`) should run once for each
  villager at that moment. The method raises no event, so the code that calls `NextDay()` should also call the AI.
  `AdvanceTime()` can pass midnight too, so it needs the same care.
- **Key clash:** `DayTimeHudController` uses `T` and `N` as debug keys in the village scene, so word spreading uses `F5`.
