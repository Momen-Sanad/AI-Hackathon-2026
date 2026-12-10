# THOTH & MA'AT: the AI

The player draws signs, and each villager learns what they mean. Villagers then teach each other, and they teach the
player their real hieroglyphs.

## Architecture

```
            Core: plain C#, no Unity, no network, tested          Unity: shows what the core decides
            ------------------------------------------------      ----------------------------------------
drawing --> PDollarRecognizer          which sign is it?      <-- SpeakPad, IStrokeSource (the team's pads)
        --> VillagerBrain              the conversation       --> VillagerMind, VillagerBody, MindOverlay
              Lexicon                  what they remember
              Pragmatics               what is in view        <-- ConceptObject (things a sign can mean)
        --> VillagerLines, ArabicText  what they say          --> SpeechBubble
        --> Transmission               teaching a neighbour   --> WordSpreading (the meeting)
              SignVariation            a sign remembered wrongly
        --> Teacher                    a lesson for you       --> SpeakPad, SignCard, VillagerArms
              PlayerModel              what you know          --> PlayerKnowledgePanel (F6)
              Speaker                  which word, which sign
              TeachingStrategyBandit   how to help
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
TeachableVillager  ->  SpeakPad  ->  PDollarRecognizer  ->  VillagerBrain  ->  VillagerMind  ->  VillagerBody (walks)
 (name label)         (drawing)       (which sign?)        (which meaning?)  ->  MindOverlay (shows the bars)
```

- **`AIWorld`**: one per scene. Loads the data and holds the recognizer, the pad and the dictionary link.
- **`SpeakPad`**: draws on Rana's `DrawPadController`, through `DrawPadStrokeSource`. Tick *Use Dictionary Sketch* on
  `AIWorld` to draw on `DictionarySketch` instead. An invisible sheet behind the pad stops click-to-walk and camera
  moves. A click on that sheet points at the nearest thing.
- **`ConceptObject`**: put it on anything a sign can refer to, with an ID from the `objects` lists in `concepts.json`.
- **`VillagerMind`**: turns, thinks for 0.6 seconds, then looks at the thing. When sure, the villager walks to it.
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
| `teach_player`, `player_wrong` | A villager shows the player a sign, or helps after a wrong answer (phase 6). These give a hint but never the word. |
| `player_correct`, `show_answer` | The player was right, or is told the answer. |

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

## Phase 6: villagers teach the player

Open the pad and press **Teach me**. The villager draws a sign, and the player clicks the thing it means. The button is
there while the villager knows a word that the player has not learned. Click a thing first to be taught its word.

**What the villager thinks the player knows.** Every villager has their own `PlayerModel`, with the maths of `Lexicon`:

| What happens | Change to `N_player[sign, concept]` |
|---|---|
| The player answers correctly | + 1.0 |
| The player answers wrong | × 0.7, and the meaning they chose gains 0.2 |
| The player used the sign to teach this villager | + 0.6: if you drew it, you know it |

A word counts as learned from 0.60. With one sign that takes three right answers, so villagers come back to a word.

**What to teach, and with which sign.** This is the speaker of the Rational Speech Acts model, in `Speaker`:

```
word   the highest of   1 - P_player(c)  +  0.4 × (prior(c | context) - 1)
sign   m* = argmax over m of   ln P_player(c | m) - cost(m)
cost   0.1 × strokes  +  0.05 × length of the lines / width of the sign
```

- The villager must know the sign with at least 0.60. Villagers know the real hieroglyphs from the start (`literacy` in
  `villagers.json`).
- The candidates are the real hieroglyph and the signs that the player invented and taught this villager. So somebody who
  learned your wave may use your wave.
- The word that the player has just got right is left out.
- λ, the villager's rationality, does not change which sign wins an argmax. It says how clearly the winner stands out:
  `P(m) is proportional to exp(λ × utility)`.

**How to help after a wrong answer.** `TeachingStrategyBandit` chooses, and gets 1 if the next answer is right, else 0:

| Strategy | What the villager does |
|---|---|
| `Redraw` | Draws the sign again, bigger and slower. |
| `Point` | Turns to the thing and points at it, under a gold arrow. |
| `Mime` | Acts the word out: drinks, eats, draws a sun, rubs the belly, or spreads the hands. |
| `Bring` | Walks to the thing. |

```
UCB1:  choose the highest of   mean reward + 0.5 × sqrt(2 × ln(all tries) / tries of this one)
```

We chose UCB1 over ε-greedy because a player makes only a few mistakes in one game. ε-greedy would spend some of them on
a random choice. UCB1 tries everything once, in an order that comes from the seed, and then explores only what it is
still unsure about. Every villager has their own bandit. After 3 wrong answers the villager shows the answer.

**In the dictionary.** After a right answer the real hieroglyph goes into the team's dictionary, next to the player's own
drawing if there is one. A word that the villager had to explain does not go in.

**On the screen.** `Teacher` runs the lesson without a clock, and these show it:

- **`SignCard`** draws the sign on the pad, stroke by stroke.
- **`VillagerArms`** moves the hands with two-bone inverse kinematics, after the Animator. There are no new animation clips.
- **`LessonCamera`** is a second Cinemachine camera. It takes over during a lesson only if something the player could click
  is off the screen, behind the pad or under the HUD. The team's camera is unchanged.
- **`PlayerKnowledgePanel`** is blue, and shows one bar for every word. F6 shows and hides it.

**Learning curve.** The tests play 200 simulated games with a player who guesses at first, and write
`Logs/player_learning_curve.csv`. The player's accuracy rises from 20% to 94% in 30 lessons. How much each strategy helps
this player is in `tuning.json` under `simulation.student`, and the villager never sees it.

## Data files

They are in `Data/Resources/ThothAI`.

| File | Contents |
|---|---|
| `tuning.json` | Every number you may want to change. |
| `glyph_templates.json` | Example drawings for each sign. |
| `concepts.json` | The five meanings, their Arabic words and real hieroglyphs. |
| `villagers.json` | How each villager learns, and how well they know the real hieroglyphs. |
| `lines_cache.json` | What villagers say, written in advance. |

## Trying it

Open `Assets/Scenes/AITest.unity` and press Play. Click the ground to walk to Meryt, then click her name. Draw a wave,
press **Speak**, and answer with the tick or the cross. Then press F5, and Meryt teaches Amennakht. To teach a word for
something that is not beside her, click that thing first to point at it.

For the other direction, press F6 and then **Teach me**. Click the thing that the sign means, or a wrong one to see how
she helps. **Next word** goes on, and **Draw** goes back to teaching her.

| Key | Action |
|---|---|
| F1 | Show or hide what villagers are thinking. |
| F2 | Make every villager forget everything. |
| F3 | Print every villager's lexicon, P(meaning \| sign), to the console, what they think you know, and how often their help worked. |
| F4 | Simulate 40 games and write `learning_curve.csv`, in `Logs/` in the Editor. It takes a moment. |
| F5 | The villager who understood a word last teaches it to their neighbour. |
| F6 | Show or hide what villagers think you know, in blue. |
| Enter | Speak. |
| Esc | Close the pad. |
| F7 | Open or close the recognizer bench. |

F1 to F6 need an `AIDebugHotkeys` component in the scene, and F7 a `RecognizerBench`. `AITest` has both.

On the recognizer bench:

| Key | Action |
|---|---|
| Enter | Say the sign. An unknown drawing becomes a new sign. |
| Backspace | Clear the paper. |
| Tab | Choose which sign to record. |
| F8 | Save the drawing as an example of that sign (Editor only). |

The same keys work in `EgyptianVillage.unity`, except F7 and F8.

The **Thoth AI** menu can rebuild AITest and the villagers, add the AI to the village, or reset the recorded examples.
`AITestSmoke.Run` and `VillageSmoke.Run` play the whole demo by themselves in batch mode and save pictures in `Logs/`. The village check
also tries walking, the camera, fading houses, the other villagers, the dictionary and the HUD. Both measure how Meryt
walks: her speed, whether she turns first, and whether her feet slide.

## The AI in EgyptianVillage.unity

The menu **Thoth AI > Add the AI to the village** did all of this, and can do it again. If a teammate changes the
village and the scene conflicts, take their version and run the menu on it.

| What | Where in the scene |
|---|---|
| `AIWorld` and the debug keys | A new object, `Thoth AI`. The pad, panels and bubbles are made when the game starts. |
| Bread, empty bowl, row of jars, sun | `Thoth AI/Things to talk about`. Each has a `ConceptObject`. |
| Water | A `ConceptObject` on the team's `Market Well`. |
| Meryt | `Customer at the Well` |
| Amennakht | `Spice Seller` |

- **Both villagers** are prefabs now, at the same places and with the same names as before. They have a
  `TeachableVillager` in place of `InteractableVillager`, so their old dialogue texts are gone from the scene. The other
  villagers are unchanged.
- **The new things are more than 3 m from Meryt.** Only the well is near enough to change her first guess. The player
  points at the others by clicking them while the pad is open.
- **The things carve the NavMesh while the game runs** (`NavMeshObstacle`), so the baked NavMesh did not change.
- **`Water Jar by the Well` is not marked.** It stands right beside Meryt, so she would "walk to the water" without
  moving.
- **Panels stay on the screen.** Without room above a villager they go beside them.
- `DayTimeHudController` uses `T` and `N` in this scene. The AI does not.

## How Meryt and Amennakht move

Their model, `BODY_low_UVd.fbx`, has no bones. **Thoth AI > Rebuild the villagers** gives it a humanoid skeleton and skin
weights inside Unity and saves the two prefabs in `Villagers/`. So they still look like the other villagers, but they
can use the player's animations.

- **`VillagerRig`** (editor) places the joints, weights the skin and makes the avatar. It also dresses them: Meryt in a
  white linen dress and a wig, Amennakht in a blue kilt. `Meryt Face.png` is a copy of the team's texture without the
  beard.
- **`VillagerBody`** drives the player's own Animator controller, unchanged, from the speed of the `NavMeshAgent`, as
  `VillageClickMovement` does. It also:
  - turns on the spot before walking off, and stops before turning to somebody
  - speeds up and slows down at `walkAcceleration`, up to `walkSpeed`
  - sets the pace of the steps from the real speed, so the feet do not slide
  - turns the head to a player within `noticeRadius`, and the whole body if the player is behind
  - adds breathing at an uneven pace, slow swaying and a glance aside now and then
- The numbers are in `tuning.json` under `presentation`.
- Villagers make no footstep sounds: the animation events of the walk are switched off for them.
- After **Rebuild the villagers**, look at both scenes. They use the prefabs, so nothing else has to be done.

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
- a contextual bandit for teaching, which also looks at the word and the scene
