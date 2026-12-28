using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Lets a finished build check itself. ThothMaat.exe -selfcheck folder recognizes our example drawings and plays the
    /// strike of the free game. ThothMaat.exe -storycheck folder plays the whole story from the title to the last line.
    /// Both save pictures and result.txt in the folder, and quit. With -menu the story
    /// begins at the main menu. Without those arguments it does nothing.
    /// </summary>
    internal sealed class BuildCheck : MonoBehaviour
    {
        private string folder, errors = "";
        private string papyrus = "";
        private bool isStory;
        private Answer answer = Answer.Truth;
        private bool mutes, watchesFilm, fromMenu;
        private const string Village = "EgyptianVillage";
        private int frames;
        private float measuredFrom;

        [RuntimeInitializeOnLoadMethod]
        private static void Begin()
        {
            var words = Environment.GetCommandLineArgs();
            bool story = words.Contains("-storycheck");
            int at = Array.IndexOf(words, story ? "-storycheck" : "-selfcheck");
            if (Application.isEditor || at < 0 || at + 1 >= words.Length)
                return;
            Application.runInBackground = true;
            var check = new GameObject("Build check").AddComponent<BuildCheck>();
            check.isStory = story;
            int ending = Array.IndexOf(words, "-ending");
            if (ending >= 0 && ending + 1 < words.Length)
                Enum.TryParse(words[ending + 1], true, out check.answer);
            check.mutes = words.Contains("-muted");
            check.watchesFilm = words.Contains("-film");
            check.fromMenu = words.Contains("-menu");
            DontDestroyOnLoad(check.gameObject);
            check.folder = Path.GetFullPath(words[at + 1]);
        }

        private void OnEnable() => Application.logMessageReceived += Hear;
        private void OnDisable() => Application.logMessageReceived -= Hear;

        private void Hear(string message, string trace, LogType type)
        {
            if (type != LogType.Log && type != LogType.Warning)
                errors += $"{type}: {message}\n{trace}\n";
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            if (fromMenu)
                yield return PressPlay();
            else if (SceneManager.GetActiveScene().name != Village)
                SceneManager.LoadScene(Village);
            yield return new WaitForSeconds(4);
            var world = AIWorld.Instance;
            if (isStory)
            {
                yield return PlayStory(world);
                yield break;
            }
            yield return Picture("0-title");
            world.Story.PlayFreely();
            yield return new WaitForSeconds(3);
            string report = $"{Screen.width} by {Screen.height}, {world.Concepts.Count} words, {world.Minds.Count} villagers who learn\n";
            var examples = AIData.LoadTemplates().Concat(world.HasMoreSigns ? AIData.LoadMoreTemplates() : new List<GlyphTemplates>()).SelectMany(sign => sign.Drawings.Select(drawing => (sign.Id, drawing))).ToList();
            int right = examples.Count(example => world.Recognizer.Recognize(example.drawing)[0].GlyphId == example.Id);
            report += $"{right} of {examples.Count} example drawings recognized\n";
            yield return Picture("1-start");
            Measure();
            world.Village.PrepareStrike();
            yield return new WaitForSeconds(3);
            yield return Picture("2-before");
            world.Village.NextDay();
            yield return new WaitForSeconds(3);
            world.Village.NextDay();
            yield return new WaitForSeconds(2);
            world.Dashboard.Toggle();
            yield return new WaitForSeconds(0.5f);
            yield return Picture("3-dashboard");
            world.Dashboard.Toggle();
            for (float left = 40; left > 0 && !world.Village.IsTitleVisible; left -= Time.deltaTime)
                yield return null;
            yield return new WaitForSeconds(1);
            yield return Picture("4-strike");
            report += Speed("the strike with the bar");
            yield return Learned(world);
            report += learned;
            report += $"{world.Village.Society.Joined} of 5 on strike, the title is {(world.Village.IsTitleVisible ? "on" : "NOT on")} the screen\n";
            File.WriteAllText(Path.Combine(folder, "result.txt"), report + (errors == "" ? "No errors.\n" : errors));
            Application.Quit();
        }

        /// <summary>One click in the middle of the main menu's button, on whatever is really there.</summary>
        private IEnumerator PressPlay()
        {
            yield return new WaitForSeconds(3);
            yield return Picture("0-menu");
            var button = FindFirstObjectByType<MainMenuController>().GetComponentInChildren<UnityEngine.UI.Button>();
            var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
            var rect = (RectTransform)button.transform;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var click = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center)),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(click, hits);
            if (hits.Count == 0 || !ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, click, ExecuteEvents.pointerClickHandler))
                errors += $"The menu's button does not get the click: {(hits.Count == 0 ? "nothing is there" : hits[0].gameObject.name)}\n";
            for (float left = 15; left > 0 && SceneManager.GetActiveScene().name != Village; left -= Time.unscaledDeltaTime)
                yield return null;
            if (SceneManager.GetActiveScene().name != Village)
                errors += "The menu did not open the village.\n";
        }

        private string learned = "";

        /// <summary>Free play with the button RL villagers on: every decision has to follow the learned table.</summary>
        private IEnumerator Learned(AIWorld world)
        {
            while (world.Village.IsTitleVisible)
                yield return null;
            learned = $"at the strike: {world.Village.Society.Joined} of 5 joined\n";
            world.ForgetEverything();
            yield return new WaitForSeconds(1);
            world.Bar["learned"].Button.onClick.Invoke();
            world.Bar["late"].Button.onClick.Invoke();
            learned += $"RL villagers {(world.Village.LearnedDecide ? "on" : "NOT on")}: {world.Village.StripText.Replace("\n", " | ")}\n";
            int followed = 0, different = 0, all = 0;
            for (int day = 0; day < 8; day++)
            {
                world.Bar["nextDay"].Button.onClick.Invoke();
                yield return new WaitForSeconds(0.6f);
                foreach (var agent in world.Village.Society.Agents)
                {
                    var choice = world.Village.Society.Learned.Of(agent.Id);
                    all++;
                    followed += agent.Chosen.Action == (choice.Learned ?? choice.Ours) ? 1 : 0;
                    different += choice.Differs ? 1 : 0;
                }
                learned += $"  day {world.Village.Society.Day}: {string.Join(", ", world.Village.Society.Agents.Select(agent => $"{agent.Name} {agent.Chosen.Action}"))}\n";
                if (day == 4)
                    yield return Picture("5-learned");
            }
            learned += $"{followed} of {all} decisions follow the learned table, {different} are not what ours would do\n";
            Measure();
            world.Bar["mind"].Button.onClick.Invoke();
            yield return new WaitForSeconds(3);
            learned += Speed("AI Mind");
            yield return Picture("5-learned-mind");
            world.Dashboard.LearningButton.onClick.Invoke();
            yield return new WaitForSeconds(0.5f);
            yield return Picture("5-learning");
            world.Dashboard.Toggle();
            world.Bar["learned"].Button.onClick.Invoke();
            learned += $"RL villagers {(world.Village.LearnedDecide ? "still on" : "off again")}\n";
        }

        private string Speed(string what) => $"{frames / (Time.unscaledTime - measuredFrom):0} frames a second with {what}\n";

        private void Update() => frames++;

        /// <summary>Plays like somebody who knows the story, with the buttons and the pad but without a mouse.</summary>
        private IEnumerator PlayStory(AIWorld world)
        {
            var story = world.Story;
            var player = world.Player.GetComponent<EgyptianVillage.VillageInteractionUI>();
            var agent = player.GetComponent<UnityEngine.AI.NavMeshAgent>();
            var meryt = world.Minds.First(mind => mind.Brain.Profile.Id == "meryt");
            var amennakht = world.Minds.First(mind => mind.Brain.Profile.Id == "amennakht");
            var templates = AIData.LoadTemplates();
            var signs = new[] { ("water", SeedGlyphs.Wave), ("hungry", SeedGlyphs.Figure), ("many", SeedGlyphs.ThreeBars) }
                .ToDictionary(pair => pair.Item1, pair => templates.First(sign => sign.Id == pair.Item2).Drawings[0]);
            string report = $"{Screen.width} by {Screen.height}, {QualitySettings.names[QualitySettings.GetQualityLevel()]} quality, "
                + $"{(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)?.msaaSampleCount}x MSAA\n";
            int sync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 1000;
            yield return Picture("0-title");
            float start = Time.time;
            Measure();
            if (mutes)
                world.Sound.Mute(true);
            bool sawSentence = false, sawSources = false, sawMind = false;
            story.Begin();
            if (story.Film)
            {
                yield return Film(story.Film);
                report += film;
                yield return new WaitForSeconds(0.2f);
                yield return Picture("0-village");
                Measure();
            }
            var chapter = Chapter.Title;
            int clicks = 0, pictures = 0, gate = 0;
            // The required quests made the story longer.
            while (Time.time - start < 1200 && !(story.Stone.Page == story.Stone.LastPage && story.Stone.IsCarved))
            {
                yield return new WaitForSeconds(0.5f);
                if (story.Now != chapter)
                {
                    report += $"{Time.time - start,5:0} s  {chapter} is over, {frames / (Time.unscaledTime - measuredFrom):0} frames a second\n";
                    report += papyrus;
                    papyrus = "";
                    chapter = story.Now;
                    pictures = 0;
                    Measure();
                }
                if (story.Screen.IsCardVisible)
                    continue;
                if (story.Shots && story.Shots.Now != ChapterEndScreen.Phase.None)
                {
                    // The look at the gate, before the official asks, is watched to its end.
                    if (story.IsWithOfficial && story.Shots.ShotsShown > gate)
                    {
                        gate = story.Shots.ShotsShown;
                        yield return new WaitForSeconds(1);
                        yield return Picture("6a-gate" + gate);
                    }
                    if (story.Shots.Now == ChapterEndScreen.Phase.Summary)
                    {
                        yield return Picture($"{(int)chapter}-end");
                        story.Endings.ContinueButton.onClick.Invoke();
                        yield return new WaitForSeconds(5);
                        yield return Picture($"{(int)chapter}-next");
                    }
                    continue;
                }
                if (story.IsWithOfficial)
                {
                    yield return MeetOfficial(story.Official);
                    continue;
                }
                if (!sawSentence && world.Village.Society.IsStrike)
                {
                    sawSentence = true;
                    yield return Picture("6-sentence");
                    report += string.Concat(world.Village.Society.Agents.Select(agent => $"       {agent.Name} says: {string.Join(" + ", world.Village.SaidBy(agent.Id))}\n"));
                }
                if (!sawMind && chapter == Chapter.WeAreHungry && world.Village.Society.Day > 2 && story.Screen.Asked == null)
                {
                    sawMind = true;
                    float before = frames / (Time.unscaledTime - measuredFrom);
                    Measure();
                    world.Bar["mind"].Button.onClick.Invoke();
                    yield return new WaitForSeconds(3);
                    report += $"       {before:0} frames a second with the bar, " + Speed("AI Mind");
                    if (world.Village.Society.Learned is { } others)
                        report += string.Concat(world.Village.Society.Agents.Select(agent => others.Of(agent.Id)).Select(choice =>
                            $"       {choice.Villager}: ours {choice.Ours}, RL would {choice.Learned?.ToString() ?? "not seen in training"}{(choice.Differs ? " (different)" : "")}\n"));
                    yield return Picture("6-mind");
                    world.Dashboard.Toggle();
                    Measure();
                }
                if (!sawSources && chapter == Chapter.WeAreHungry && story.Screen.SourcesButton && world.Village.Society.Day > 0)
                {
                    sawSources = true;
                    story.Screen.SourcesButton.onClick.Invoke();
                    yield return new WaitForSeconds(0.5f);
                    yield return Picture("6-sources");
                    story.Sources.CloseButton.onClick.Invoke();
                }
                if (story.IsOnTheWay)
                {
                    agent.SetDestination(story.HousePlace.Value);
                    continue;
                }
                if (story.IsReadingPapyrus)
                {
                    yield return ReadPapyrus(story.Papyrus);
                    continue;
                }
                if (story.IsReadingSigns)
                {
                    if (world.Pad.Villager != amennakht)
                        world.Pad.Open(amennakht, player);
                    else if (amennakht.Teacher.Now.State == LessonState.AwaitingAnswer)
                    {
                        yield return Picture("5b-" + amennakht.Teacher.Now.Concept.Id);
                        amennakht.AnswerLesson(amennakht.Teacher.Now.Concept.Id);
                    }
                    continue;
                }
                if (pictures++ is 3 or 14 && chapter != Chapter.Stone)
                    yield return Picture($"{(int)chapter}-{chapter}-{pictures}");
                if (story.Quests && story.Quests.Destination is { } place && !world.Pad.IsOpen)
                {
                    if (story.Quests.AskButton.isActiveAndEnabled)
                    {
                        story.Quests.AskButton.onClick.Invoke();
                        yield return new WaitForSeconds(0.5f);
                        yield return Picture("5-answer" + story.Quests.Book.StepsOf("askGrain"));
                    }
                    else if (UnityEngine.AI.NavMesh.SamplePosition(place, out var ground, 2, UnityEngine.AI.NavMesh.AllAreas))
                        agent.SetDestination(ground.position);
                    continue;
                }
                switch (chapter)
                {
                    case Chapter.Arrival:
                        agent.SetDestination(new Vector3(1, 0, -2.8f));
                        break;
                    case Chapter.FirstWord or Chapter.EmptyBowl when world.Pad.Villager != meryt:
                        world.Pad.Open(meryt, player);
                        yield return new WaitForSeconds(1);
                        break;
                    case Chapter.FirstWord or Chapter.EmptyBowl:
                        var village = world.Village.Society;
                        string word = chapter == Chapter.FirstWord ? "water" : village.Knows(village.Find("meryt"), "hungry") ? "many" : "hungry";
                        if (meryt.Brain.Now.State == MindState.AwaitingConfirm)
                            (meryt.Brain.Now.Guess == word ? world.Pad.YesButton : world.Pad.NoButton).onClick.Invoke();
                        else if (meryt.Brain.Now.State is MindState.Listening or MindState.Understood or MindState.Confused)
                            world.Pad.Speak(world.FindObject(word, meryt.Home), signs[word]);
                        break;
                    case Chapter.Scribe when world.Pad.Villager != amennakht:
                        world.Pad.Open(amennakht, player);
                        break;
                    case Chapter.Scribe when amennakht.Teacher.Now.State == LessonState.AwaitingAnswer:
                        amennakht.AnswerLesson(amennakht.Teacher.Now.Concept.Id);
                        break;
                    case Chapter.WeAreHungry when story.Screen.Asked is { } asked:
                        yield return new WaitForSeconds(1);
                        story.Screen.Choices[asked.Choices.ToList().IndexOf(asked.True)].onClick.Invoke();
                        yield return new WaitForSeconds(2.5f);
                        break;
                    case Chapter.WeAreHungry when story.Screen.DayButton.isActiveAndEnabled && story.Screen.DayButton.interactable:
                        clicks++;
                        story.Screen.DayButton.onClick.Invoke();
                        break;
                    case Chapter.Stone when story.Stone.IsCarved:
                        yield return Picture($"7-page{story.Stone.Page}");
                        if (story.Stone.Page < story.Stone.LastPage)
                            story.Stone.NextButton.onClick.Invoke();
                        break;
                }
            }
            yield return Picture($"7-page{story.Stone.Page}");
            bool ended = story.Stone.Page == story.Stone.LastPage;
            var writer = new StoryWriter(AIData.LoadStory(), world.Concepts);
            report += $"{(ended ? "The story reached its last line" : "The story did NOT reach its end")} after {Time.time - start:0} s\n"
                + $"{clicks} clicks, the strike on day {world.Village.Society.Day + 1}, {world.Village.Society.Joined} of 5 joined\n"
                + string.Concat(writer.Record(story.Log).Select(line => "  " + writer.Entry(line).English + "\n"))
                + world.Guide.CountSharedWords() + "\n"
                + (story.Quests ? $"memory pieces: {story.Quests.Book.Pieces} of {QuestBook.AllPieces}; quests: {string.Join(", ", story.Quests.Book.All.Select(quest => $"{quest.Id} {story.Quests.Book.StateOf(quest.Id)}"))}\n" : "")
                + $"answer: {story.Official?.Chosen}, trust: {(story.Trust == null ? "" : string.Join(", ", story.Trust.Villagers.Select(id => $"{id} {100 * story.Trust.Trust(id):0}%")))}\n"
                + string.Concat(story.Stone.Mirror.Select(row => $"  {row.Yours.English} | {row.Real?.English} ({row.Truth})\n"))
                + Scribe(story)
                + $"sound {(world.Sound.IsMuted ? "off" : "on")}, loops: {string.Join(", ", world.Sound.Loops)}\n"
                + "effects: " + string.Join(", ", world.Sound.Played.GroupBy(cue => cue).Select(same => $"{same.Key} {same.Count()}")) + "\n";
            QualitySettings.vSyncCount = sync;
            Application.targetFrameRate = -1;
            File.WriteAllText(Path.Combine(folder, "result.txt"), report + (errors == "" ? "No errors.\n" : errors));
            Application.Quit();
        }

        private string film = "";

        /// <summary>Watches the whole film, or skips it after a few seconds.</summary>
        private IEnumerator Film(IntroFilm shown)
        {
            var sound = new float[1024];
            float loudest = 0, begun = Time.realtimeSinceStartup, first = 0, longest = 0;
            double lag = 0, from = 0;
            int counted = 0, next = 0;
            double[] moments = { 0.3, 5, 14, 31, 45, 53, 56 };
            while (shown.End == IntroFilm.Ending.None && Time.realtimeSinceStartup - begun < 90)
            {
                if (first == 0 && shown.IsPlaying && shown.Position > 0)
                {
                    first = Time.realtimeSinceStartup;
                    from = shown.Position;
                }
                if (first > 0 && shown.IsPlaying)
                {
                    counted++;
                    longest = Mathf.Max(longest, Time.unscaledDeltaTime);
                    lag = Math.Max(lag, Math.Abs(Time.realtimeSinceStartup - first - (shown.Position - from)));
                    shown.Sound.GetOutputData(sound, 0);
                    loudest = Mathf.Max(loudest, sound.Max(value => Mathf.Abs(value)));
                    if (next < moments.Length && shown.Position >= moments[next])
                        ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"0-film-{moments[next++]:00}.png"));
                    if (!watchesFilm && shown.Position > 6)
                        shown.Skip();
                }
                yield return null;
            }
            float took = Time.realtimeSinceStartup - first;
            film = $"film: {shown.End}, {took:0.0} of {shown.Length:0.0} s, first picture {first - begun:0.0} s after the click, {counted / Mathf.Max(0.1f, took):0} frames a second, "
                + $"longest frame {longest:0.00} s, at most {lag:0.00} s away from the clock, loudest sound {loudest:0.00}, music {(AIWorld.Instance.Sound.Calm < 0.05f ? "silent" : "HEARD")}; {shown.Problem ?? "no problem"}\n";
            for (int i = 0; i < 4; i++)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"0-opening-{i}.png"));
                yield return new WaitForSecondsRealtime(0.5f);
            }
            while (shown && shown.IsRunning)
                yield return null;
        }

        private static string Scribe(StoryMode story)
        {
            if (story.Stone.Written is not { } written)
                return "no page of the scribe\n";
            return $"scribe: the model {(story.Scribe.HasModel == true ? $"was ready after {story.Scribe.WarmSeconds:0.0} s" : "did not answer")}; "
                + $"{written.Seconds:0.00} s, {written.Accepted} lines by the model, {written.Lines.Count(line => line.RejectedEnglish != null)} refused; {written.Problem ?? "no problem"}\n"
                + string.Concat(written.Lines.Select(line => $"  {line.EnglishBy}: {line.English}" + (line.Rejected == null ? "\n"
                    : $"\n     refused: {line.RejectedEnglish} ({line.Rejected})\n")));
        }

        private IEnumerator MeetOfficial(OfficialScreen screen)
        {
            if (screen.Chosen == null)
            {
                yield return new WaitForSeconds(1);
                yield return Picture("6b-official");
                screen.Choices[(int)answer].onClick.Invoke();
                yield return new WaitForSeconds(1.8f);
                yield return Picture("6b-trust");
            }
            else if (screen.IsEnding)
                yield return Picture("6b-ending");
            if (screen.NextButton)
                screen.NextButton.onClick.Invoke();
        }

        private IEnumerator ReadPapyrus(PapyrusScreen screen)
        {
            if (screen.Choices.Count > 0)
            {
                yield return Picture($"4b-{screen.Session.Sign.Id}");
                screen.Choices.First(choice => choice.word == screen.Session.Sign.Concept).button.onClick.Invoke();
            }
            else if (screen.NextButton.gameObject.activeSelf)
            {
                papyrus += $"       {screen.Session.Sign.Id}: {screen.Bars}; {screen.Message}\n";
                screen.NextButton.onClick.Invoke();
            }
        }

        private void Measure()
        {
            frames = 0;
            measuredFrom = Time.unscaledTime;
        }

        private IEnumerator Picture(string name)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForSeconds(0.5f);
        }
    }
}
