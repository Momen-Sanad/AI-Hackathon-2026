using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EgyptianVillage;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using static Thoth.AI.Game.Editor.PlayModeCheck;
using Object = UnityEngine.Object;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// The village check, part two: nobody speaks English, and words the player has learned turn gold in Arabic. While
    /// the whole check runs, <see cref="Scan"/> reads every text that is visible in the world.
    /// </summary>
    internal static class LanguageCheck
    {
        private static readonly string[] Names = { "Meryt", "Amennakht" };
        private static int texts;

        /// <summary>
        /// Throws when a Latin word is visible in the world or on the team's labels and reading panel. The game
        /// interface is left out: the pad, the dictionary, the HUD, and the AI overlays with their subtitles.
        /// </summary>
        public static void Scan()
        {
            foreach (var text in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                // A text on a canvas that is switched off cannot be seen.
                if (text is TextMeshProUGUI && !text.canvas)
                    continue;
                if (!text.isActiveAndEnabled || string.IsNullOrWhiteSpace(text.text) || IsInterface(text))
                    continue;
                texts++;
                string words = Regex.Replace(text.text, "<[^>]*>", "");
                if (Names.Contains(words) || Regex.IsMatch(words, @"^\d+ of \d+ signs understood$"))
                    continue;
                if (Regex.IsMatch(words, "[A-Za-z]{2,}"))
                    throw new InvalidOperationException($"English in the world, on {PathOf(text.transform)}: {words}");
            }
        }

        public static void RequireClean() => Require(texts > 0, $"no English in the world, in {texts} looks at a text");

        private static bool IsInterface(TMP_Text text)
        {
            // The name over the friend's head is what that player calls themselves, not something of the village.
            if (text.GetComponentInParent<CoopAvatar>() || text.GetComponentInParent<MindOverlay>() || text.GetComponentInParent<SpeechBubble>() || text.GetComponentInParent<LifeBubbles>()
                // The museum is in our time, where people read English and Arabic.
                || text.GetComponentInParent<VillageLife>() || text.GetComponentInParent<MuseumHall>())
                return true;
            if (text.GetComponentInParent<Button>() is { } button
                && button == AIWorld.Instance.Scroll.CloseButton)
                return true;
            var canvas = text.canvas ? text.canvas.rootCanvas : null;
            // While a scene is opened or left, a text can be there without a canvas that draws it. Nobody sees it.
            if (!canvas && text is TextMeshProUGUI)
                return true;
            return canvas && canvas.renderMode != RenderMode.WorldSpace
                && !canvas.GetComponentInParent<VillageInteractionUI>() && !canvas.GetComponentInParent<GlyphPanel>();
        }

        private static string PathOf(Transform item) => item.parent ? PathOf(item.parent) + "/" + item.name : item.name;

        // ---------------------------------------------------------------- Before the player knows a word

        public static IEnumerator AtTheStart(AIWorld world)
        {
            Require(world.Guide.ShowsVillager && world.Guide.ShowsThing, "a soft light shows Meryt and the well");
            foreach (var plaque in world.Texts.Signs)
            {
                string material = GameObject.Find(plaque.Name).GetComponent<Renderer>().sharedMaterial.mainTexture.name;
                string path = UnityEditor.AssetDatabase.GetAssetPath(
                    GameObject.Find(plaque.Name).GetComponent<Renderer>().sharedMaterial.mainTexture);
                Require(path.StartsWith("Assets/_project/AI/Signs/"), $"the plaque {material} has hieroglyphs");
            }
            Require(Object.FindObjectsByType<InteractableVillager>(FindObjectsSortMode.None).Length == 0
                && Object.FindObjectsByType<InteractableObject>(FindObjectsSortMode.None).Length == 0,
                "nobody uses the English components");
            yield return Capture("0-start");
        }

        /// <summary>A villager who shows the way. The player stands beside them.</summary>
        public static IEnumerator Directions(AIWorld world, VillageInteractionUI player, string name)
        {
            var villager = Find<GlyphSpeechVillager>(name);
            yield return Until(() => Label(player, name), 10, $"a label appears at the {name}");
            Require(Label(player, name).transform.Find("Signs of a stranger"), "it shows a stranger");
            Require(!Label(player, name).GetComponentsInChildren<TMP_Text>().Any(), "without a word on it");
            yield return Capture("0-stranger");
            yield return Talk(world, player, villager, 0);
            Require(Label(player, name).transform.Find("Signs of somebody known"), "now the label shows who it is");
            yield return Until(() => villager.Body.Arms.IsBusy, 8, $"the {name} points");
            yield return Wait(0.8f);
            var arms = villager.Body.Arms;
            var way = villager.Place.position - villager.Body.transform.position;
            float off = Vector3.Angle(Flat(arms.PointingWay), Flat(way));
            Require(off < 15, $"at {villager.Place.name}, {off:0} degrees off");
            RequireOnScreen(world, villager.Bubble);
            yield return Capture("0-directions");
        }

        /// <summary>The player walks to the Water Carrier and reads the same message as often as they like.</summary>
        /// <param name="known">The words the player has learned.</param>
        public static IEnumerator WaterCarrier(AIWorld world, VillageInteractionUI player, ICollection<string> known,
            string picture)
        {
            const string name = "Water Carrier";
            var villager = Find<GlyphSpeechVillager>(name);
            yield return Go(player, villager.Body.transform.position + villager.Body.Facing * 1.6f);
            yield return Until(() => Label(player, name), 10, $"a label appears at the {name}");
            yield return Talk(world, player, villager, known.Contains("water") ? 1 : 0);

            var translations = villager.Bubble.GetComponentsInChildren<TMP_Text>()
                .Where(text => text.name == "Translation").Select(text => text.text).ToList();
            if (known.Contains("water"))
            {
                Require(translations.SequenceEqual(new[] { ArabicText.ToVisual("مية") }), "and \"water\" is written in Arabic");
                Require(villager.Bubble.transform.GetComponentsInChildren<RectTransform>()
                    .Count(item => item.name == "Highlight") == 1, "on gold");
            }
            else
                Require(translations.Count == 0, "only glyphs, not one word");
            yield return Wait(1);
            RequireOnScreen(world, villager.Bubble);
            yield return Capture(picture);
            // Back to where the rest of the check can see the market.
            yield return Go(player, new Vector3(0, 0, -5.5f));
        }

        // ---------------------------------------------------------------- Afterwards

        public static IEnumerator Library(AIWorld world, VillageInteractionUI player, ICollection<string> known)
        {
            const string name = "The Flood Ledger";
            // It is a long way. The route itself is the team's, and was there before.
            player.GetComponent<NavMeshAgent>().Warp(OnNavMesh(Find<GlyphSpeechVillager>("Library Archivist").transform.position
                + Vector3.right * 5));
            yield return Wait(2.5f);
            yield return Capture("12-library");

            var scroll = Find<GlyphScroll>(name);
            yield return Go(player, OnNavMesh(scroll.transform.position));
            yield return Until(() => Label(player, name), 10, "a label appears at the flood ledger");
            Require(Label(player, name).transform.Find("Signs of a stranger"), "it shows a scroll, not a title");
            yield return Click(Centre(Label(player, name)));
            yield return null;
            Require(world.Scroll.IsOpen, "the scroll opens");
            int expected = world.Texts.Find(name).Lines.Sum(line => line.Count(sign => known.Contains(sign.Id)));
            Require(world.Scroll.Reading.Understood == expected && expected > 0, $"it says {world.Scroll.Reading.Summary}");
            yield return Wait(0.3f);
            yield return Capture("12-scroll");
            yield return Click(Centre(world.Scroll.CloseButton));
            Require(!world.Scroll.IsOpen && player.enabled, "Close closes it");
            yield return Until(() => Label(player, name), 5, "the label comes back");
            Require(Label(player, name).transform.Find("Signs of somebody known"), "with the sign of the scroll");

            var archivist = Find<GlyphSpeechVillager>("Library Archivist");
            yield return Go(player, OnNavMesh(archivist.Body.transform.position + archivist.Body.Facing * 1.5f));
            yield return Until(() => Label(player, archivist.DisplayName), 10, "a label appears at the archivist");
            yield return Talk(world, player, archivist, known.Contains("water") ? 1 : 0);
            yield return Until(() => archivist.Body.Arms.IsBusy, 8, "the archivist points at the table");
            yield return Wait(0.8f);
            yield return Capture("12-archivist");
        }

        // ---------------------------------------------------------------- Helpers

        private static IEnumerator Talk(AIWorld world, VillageInteractionUI player, GlyphSpeechVillager villager, int understood)
        {
            yield return Click(Centre(Label(player, villager.DisplayName)));
            yield return null;
            Require(villager.Bubble.IsVisible, $"the {villager.DisplayName} answers in hieroglyphs");
            var reading = villager.Bubble.Reading;
            Require(reading.Understood == understood && reading.Total == villager.Text.Lines[0].Count, reading.Summary);
        }

        private static IEnumerator Go(VillageInteractionUI player, Vector3 place)
        {
            place = OnNavMesh(place);
            player.GetComponent<NavMeshAgent>().SetDestination(place);
            yield return Until(() => Flat(player.transform.position - place).magnitude < 0.5f, 25,
                $"the player walks to {place}");
            yield return Wait(1);
        }

        private static Vector3 OnNavMesh(Vector3 place)
        {
            Require(NavMesh.SamplePosition(place, out var ground, 2.5f, NavMesh.AllAreas), $"there is ground near {place}");
            return ground.position;
        }

        private static T Find<T>(string name) where T : GlyphInteractable =>
            Object.FindObjectsByType<T>(FindObjectsSortMode.None).First(item => item.DisplayName == name);

        private static Button Label(VillageInteractionUI player, string name) =>
            player.GetComponentsInChildren<Button>().FirstOrDefault(button => button.name == name);

        private static void RequireOnScreen(AIWorld world, GlyphBubble bubble)
        {
            var corners = new Vector3[4];
            ((RectTransform)bubble.GetComponentInChildren<Canvas>().transform).GetWorldCorners(corners);
            Require(corners.Select(world.View.WorldToViewportPoint).All(at => at.x is >= 0 and <= 1 && at.y is >= 0 and <= 1),
                "the bubble is on the screen");
        }

        private static Vector3 Flat(Vector3 way) => Vector3.ProjectOnPlane(way, Vector3.up);
    }
}
