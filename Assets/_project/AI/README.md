# THOTH & MA'AT: the AI

The player draws signs, and each villager learns what they mean. Villagers then teach each other.

## Architecture

```
            Core: plain C#, no Unity, no network, tested          Unity: shows what the core decides
            ------------------------------------------------      ----------------------------------------
drawing --> PDollarRecognizer          which sign is it?      <-- SpeakPad, IStrokeSource (the team's pads)
        --> VillagerBrain              the conversation       --> VillagerMind (body), MindOverlay (bars)
              Lexicon                  what they remember
              Pragmatics               what is in view        <-- ConceptObject (things a sign can mean)
        --> VillagerLines, ArabicText  what they say          --> SpeechBubble
        --> Transmission               teaching a neighbour   --> WordSpreading (the meeting)
              SignVariation            a sign remembered wrongly
            Tuning                     every number           <-- Data/Resources/ThothAI/*.json
```

`AIWorld` connects the two sides. There is one per scene. All randomness in `Core` comes from seeds in `tuning.json`, so
the same actions always give the same result.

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

## Phase 5: words spread

Press F5 after a villager has understood a word. They walk to their nearest neighbour, show their sign and teach it.
`Transmission` holds the rules and `WordSpreading` plays the scene.

```
sign for c      = the known sign g with the highest L1(c | g, empty context), if that is at least 0.6
social update     N_B[g, c] += 0.4 × η_B
mutation          with probability 0.05, B learns a variant g' instead of g
```

- **A does not know the word:** nothing changes. F5 then says why in the console.
- **B learns less than from the player.** One meeting takes Amennakht from 20% to 52%. That is below 60%, so he still asks,
  but he now asks the right question. Before, he stood beside the bread and would have guessed bread.
- **A mutation** is the same drawing, turned, stretched and bent:

  ```
  y' = y × stretch + bend × x²,  then a turn
  ```

  The change grows in 20 steps and stops as soon as the recognizer scores it below 0.65. So it is the smallest change
  that counts as a different sign, and it gets its own ID (`p_001`). The original sign keeps working. The learner's
  panel shows the changed sign. To see one, set `mutationProbability` to 1 in `tuning.json`.
- **Opening the pad** stops a meeting, so the player always comes first.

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
press **Speak**, and answer with the tick or the cross. Then press F5, and Meryt teaches Amennakht. To teach a word for something that is not beside her, click that
thing first to point at it.

| Key | Action |
|---|---|
| F1 | Show or hide what villagers are thinking. |
| F2 | Make every villager forget everything. |
| F3 | Print every villager's lexicon, P(meaning \| sign), to the console. |
| F4 | Simulate 40 games and write `learning_curve.csv`, in `Logs/` in the Editor. It takes a moment. |
| F5 | The villager who understood a word last teaches it to their neighbour. |
| Enter | Speak. |
| Esc | Close the pad. |
| F7 | Open or close the recognizer bench. |

F1 to F5 need an `AIDebugHotkeys` component in the scene, and F7 a `RecognizerBench`. `AITest` has both.

On the recognizer bench:

| Key | Action |
|---|---|
| Enter | Say the sign. An unknown drawing becomes a new sign. |
| Backspace | Clear the paper. |
| Tab | Choose which sign to record. |
| F8 | Save the drawing as an example of that sign (Editor only). |

The **Thoth AI** menu can rebuild the scene or reset the recorded examples. `AITestSmoke.Run` plays a whole lesson by
itself in batch mode and saves pictures in `Logs/`.

## Adding the AI to EgyptianVillage.unity

`EgyptianVillage.unity` has not been changed. These steps were tried on a copy of it, which was then deleted: Meryt
learned "water" at the Market Well and taught it to Amennakht.

**1. The world**

1. Create an empty object called `AI World` and add `AIWorld`.
2. Set *View Camera* to `Player Camera`.
3. Set *Arabic Font* to `Assets/_project/AI/Fonts/NotoNaskhArabic-Regular.ttf`.
4. For a demo, also add an empty object with `AIDebugHotkeys`.

**2. The villagers**

Do this for both villagers, on the scene object named in the first row.

| | Meryt | Amennakht |
|---|---|---|
| Scene object | `Customer at the Well` | `Spice Seller` |
| *Villager Id* | `meryt` | `amennakht` |
| *Display Name* | `Meryt` | `Amennakht` |

1. Add `NavMeshAgent` with *Radius* 0.037, *Height* 0.19, *Base Offset* 0.16 and *Acceleration* 12. The numbers are small
   because the models are scaled up 9.46 times. Without an agent the villager glides in a straight line, through
   anything in the way.
2. Add `VillagerMind`. Set *Villager Id* from the table, *Overlay Height* to 0.7 and *Model Yaw* to 180. Leave *Body* and
   *Head* empty.
3. Open the `Interaction` child. Note the *Label Height* of `InteractableVillager` (about 0.33), then remove that
   component. Two of them would show two labels.
4. On the same child add `TeachableVillager`. Set *Display Name* from the table and *Label Height* to the number you noted.

**3. The things a sign can mean**

Add `ConceptObject` to each one, with its *Object Id*. *Marker Height* is where the arrow appears, in metres above the
object's position.

| Scene object | *Object Id* | Meaning |
|---|---|---|
| `Market Well` | `well` (*Marker Height* 2) | water |
| `Water Jar by the Well` | `water_jar` | water |
| Something to add to the scene | `bread`, `sun`, `empty_bowl`, `jar_row` | bread, sun, hungry, many |

Only the well was part of the trial. The village has no bread, bowl or row of jars yet. Until those are marked, villagers
can still learn the other words, but nothing in view helps them guess.

**4. Check it**

1. Press Play, walk to the well, click Meryt's name and draw a wave. She should ask about water.
2. Press the tick, then F5. She should walk to the spice seller.

**Good to know**

- The camera follows the player. If the player stays south of the well during a meeting, the top of the two panels is
  off the screen. Stand closer to the spice seller.
- `DayTimeHudController` uses `T` and `N` in this scene. The AI does not.

## Later: using Rana's HUD

Nothing calls these yet, and the HUD scripts are unchanged.

- **`ResourceMetersController.ModifyMaat(float delta)`** changes the Ma'at meter, which goes from 0 to 100. It could rise
  when a villager understands a word or passes it on, and drop when the player confirms a wrong meaning. The amounts
  belong in `tuning.json`.
- **`DayTimeHudController.NextDay()`** starts a new day. Nightly forgetting (`N *= 1 - d`) should run once for each
  villager at that moment. The method raises no event, so the code that calls `NextDay()` should also call the AI.
  `AdvanceTime()` can pass midnight too, so it needs the same care.
- **Key clash:** `DayTimeHudController` uses `T` and `N` as debug keys in the village scene, so word spreading uses `F5`.

## Final version

These are planned, and none of them is in this demo:

- a CNN sketch classifier trained on Quick, Draw! (Unity Inference Engine), and camera input
- live language model calls through a proxy server, in place of the prepared lines
- the Thoth guide, which answers from source cards (RAG)
- the Ma'at trust and provenance system, and the strike cascade
- generative memory for villagers
- a contextual bandit that chooses how villagers teach
