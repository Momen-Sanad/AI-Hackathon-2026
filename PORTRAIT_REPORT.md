# Portrait mode: report

Branch `portrait-friend`, started from `portrait` (a5a0f5a). 29 December 2026.

## Read this first

**Nothing here has been run in Unity.** The computer has no Unity 6000.7.1f1 and no WebGL support (only 6000.3.29f1 and
6000.6.11f1, for Windows). The version was not changed. So there was no `PortraitCheck`, no screenshot of the game, no
playthrough and no web build. The game code was reviewed, fixed by reading and calculating, and type-checked.

**Do not put this branch in front of the judges before the list "Still to do" is done.** `unity-6000.7` is not touched.

## Seen working

The web page, in a browser that emulates a phone, on a local server. The game was replaced by a stand-in that only paints
where its panels are.

| What | Sizes | Result |
|---|---|---|
| Play page before the game (picture, button, invite code) | 360x600 | fits, English and Arabic |
| Control, panel, message and friend badge during play | 360x600 in both languages; 390x664, 390x844, 844x390 in English | nothing leaves the screen; upright at the top centre, sideways at the right edge |
| "You were signed out" window | 360x600, Arabic | fits |
| Two players: a second account joins by code, both see each other, the friend gets the saved story | 390x664 with 360x600 | works |
| A friend with a long Arabic name | 360x600 | the badge shortens it, the message shows all of it |
| Home, guide, My story | 360x600 in both languages; home also at 390x844 | no sideways scrolling, no button under 44 px |

Automatic tests:

| Test | Result |
|---|---|
| Website server (`npm test`) | 56 of 56 pass, before and after the changes |
| Core tests, run outside Unity on .NET 10 | 753 of 754 pass. `ItWritesAtLeastAsManyTrueLinesAsTheLargeModel` stops with an error because it prints from a second thread, which this way of running does not support. Its condition, measured directly, holds: 106 of 106 lines, 92.5% needed |
| Type-check of the game and of the Editor checks | no errors, but against the libraries of Unity 6000.3, **not** a compile in 6000.7 |

## Fixed, but never seen running

All of it applies only while `Portrait.IsOn`.

| Problem | Cause | Now |
|---|---|---|
| Quest header close to the player, next step box over the player | the player stood in the middle of the screen, but the panels leave a free part that is lower | the camera puts the player in the middle of the free part (`BottomBar.PlayerHeight`). Calculated for 360x600: feet at 34 to 43% of the height |
| Speech bubbles too wide | fixed width: 48 to 62% of the screen, English about 7 px | at most 55%, English 24 units instead of 17; laid out again after turning |
| Buildings hide things in a lesson | upright the camera always looked from one side | it tries 18 views and takes the first that hides the fewest things |
| Friend arrow over names and banner, banner over the quest headings | they did not know about each other | the arrow stays between the dock and the lists and avoids names; the banner takes a free place |
| Marker of the next place under the dock or the lists | only the bar was counted | the whole dock and open lists count |
| Labels of five strikers | made smaller until they fitted, sentence about 7 px | two rows at full size where there is height |
| Small text on stone and papyrus | 18 and 28 units on a sheet that is less than half as large | 22 and 44 units; a thin line shows that a list scrolls |
| Close button off the screen (presenter page, learning results), no way shown to close AI Mind | they were on the wide page that is dragged | they stay on the screen |
| Tablet that calls itself a computer: the page's control over the game's top centre | the page looked at touch, the game at the device | the page asks the game. The CSS was seen at 768x1024, a real tablet was not tried |

## Looked at and found right by reading

The touch tilt turns by the same angle on every screen. The map, the official and the stone go back to their wide places.
Story cards (2 labels at most) and the chapter end (3 lines and a choice) have room.

## Known and left

- Turning the phone during a drawing clears the strokes. The code does this on purpose.
- The smallest text in two languages may shrink to 16 units, about 9 px at 360 wide. Raising it could cut texts, which needs a look.
- A message of the page may cover the goal for a few seconds.
- The learning questions (switched off) are still a wide page that is dragged.

## Wide screens

Not proven: the captures at 1600x900 and 844x390 were not made. By reading, the changes on this branch keep the wide values.
But `portrait` itself also carries work from `coop` that does change wide screens: the garden plot at the market, solid spice
sacks and the walking map, the friend arrow that avoids names, and the order of Arabic text with names. Expect those in a comparison.

## Still to do, with Unity 6000.7.1f1 and WebGL

1. Compile. Then `-executeMethod Thoth.AI.Game.Editor.PortraitCheck.Run`, without `-quit` and without `-nographics`. Look at every picture.
2. Look first at what is new: the player's place at 360x600, each lesson's camera, five strikers, the stone, the friend arrow.
3. `PlayModeCheck` upright from chapter 1 to the end. Turn the screen in a lesson, a drawing, a card and the official.
4. At 1600x900 and 844x390 compare with `unity-6000.7`, and run the story, bar, side quest and co-op checks.
5. The Phone build, `Website/tools/compress-builds.js`, and two players on real phones.

If something is wrong, each fix is a commit of its own. "The player walks in the free part" must stay for the waypoint, the friend arrow and the lesson camera, which use it.
