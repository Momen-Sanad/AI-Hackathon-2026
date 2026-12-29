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
P(c | g)           = (N[g,c] + 0.25) / sum over all concepts of (N[g,c'] + 0.25)
L1(c | g, context)  is proportional to  P(c | g)^λ × prior(c | context) × learned(c | place)
```

The second line is the listener in `Pragmatics`. A concept gets a small boost when one of its objects is nearby, and a
bigger one when the player points at it.

| What happens | Change to `N` |
|---|---|
| The player confirms a guess | + 1.0 × η |
| The villager was confident, and right | + 0.6 × η as well |
| The player rejects a guess | × 0.7, and the other concepts in view gain 0.1 × η |
| A neighbour teaches the word | + 0.4 × η |
| One night passes | × (1 - d). Built and tested, not used in the demo. |

η, λ and d are each villager's learning rate, rationality and forgetting rate, from `villagers.json`.

Spreading a rejected guess over the alternatives is Mohammed Soliman's idea, from his `BayesianLexicon`. Without it, a
wrong first guess would change nothing, because its weight is still zero, and the villager would repeat it forever.

`VillagerBrain` runs the conversation: listen, think, guess, wait for yes or no, then understood or confused. A villager
acts on a belief of 0.60 or more, and otherwise asks. They try two meanings before giving up.

**Learning curve.** The tests play 16 simulated games with shaky drawings and write `Logs/learning_curve.csv`.
`accuracy` is the share of the 13 concepts that Meryt then understands from the drawing alone. She reaches 85% after 60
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

A bubble shows the hieroglyph and the Egyptian word first. The translation stands under it as in a film, in Egyptian
Arabic and smaller in English. It is text only: there is no sound.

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
- **B learns less than from the player.** One meeting takes Amennakht from 8% to 50%. That is below 60%, so he still asks,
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
| The player answers wrong | × 0.7, and the meaning they chose gains 0.1 |
| The player used the sign to teach this villager | + 0.6: if you drew it, you know it |

A word counts as learned from 0.45. With one sign that takes three right answers, so villagers come back to a word.

**What to teach, and with which sign.** This is the speaker of the Rational Speech Acts model, in `Speaker`:

```
word   the highest of   1 - P_player(c)  +  0.4 × (prior(c | context) - 1)
sign   m* = argmax over m of   ln P_player(c | m) - cost(m)
cost   0.1 × strokes  +  0.05 × length of the lines / width of the sign
```

- The villager must know the sign with at least 0.60. With 13 words that leaves teaching to Amennakht, the scribe
  (0.80). Meryt (0.59) learns from the player.
- Villagers know the real hieroglyphs from the start (`literacy` in `villagers.json`).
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
`Logs/player_learning_curve.csv`. The player's accuracy rises from 8% to 94% in 80 lessons. How much each strategy helps
this player is in `tuning.json` under `simulation.student`, and the villager never sees it.

**Your sign beside the Egyptian one.** After a right answer the card shows the sign that the player invented next to the
real hieroglyph. The three kinds of signs never mix: your own signs have IDs with `g_` or `p_`, hieroglyphs have
Gardiner numbers, and hieratic handwriting is only for the scribe CNN.

**Shared language.** A word counts when at least 2 villagers know it with 0.60 or more (`sharedLanguage` in
`tuning.json`). The counter at the top shows how many of the 13 do.

## Phase 7: habits of a place

Every villager has a `PlaceModel`: how often each meaning was confirmed in each zone of the village.

```
P(c | place)      = (N[place,c] + 2) / sum over all concepts of (N[place,c'] + 2)
learned(c | place) = P(c | place) × number of concepts          (1 for everything before the first lesson there)
```

- Only a meaning that the player confirms changes the counts.
- It does not count when the player points at something: pointing is a clear message.
- After some lessons the same unclear sign is "water" at the well and "book" in the House of Life. The mind panel then
  says why, for example `Place: House of Life → book ↑`.
- F10 loads such lessons. The screen then always says **PRE-TRAINED**.

## Phase 8: the village and the strike

`VillageSociety` runs five villagers from day to day, and `VillageLife` shows what they do. Every day each of them scores
these actions with their own numbers and does the best one:

| Action | What speaks for it, and against it |
|---|---|
| Work | loyalty + 0.5 × fear - need |
| Share food | 1.6 × trust × the other's need + 0.3 × grain in the house - 0.8 × need |
| Borrow | 0.9 × need + 0.5 × trust - 0.3 × loyalty |
| Complain | 1.5 × grievance + 0.4 × complaints heard - 0.5 × fear |
| Strike | 1.6 × grievance + 1.2 × share who joined + 0.3 × complaints heard - 0.35 × fear |

```
need       = 0.6 × hunger + 0.4 × (1 - grain / full store)
grievance  = need × days late / (days late + 3)
may strike = rations are late  and  need ≥ 0.5  and  share who joined ≥ own threshold      (Granovetter, 1978)
```

- **Nobody decides that there is a strike.** It starts with the one whose threshold is 0, and grows only when others
  choose it too. Three of five count as a strike. After that the days pass by themselves until nobody else joins.
- **Words carry it.** A complaint only reaches others in the word "hungry", and the news of who has stopped working needs
  "hungry" and "many", known at 60% or more. Whoever hears a word in the evening learns it a little
  (`Lexicon.Hear`). Without words, somebody who stopped is only noticed after 4 days. So the village strikes days later
  if you never taught it these words.
- With rations on time there is no strike, in 60 simulated days.

## Phase 9: the AI Mind dashboard

F9 opens one page with live values: your drawing and its $P scores, the table P(meaning | sign), the learned places, the
UCB1 bandit, the certainty after each confirmed lesson, and every villager's hunger, choice and reason. A section
without values is not shown.

## The story

The game opens with a title: **Begin the story**, **Free play** or **Quit**. The story adds no AI model. It connects the
ones above into seven chapters, from the arrival in Deir el-Medina to a stone that the player carves.

- `Core/Story` holds everything that can be tested without Unity. `StoryProgress` opens the next chapter only when the
  condition of this one is true. `StoryLog` writes down what happened: words taught, who passed them on, every
  villager's choice with its reason, and who joined the strike.
- **The journal** asks "What did you see today?" on at most three days. One line comes from the log. The other two are
  actions that this villager did not take that day.
- **The real hieroglyphs of chapter 5.** After Meryt has learned "hungry" and "many" from the player, Amennakht draws the
  real hieroglyph of each and asks what it means. The stone has one sign for each word. A right answer carves the real
  hieroglyph. After three wrong ones he tells the meaning, and the player's own sign is carved in blue in its place, with
  a note that the real one is not learned yet. A lesson with "Teach me" later in the game still changes that.
  `features.realSigns` in `tuning.json` switches this off, and then the stone shows both signs of every word.
- **The stone** shows at most 6 lines from the log, and one more with the answer to the official. Whatever a presenter skipped is left out.
- **Nobody is told to strike.** The story only lets days pass. Over 20 seeds, with "hungry" and "many" taught to Meryt,
  the first villager stops 4 days after the wages stop, and all five have stopped on day 7.
- **The two meters** read the simulation and never change it. Granary is the average grain as a share of a full store.
  Ma'at falls with the days the wages are late, with hunger and with the villagers on strike.
- All texts are in `story.json`, in English and Arabic. A `team.txt` beside the built game replaces the team's name on
  the last page: the first line in English, the second in Arabic.

In the story, F1, F3, F4, F6 and F9 work as below. **Ctrl + Right Arrow** goes to the next chapter, for a presentation.
The other keys belong to free play. **Menu** in the bar leaves either one.

### The intro film

**Begin the story** plays `Film/game_intro.mp4` (57 seconds, with its subtitles inside) before the first chapter.
`IntroFilm` gets it ready behind the title. The village, its music and the player rest until it is over, and then only
the last card of the arrival is shown.

- The project of the film is not in this repository. Its first 20 seconds (474 frames) were edited on the video itself: the
  stone had a sign for water, and now has the same carving as the stone of the ending (`stone_lines.png`, `stone_signs.png`).
  The version before that is in commit `8fe4671`. Whoever changes the carving has to change it in both.
- A click asks for a second one, which skips the film. **Esc** and **Ctrl + Right Arrow** skip it at once. **M** turns
  its sound off, too.
- The film can never stop the story. When it is missing, broken, not ready after 3 seconds or stands still for 3
  seconds, the four old text cards tell the beginning.
- `features.film` in `tuning.json` switches it off, and `sound.film` is its volume.

### The bar at the bottom

Nobody has to remember a key: `BottomBar` shows every choice as a button, with a sentence when the mouse is over it.
Keys and buttons call the same methods in `Commands`, so they cannot differ.

- In the story: Journal, Sources, AI Mind, **Let a day pass** (chapter 6), Sound, Menu and Next chapter. In free play:
  sharing a sign, the days, late wages, the strike, the place demo, and more under **More**, with the camera too.
- What cannot be taken back asks first. Beside the drawing pad only Sound and AI Mind are left. The bar rests on the
  title, the film, the cards, the papyrus and the stone.
- `BarCheck.Run` clicks every button, compares it with its key, and takes pictures at three sizes.

### Music and sounds

`StoryMusic` plays one loop for each chapter and fades between them over 4 seconds at the same place in the music. The
sound gets duller as the village gets out of balance, and opens up again when all have joined the strike. Every volume,
time and filter is in the `sound` part of `tuning.json`, with an on/off switch. **M** turns all sound off and on. The
sounds are our own, made by program: see `Audio/README.md`.

### Attested, Inferred or Imagined

- Every card and page that says something about history has one of the three labels. They are explained on the card about
  the village.
- **Sources**, in the bar, opens four cards about real objects. Each opens when the story reaches it. All the texts
  and collection numbers are in `sources` in `story.json`.
- **The History Mirror** comes after the player's stone. The left side is counted from the log of this game and the right
  side is what is known about the real strike. A step that a presenter skipped says so.
- **Two signs**: somebody on strike who knows "many" and "hungry" shows both signs side by side. The signs are the ones
  this villager believes in. It is two words next to each other and not grammar.

### The official, and trust

After the strike an official shows the player's own sign for "hungry", which nobody in his office can read, and offers grain
for names. The player gives the names, tells the truth without names, lies to protect them, or says nothing. The page after
it says what the answer gives and what it costs: none of the four is free. `Docs/STORY.md` has the whole story and its reasons.

- `TrustModel` keeps a Beta(2, 2) for each villager: trust = α / (α + β). Every word the player taught this villager and
  every true journal line about them adds 1 to α. The truth without names adds 1 to α for all and silence 1 to β. The lie
  adds 1 to α and 2 to β. Names add 3 to β for everybody on the list and 1 for the others. A wrong answer in the journal costs nothing.
- Each answer has its own ending and changes the stone: with names, "one of them" in their place, a false line instead of the
  strike, or nothing about it.
- **The way home** ends the intro film (two pages, about 15 seconds each; Continue jumps to the end of each). The hand touches the feather of Ma'at on the
  carved top of the stone, only that feather and the ibis of Thoth turn gold, the world goes dark, and the student stands in the same hall. The stone carries the signs of this game (real ones
  where the player learned them) and no other writing. After a lie the words of the strike are missing, and after silence
  only that top is carved, as in the beginning. The story goes on in captions as in the film (`film...` in `story.json`),
  with another scene for each of the four answers.
  `features.homecoming` switches it off.
- It is no video file. `MuseumHall` builds the hall of the film from simple shapes far below the village and gives it its own
  light, floor, and camera; the sun and the picture of the village rest meanwhile. `MuseumFilm` moves everybody by the time alone.
  The visitors are `museum_visitor.fbx`: the player's own model without the bag and the sash, in other colours. If the hall cannot
  be built, three pictures from the film are shown instead. `MuseumCheck` (report `museum`) plays all endings.
- **Trust drives this scene and the ending only.** It doesn't change how anybody learns or when anybody strikes.
- The scene is imagined. What the papyrus says about officials and grain is on the same screen, with its own label.

Each of these parts can be switched off in `features` in `tuning.json`.

## The papyrus in the House of Life

Between chapters 4 and 5, Amennakht shows a damaged papyrus with five signs that ancient scribes wrote. A neural network
reads each one while the player watches, and shows its three likeliest answers.

- At 90% or more it says the word. Below that it says "I'm not sure", and the player reads the sign, with the word from
  the village and those read on this papyrus before. Two of the five signs are like that. One of them the network gets
  wrong, and the player corrects it.
- It never reads the player's drawings.
- The network never saw the manuscripts of these signs in training. On 460 signs from manuscripts it had not seen, it
  reads 83.7% right.
- The signs come from different manuscripts, and we put them on one sheet that we drew. The screen says so, with the
  manuscript and the date of each sign.
- **The pictures are not in this repository.** Every one has its own licence at [AKU-PAL](https://aku-pal.uni-mainz.de).
  They belong in `LocalData/AkuPal`, which git ignores, with `signs.json`, `labels.json`, `signs/` and
  `scribe_cnn_heldout.onnx`. Run *Thoth AI > Prepare the papyrus network* once. It converts the network and compares its
  answers with `signs.json`. Without the folder, or with `papyrus.enabled` off in `tuning.json`, the story goes straight
  on to chapter 5.

## The scribe and Ma'at

Our own very small language model writes a record of the strike in at most six lines, and Ma'at checks every line before
anybody reads it. The model, `LittleScribe`, is a transformer with about 290,000 weights (1.1 MB). We trained it from
nothing for this one job. It runs inside the game, on the processor: no Ollama, no server, no internet.

Until 24 December `qwen3.5:4b` did this through Ollama. The same Ma'at judged both, but not the same games:

| | `qwen3.5:4b` | Our little scribe |
|---|---|---|
| Lines that Ma'at accepted | 111 of 120 (92.5%) | 984 of 984 in 200 games of our village, and 4,721 of 4,721 in 1,000 made-up games |
| Time for one record | 3.2 s, on a graphics card | 0.6 s in the Unity editor (0.05 s outside), on the processor |
| Size | 3.3 GB and Ollama | 1.1 MB |

It can do nothing else. It learned from made-up games and lines put together from our own phrases, each of them read by
Ma'at first (`Tools/ScribeTraining`). A tenth of all possible notes was kept back for the test.

- `StoryScribe` turns the story's log into the notes for the scribe. It sends only what has a day, so the lessons before
  the strike are left out. If the presenter skipped a part of the strike, the scribe isn't asked.
- `ScribeFallback` first writes a true record from templates. The model may then write each line more freely.
- `MaatVerifier` is a set of rules and not a model. It turns a line into claims (who did what, to whom, on which day, how
  many) and lets it pass only if the events of this game prove every claim. A word it doesn't know is refused, too.
- **The page after the player's stone** shows the lines, who wrote each one, and what Ma'at refused, with her reason.
  Nothing on it is prepared. The Arabic lines always come from the templates.
- It writes when the strike is complete, on another thread. No frame waits for it.
- `features.scribe` in `tuning.json` switches it off. `Tools/SETUP_LLM.md` is only needed to compare it with a large model.

## The villagers who learned by themselves

`Core/Learning` holds five villagers whose choices come from reinforcement learning (tabular Q-learning) over 40,000
simulated games, made by `Tools/VillageTraining`. **In the story they never decide.**

Everybody has a table and a choice of their own, and learns from three things (`VillageTrainer`):

1. **Their own days**, the most.
2. **The days of neighbours they trust.** It counts more the more they trust that neighbour (`FromNeighbours`), and less the
   more often they tried the same thing themselves.
3. **The village.** 40% of what they call good is what happens to all five (`VillageSense`), and 60% is their own.

Hunger in 200 new games, mean of 5 runs:

| How they learn | The game's rules | Without thresholds |
|---|---|---|
| Everybody alone | 0.237 | 0.035 |
| **The three together (in the game)** | **0.236** | **0.007** |
| As a team with one shared reward (VDN, only compared) | 0.212 | 0.008 |

With the game's rules nobody may strike before their own threshold, so there is little left to learn. When what the
neighbours tell never fades, it is worse (0.349, 10 runs): they are different people.

- **AI Mind (F9)** shows two lines for each villager every day: "Our villager" with the reason, and "RL villager would",
  marked when they differ. `LearnedNeighbours` asks the learned table with the same numbers and the same possible actions,
  at the moment our villager decides. A situation that never came up in training says "not seen in training".
- **RL villagers: how they learned**, on the same page, shows the average hunger in 200 new simulated games (random 0.403,
  our rules 0.258, learned 0.236) and the learning curve. The learned villagers stopped sharing food, so our own
  villagers play the story.
- **RL villagers**, a button of free play, lets them decide. Where the table is empty our utilities decide. It is off at
  the start and after Restart.
- Looking uses no random number, so the strike comes on the same day with or without it: `LearnedNeighboursTests`.
- `features.learnedVillagers` in `tuning.json` switches it off. `learned_villagers.json` and `learning_curve.png` are
  copies of the files in `Tools/VillageTraining`.

## The daily life: nine more people

`LifeSimulation` runs a foreman, a young scribe, a priest, a healer, a trader, a baker, a farmer, a washerman and a potter.
`Docs/STORY.md` says what is known about each of these jobs at Deir el-Medina, and what we made simpler.

- **Work comes first.** A day has four parts, and in each of them a job has its place and its hours (`day` in `life.json`).
  Until those are done, people leave it only for something urgent, or to talk to somebody beside them. Then they choose:
  market, water, temple, library, home or a talk.
- **Nobody falls for no reason.** They bump into somebody, trip over a thing that lies there, or are stung. After a bump they
  say sorry, or one falls, and then comes a hand or a quarrel. It is rare: about two falls in three days, for all of them
  together (`rules` in `life.json`).
- **What they say to each other** stands above the head of whoever speaks (`LifeTalk` chooses the words, `LifeBubbles` shows
  them), for the three nearest talks. The same two have nothing new to say for 50 seconds after a talk. They ask about the
  other one's job, and talk about the water, the heat and the children. At the temple they pray, in the House of Life
  they read a line of a book, and whoever works there welcomes the player. No line comes back among the last 30.
- **The night** is the last 18% of a day of 400 seconds. They go home one after the other and sleep. Only the priest, who
  counts the hours by the stars, and the baker with the dough stay up for a while. `VillageNight` turns the light to the
  moon and lights the oil lamps. In the story, where a button passes the days, the night goes by in a moment.
- The clock on the screen is theirs. In free play a new day of the village begins when their night is over.
- The five of the story stay at their places, so that the player finds them.

### They learned to choose

They choose with reinforcement learning (`LearnedLife`, trained by
`Tools/LifeTraining`). Their situations are too many for a table, so the value of a choice is a weighted sum of 33 things
they notice, 10 of them about other people. Everybody has weights of their own, and learned from the same three things as
the five: most from their own days, less from friends (the more they like them), and 40% of what they call good is what
happens to all nine. Mean of 4 runs, in 100 new games of three days:

| Who decides | Wellbeing | Worst off | Hunger | Trades a day |
|---|---|---|---|---|
| Random | 0.340 | 0.254 | 0.765 | 5.1 |
| Our own rules | 0.417 | 0.301 | 0.660 | 8.5 |
| Learned alone | 0.492 | 0.395 | 0.520 | 13.3 |
| Learned from their own days and friends | 0.491 | 0.393 | 0.521 | 13.0 |
| **Their own days, friends and the village (in the game)** | **0.492** | **0.399** | **0.523** | **13.0** |

All three ways to learn do clearly better than our own rules, mostly because people eat in time. Between the three there is
nearly no difference: only the one who is worst off does a little better with the feeling for the village. Before the jobs
had fixed hours, people who learned alone nearly stopped working. Now the hours keep the market going for everybody.

- The food at home and in the market has to be earned: work makes grain or goods, and late wages mean little of both.
- The card beside somebody says in orange what spoke most for their choice.
- What is good for them was chosen by us.
- `features.learnedLife` in `tuning.json` switches back to our own rules. The story and the strike use none of this.

### They go on learning in the game, and nobody knows anything by magic

The training is only where they start. In the game, `VillageMemory` lets them learn from stories. When somebody begins
something new, what they did before becomes a story: the situation, what they did, and whether it went better or worse than
they expected (a TD error). It moves their own weights a small step.

| How somebody knows it | How much it counts |
|---|---|
| They lived it | 1 |
| They saw it, within 6 metres | 0.6 |
| Somebody told them in a talk | 0.5 × trust (0.3 for a stranger, up to 1 for the best friend) |
| It went through more mouths | half again for each |
| The teller is somebody they are angry with | 0 |

- In a talk, each tells the most surprising thing that is new to the other, at most 480 seconds old.
- The feeling for the village is made only of people they saw or were told about.
- The five of the story remember and pass on, but their own choices never change by it.
- The news box shows a story now and then, and the card says who somebody heard about it from.
- In 200 games of three days: about 20 stories a day, and on the third day 12% of the choices are different from what they
  would have been without learning in the game (10% when they learn only from themselves). The village does about as well
  (0.487, and 0.490 without). So this makes them different and believable, not better.
- What they learn stays in one game. `features.liveLearning` switches it off.

## Every model at a glance

| Model | Formula | Its data |
|---|---|---|
| $P recognizer | exp(-(d / 0.12)²) | Our own example drawings, and the player's |
| Lexicon | Dirichlet counts, Roth-Erev updates | What the player confirms and denies |
| Listener and speaker | Rational Speech Acts | The lexicon, and what is in view |
| Place model | Dirichlet counts for each place | Confirmed meanings only |
| Teaching bandit | UCB1 | Whether the next answer was right |
| Word spreading | + 0.4 × η, 5% mutation | Meetings between villagers |
| Village | Utilities, and Granovetter's threshold | `villagers.json`, chosen by us |
| Trust | Beta(2, 2) for each villager | Lessons, true journal lines and the answer to the official |
| Scribe | Our own transformer with 290,000 weights | The events of this game |
| Ma'at | Rules that need proof for every claim | The events of this game |
| Papyrus reader | A small convolutional network, 27 signs | Hieratic signs from AKU-PAL, before the game |

Only the papyrus reader and the language model were trained before the game starts. The first only reads the papyrus,
and the second only writes the record. Neither one decides anything in the village.

## What is history and what is not

Every field in `villagers.json` has a tag and a source.

| Tag | What |
|---|---|
| **Attested** | The strike in Year 29 of Ramesses III, because the grain rations, the crew's wages, were late. The words "we are hungry". Amennakht, scribe of the Tomb, who wrote it down. Tomb workers. |
| **Attested, not checked by us** | The jobs of water carrier and gardener. They come from the project brief and the book "Who's Who around Deir el-Medina", which we could not open. Many support staff lived outside the village. |
| **Inferred** | That Amennakht wrote well and answered to the officials. That the crew stopped working first. |
| **Imagined** | Meryt, every invented name, every personality number, who trusts whom, and all the lines that people say. |

- **The strike was about late wages.** It was not a general famine.
- **The well is a simplification for the game.** Deir el-Medina had no natural source of water, and water had to be
  carried there. Water jars should replace the well after the judging.
- **The date.** The game says c. 1157 BCE. Overviews also give c. 1158 BCE for the same Year 29.

Sources:
[Turin Strike Papyrus, Museo Egizio, Cat. 1880](https://collezioni.museoegizio.it/en-GB/material/Cat_1880),
[its highlights](https://collezionepapiri.museoegizio.it/en-GB/section/Papyrus-Collection/History-and-content/Highlights-Turin-Strike-Papyrus/),
and for an overview [Deir el-Medina strikes](https://en.wikipedia.org/wiki/Deir_el-Medina_strikes).

**Credits:** [AKU-PAL](https://aku-pal.uni-mainz.de), Academy of Sciences and Literature Mainz, is the source of the
hieratic signs behind the scribe CNN, through
[Casey and Sober](https://github.com/writingthroughtime/hieratic-complexity-and-sign-names). The network is not part of
this branch, and no image of theirs is in this repository.

## Data files

They are in `Data/Resources/ThothAI`.

| File | Contents |
|---|---|
| `tuning.json` | Every number you may want to change. |
| `glyph_templates.json` | Example drawings for each sign. |
| `concepts.json` | The 13 meanings, their Arabic words and real hieroglyphs, and words nobody can learn yet. |
| `story.json` | The story's chapters, goals, hints and record, in English and Arabic. |
| `places.json` | The zones for the learned places, and the lessons that F10 loads. |
| `MarketThings.prefab` | House, door, jar, road, field and scroll. Made by *Thoth AI > Rebuild the things for the newer words*. |
| `villagers.json` | How each villager learns and lives, and for every field whether it is Attested, Inferred or Imagined. |
| `ground.txt` | What the ground of the village is made of. Made by *Thoth AI > Map the ground of the village*. |
| `learned_walk.json` | What people mind on their way. Learned by `Tools/WalkTraining`. |
| `lines_cache.json` | What villagers say, written in advance. |

## Trying it

Open `Assets/Scenes/AITest.unity` and press Play. Click the ground to walk to Meryt, then click her name. Draw a wave,
press **Speak**, and answer with the tick or the cross. Then press F5, and Meryt teaches Amennakht. To teach a word for
something that is not beside her, click that thing first to point at it.

For the other direction, press F6 and then **Teach me**. Click the thing that the sign means, or a wrong one to see how
she helps. **Next word** goes on, and **Draw** goes back to teaching her.

| Key | Action |
|---|---|
| F1 | Show or hide what villagers are thinking. Every key from here to F12 has a button in the bar. |
| F2 | Make every villager forget everything. |
| F3 | Print every villager's lexicon, P(meaning \| sign), to the console, what they think you know, and how often their help worked. |
| F4 | Simulate 16 games and write `learning_curve.csv`, in `Logs/` in the Editor. It takes a moment. |
| F5 | The villager who understood a word last teaches it to their neighbour. |
| F6 | Show or hide what villagers think you know, in blue. |
| Enter | Speak. |
| Esc | Close the pad. |
| F7 | Open or close the recognizer bench. |
| F9 | The AI Mind dashboard: every model, live. |
| F10 | A **pre-trained** Meryt in the House of Life, and back at the well. |
| F11 | The next day in the village. |
| L | Grain rations on time or late. |
| F12 | The village just before the strike. |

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
**Build for Windows** writes to `Builds/Story`, which is not committed. A build can check itself:
`ThothMaat.exe -storycheck folder` plays the whole story and saves pictures and `result.txt`, and `-selfcheck folder`
does the same for the free game.

`StoryCheck.Run` plays the story from the title to the last line, plays it again, and skips through it. `StoryMistakes.Run`
plays it with wrong answers. `AITestSmoke.Run`, `VillageSmoke.Run` and `StrikeCheck.Run` play the game by themselves in batch mode and save pictures
in `Logs/`. `StrikeCheck` plays the learned places, the strike and the dashboard. The village check also tries walking,
the camera, fading houses, the other villagers, the dictionary and the HUD. The first two measure how Meryt walks: her
speed, whether she turns first, and whether her feet slide.

## The AI in EgyptianVillage.unity

The menu **Thoth AI > Add the AI to the village** did all of this, and can do it again. If a teammate changes the
village and the scene conflicts, take their version and run the menu on it.

| What | Where in the scene |
|---|---|
| `AIWorld` and the debug keys | A new object, `Thoth AI`. The pad, panels and bubbles are made when the game starts. |
| House, door, jar, road, field, scroll | Made from `MarketThings.prefab` when the game starts, so the scene did not change. |
| Bread, empty bowl, row of jars, sun | `Thoth AI/Things to talk about`. Each has a `ConceptObject`. |
| Water | A `ConceptObject` on the team's `Market Well`. |
| Meryt | `Customer at the Well` |
| Amennakht | `Spice Seller` |
| Tomb worker, water carrier, gardener | Played by `West Lane Resident`, `Water Carrier` and `Temple Attendant` once the days pass. |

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

## How people know where they walk

Before, the NavMesh only told a villager where a body fits. They walked across the lake, over goods and through each other.
Now each of them knows the ground, sees who is near, and thinks ahead. This works in `EgyptianVillage.unity` only.

1. **What is under them.** `GroundMap` is a map of the village in squares of 25 cm: sand, lane, stone floor, shore, mat,
   crops, a thing that lies there, or blocked. Each has a cost. A* finds the way that costs least, so they take the lanes and
   go around goods and crops. They slow down on rough ground.
2. **Who is near.** `WalkSense` guesses ten times a second where everybody near will be in the next moments, tries several
   directions and speeds, and takes the best. Whoever carries something heavy has the right of way.
   Two people who talk are walked around, not between.
3. **Where they are going.** They look at where they are going, at whoever comes towards them and at rough ground, and stop
   in front of the person they want to talk to.

How much they mind each of these is 13 numbers in `learned_walk.json`. They were learned with the cross-entropy method in a
simulation of nine people on the real map (`WalkTrainer`, `Tools/WalkTraining`), from our own idea of what good walking is,
not from recordings of people. The NavMesh still keeps every body inside the walkable area.

`WalkCheck` measures one minute in the village, on one computer:

| In one minute | Before | Now |
|---|---|---|
| Walks finished | 43 | 44 |
| Metres in the lake | 17.4 | 0 |
| Way outside the walkable map | 8.1 % | 0 % |
| Way on lanes and stone | 60 % | 79 % |
| Way over things that lie there | 2.7 % | 0.5 % |
| Pairs who walk right through each other | 1 | 0 |
| Seconds touching | 3.1 | 0 |
| Seconds nearer than 0.75 m | 21.3 | 4.1 |
| Sudden jerks | 46 | 1 |

Somebody who carries a load does not see loose things on the ground. That is on purpose: it is how they trip.

**After a house, a lane or a thing in the scene moves,** run *Thoth AI > Map the ground of the village*.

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

- the scribe CNN for Amennakht, and camera input
- live language model calls through a proxy server, in place of the prepared lines
- the Thoth guide, which answers from source cards (RAG)
- the Ma'at trust and provenance system
- generative memory for villagers
- a contextual bandit for teaching, which also looks at the word and the scene
