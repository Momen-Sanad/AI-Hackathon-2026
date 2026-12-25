using System.Collections;
using System.Linq;
using UnityEngine;
using static Thoth.AI.Game.Editor.PlayModeCheck;

namespace Thoth.AI.Game.Editor
{
    /// <summary>Plays the end of the film once for every answer to the official, with a picture of every shot.</summary>
    internal static class MuseumCheck
    {
        public static void Run() => Begin("museum", VillageMenu.ScenePath);

        /// <summary>The picture itself. On a page nothing else changes its colours.</summary>
        private static void Save(MuseumFilm film, string name)
        {
            var before = RenderTexture.active;
            RenderTexture.active = (RenderTexture)film.Picture;
            var image = new Texture2D(film.Picture.width, film.Picture.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            System.IO.File.WriteAllBytes($"Logs/museum-{name}.png", image.EncodeToPNG());
            Object.Destroy(image);
            RenderTexture.active = before;
        }

        public static IEnumerator Check()
        {
            yield return Wait(1.5f);
            var world = AIWorld.Instance;
            var signs = new[] { "water", "hungry", "many" }.Select(word => world.Concept(word).Hieroglyph).ToList();
            var canvas = UIKit.Canvas("Museum check", null, 87, false);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Black", canvas.transform)), Color.black);
            var image = UIKit.Box("Film", canvas.transform, 0, 118, 1600, 663).gameObject.AddComponent<UnityEngine.UI.RawImage>();
            int seen = world.View.cullingMask;
            foreach (var ending in new Answer?[] { Answer.Names, Answer.Truth, Answer.Lie, Answer.Silence, null })
            {
                int shone = 0;
                // Silence left the stone as it was in the beginning.
                var film = MuseumFilm.Create(world, null, ending == Answer.Silence ? signs.Take(0).ToList() : signs, ending, () => shone++);
                Require(film, "the hall can be built");
                image.texture = film.Picture;
                if (ending == Answer.Names)
                {
                    film.Play(MuseumFilm.Part.Return);
                    foreach (float at in new[] { 0.6f, 1.8f, 3.0f, 9.4f, 11.4f, 14.0f })
                    {
                        yield return Until(() => film.Seconds >= at, 20, $"the way home at {at} s");
                        Save(film, $"return-{at:00.0}");
                    }
                    yield return Until(() => film.IsOver, 20, "the way home ends");
                    Require(shone == 1 && film.Dark < 0.01f && film.Gold < 0.01f, "the sign shone once, and the hall can be seen");
                }
                film.Play(MuseumFilm.Part.Find);
                int shot = 0;
                foreach (float at in ending == null ? new[] { 9f } : new[] { 3.5f, 7.0f, 9.0f, 11.0f, 14.8f })
                {
                    yield return Until(() => film.Seconds >= at, 20, $"{ending} at {at} s");
                    Save(film, $"{ending?.ToString() ?? "None"}-{++shot}");
                }
                film.Finish();
                yield return null;
                Require(film.IsOver && film.Dark < 0.01f, $"{ending}: it can jump to its end");
                Object.Destroy(film.gameObject);
                yield return null;
                yield return null;
                Require(world.View.cullingMask == seen && RenderSettings.sun.enabled, "the village has its light and its picture back");
            }
            // A longer game leaves more signs.
            var many = world.Concepts.Take(StoneScreen.MaxWords).Select(concept => concept.Hieroglyph).ToList();
            var full = MuseumFilm.Create(world, null, many, null, null);
            full.Play(MuseumFilm.Part.Find);
            yield return Until(() => full.Seconds >= 3.5f, 20, "a stone with eight signs");
            Save(full, "Eight");
            Object.Destroy(full.gameObject);
            yield return null;
            Object.Destroy(canvas.gameObject);
            yield return Stones(world);
        }

        /// <summary>The pages of the story themselves: what the player knew, and what is left of it after each answer.</summary>
        private static IEnumerator Stones(AIWorld world)
        {
            var script = AIData.LoadStory();
            var log = new StoryLog();
            foreach (string word in new[] { "water", "hungry", "many" })
                log.Read("meryt", word);
            foreach (var ending in new Answer?[] { Answer.Names, Answer.Truth, Answer.Lie, Answer.Silence })
            {
                int left = ending == Answer.Silence ? 0 : ending == Answer.Lie ? 1 : 3;
                var screen = StoneScreen.Create(world, null, script, new StoryWriter(script, world.Concepts));
                screen.StartCoroutine(screen.Play(log, ending));
                yield return null;
                screen.Continue();
                yield return null;
                Require(screen.Words.Count == left && !(ending == Answer.Lie && screen.Words[0] != "water"), $"{ending}: {string.Join(", ", screen.Words)} on the player's stone");
                yield return Capture($"page-stone-{ending}");
                for (int page = screen.HomePage; page <= screen.HomePage + 1; page++)
                {
                    screen.Continue();
                    yield return Until(() => screen.Page == page, 5, "the next page");
                    if (page == screen.HomePage)
                        screen.Continue();
                }
                Require(screen.Found == left, $"{ending}: {screen.Found} signs on the stone in the museum");
                yield return Until(() => screen.Film.Seconds >= 1.6f, 20, "the stone can be seen");
                yield return Capture($"page-film-{ending}");
                if (left == 0)
                {
                    yield return Until(() => screen.Film.Seconds >= 7, 20, "the child asks");
                    yield return Capture("page-film-child");
                }
                Object.Destroy(screen.gameObject);
                yield return null;
                yield return null;
            }
        }
    }
}
