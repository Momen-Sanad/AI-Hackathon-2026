# Can it grow?

Measured on 28 December 2026. Computer: Intel i7-13700H, 32 GB, one thread used. Two copies of Unity were running at the same time, so a quiet computer is probably faster.

Run it again yourself, in the project folder (about 10 seconds):

```
dotnet run -c Release --project Tools/ScaleBench
```

## The simulation with 10, 50 and 100 villagers

**Daily life.** One day has 400 seconds with 10 steps in each second. People decide with what they learned (RL), remember what they saw and tell it to others.

| People | Time for one whole day | Time for one step | Slowest step | Memory |
|---|---|---|---|---|
| 10 | 37 to 50 ms | about 0.01 ms | 0.5 ms | 0.3 MB |
| 50 | 114 to 119 ms | about 0.03 ms | 0.8 ms | 1.0 MB |
| 100 | 409 to 742 ms | 0.10 to 0.19 ms | 2.1 ms | 2.5 MB |

**The strike.** Every villager weighs what to do, and complaints travel in words they learned.

| Villagers | Time for one day | Memory |
|---|---|---|
| 10 | 5 to 8 ms | 0.02 MB |
| 50 | 23 to 32 ms | 0.1 MB |
| 100 | 15 to 34 ms | 0.3 MB |

The two numbers in a cell come from two measurements.

### What this does and does not say

- The computing is not the limit. Even with 100 people one step takes about 1 % of a picture at 60 pictures a second.
- From 50 to 100 people the time grows 4 to 6 times, not 2 times. People look at everybody around them, so it grows with the square. For 1,000 people we would need a grid, so that everybody only looks at who is near.
- **Not measured:** the game with 50 or 100 people on the screen. Every body has an animation, a shadow and a way to find. That costs much more than the thinking. Our game shows about 14 villagers.
- **Not a real village:** the extra people are copies of ours, each group a street further. This shows the time, not whether 100 such people live an interesting life or start a believable strike.

## How to add something

| What | Only data files | Also needs |
|---|---|---|
| A word | yes, see below | a thing to click in the village, if there is none for it yet |
| Lines of a villager | yes: `lines_cache.json`, `life.json` | nothing |
| A place or a side quest marker | yes: `places.json` | nothing |
| A person of the daily life | `life.json` | training (`Tools/LifeTraining`, about 20 minutes on 8 cores), or they decide with our simple rules |
| A villager who joins the strike | `villagers.json` | a body in the scene. Then the days of the strike must be checked again, because everybody changes everybody |
| A side quest | texts, colour, sign and place in `side_quests.json` | code for its steps in `SideQuests.cs` |
| A chapter | texts, trailer and map in `story.json` | code: the order in `Story.cs`, its goals in `StoryMode.cs`, and a check |
| Another village | `places.json`, `life.json`, the map in `story.json` | a scene with ground to walk on (NavMesh) |
| Another ancient language | words, signs and lines | the fonts, an expert for the sources, and the small scribe model trained again (`Tools/ScribeTraining`) |

## A real example: the word "month"

The test `MoreSignsTests.OneMoreWordNeedsOnlyDataFiles` adds the word "month" while it runs. No line of the program changes. Afterwards both speaking villagers learn it in two lessons, one passes it on to the other, and one teaches it to the player. The recognizer knows at least 190 of 200 shaky drawings of its sign.

These are all the changes it makes:

| File | Change |
|---|---|
| `concepts.json` | in the entry `month`, which was there already with its hieroglyph: add `"later": true`, and `"objects": ["moon_dish"]` instead of an empty list |
| `tuning.json` | one entry in `simulation.signs`: `"month": "g_crescent"` |
| `more_glyphs.json` | one new sign `g_crescent` with two drawings |

For the real game two more files are needed. The test does not cover them:

| File | Change |
|---|---|
| `lines_cache.json` | 18 lines: 9 moments for each of the two speaking villagers, in Egyptian Arabic and English |
| `places.json` and `MoreThings.prefab` | the thing to click, here a dish with a moon, and where it stands |

Without the 18 lines the villagers still learn the word, but they speak with a general sentence.

The word "month" is not in the game. The seven words tree, stone, fire, canal, night, carry and village were added in the same way, and those are in the game: in "AI demo" and in "Stay in the village".

## From 20 to 27 words

These seven are not built. This is a proposal, with the thing to click for each one:

| Word | Thing to click | Note |
|---|---|---|
| hear | the ear of the villager, as "see" uses the eyes | a gesture, no new object |
| well | the bucket and rope of the well | the well itself means "water" today, so the two must look clearly different |
| month | a dish with a crescent moon, beside the night panel | the test above shows that the word works |
| great | a big jar next to a very small one | |
| west | a small panel with the sun going down behind the hills | |
| south | a model boat with its sail up | boats sailed south with the wind |
| north | a model boat with its sail down | and drifted north with the river |

With all 27 the recognizer and the two lessons must be measured again.

## What stays a limit

- The drawing recognizer compares a drawing with every sign. With 20 signs it finds 99.4 % of shaky drawings. The more signs, the more look alike.
- With 20 words a villager is a little less sure after two lessons than with 13, because more meanings are possible.
- The learned behaviour (RL) belongs to the people it was trained for. A new person needs training.
- The five villagers of the story decide about the strike with our rules, not with RL.

## بالعربي

جرّبنا المحاكاة بـ 10 و50 و100 شخص. يوم كامل لـ 100 شخص بياخد أقل من ثانية، والذاكرة حوالي 2.5 ميجا. يعني الحساب مش هو المشكلة. اللي ماقسناهوش هو اللعبة نفسها بـ 100 شخص على الشاشة، وده أتقل بكتير.

عشان تزوّد كلمة، بتغيّر ملفات بيانات بس، من غير ما تلمس الكود. لو مفيش في القرية حاجة تتداس للكلمة دي، لازم تعمل واحدة. شخص جديد محتاج تدريب، وفصل جديد محتاج كود.
