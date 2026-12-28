using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Writes words into the team's dictionary: once with the player's own drawing when a villager understood it, and
    /// once with the real hieroglyph when the player could read it.
    /// </summary>
    internal sealed class PlayerDictionary : MonoBehaviour
    {
        private const int Width = 768;
        private const int Height = 320;
        private const int Margin = 36;
        private const int PenRadius = 4;
        internal const string RealSign = "hieroglyph-";
        internal static readonly StoryText OwnTitle = new("Your sign", "علامتك");
        internal static readonly StoryText RealTitle = new("The Egyptian sign", "العلامة المصرية");
        private static readonly Color32 White = new(255, 255, 255, 255);
        private static readonly Color32 Ink = new(45, 28, 20, 255);

        private readonly HashSet<string> known = new();
        /// <summary>What the game wrote, by the ID of the page. The rest the player drew.</summary>
        private readonly Dictionary<string, (string concept, IReadOnlyList<IReadOnlyList<Point>> drawing)> written = new();
        private DictionaryStorage storage;

        /// <summary>A word was added.</summary>
        public event Action Changed;
        public event Action<Concept, IReadOnlyList<IReadOnlyList<Point>>, Transform> Discovered;

        public static PlayerDictionary Create(Transform parent)
        {
            // In a web build the browser answers by GameObject name, so the name has to be unique.
            var book = new GameObject($"ThothAIDictionary-{Guid.NewGuid():N}").AddComponent<PlayerDictionary>();
            book.transform.SetParent(parent, false);
            // The village is loaded again for every new game.
            DictionaryStorage.Clear();
            book.storage = book.gameObject.AddComponent<DictionaryStorage>();
            return book;
        }

        public void Remember(Concept concept, IReadOnlyList<IReadOnlyList<Point>> drawing, Transform source) =>
            Write(concept, drawing, source, Guid.NewGuid().ToString("N"),
                entry => entry.translation == concept.English && !entry.id.StartsWith(RealSign));

        public void RememberHieroglyph(Concept concept, Transform source) =>
            Write(concept, concept.Hieroglyph, source, RealSign + concept.HieroglyphId,
                entry => entry.id == RealSign + concept.HieroglyphId);

        /// <summary>Every translation in the dictionary, also those the player typed in.</summary>
        public void Read(Action<IEnumerable<string>> use) => storage.Load((entries, _) =>
        {
            if (this && entries != null)
                use(entries.Select(entry => entry.translation).ToList());
        });

        /// <summary>Every page for a save. A picture that the game can draw again is not in it.</summary>
        internal IReadOnlyList<SavedPage> Write() => DictionaryStorage.Now.Select(entry =>
        {
            bool isOurs = written.TryGetValue(entry.id, out var page);
            return new SavedPage
            {
                Id = entry.id, CreatedAt = entry.createdAt, Translation = entry.translation,
                Concept = isOurs ? page.concept : null, Drawing = isOurs ? page.drawing : null, Png = isOurs ? null : entry.png
            };
        }).ToList();

        /// <summary>Puts the pages of a saved game into the empty dictionary.</summary>
        internal void Read(IReadOnlyList<SavedPage> pages, Func<string, Concept> conceptOf)
        {
            foreach (var page in pages)
            {
                if (page.Concept == null && page.Png == null)
                    throw new AIDataException("The save has an empty page in the dictionary.");
                string png = page.Png;
                if (page.Concept != null)
                {
                    png = Picture(page.Drawing ?? conceptOf(page.Concept).Hieroglyph);
                    known.Add(page.Drawing == null ? page.Id : page.Concept);
                    written[page.Id] = (page.Concept, page.Drawing);
                }
                storage.Add(new DictionaryDrawing { id = page.Id, createdAt = (long)page.CreatedAt, png = png, translation = page.Translation }, _ => { });
            }
            Changed?.Invoke();
        }

        /// <param name="isSame">Finds the word when it is there already.</param>
        private void Write(Concept concept, IReadOnlyList<IReadOnlyList<Point>> drawing, Transform source, string id,
            Func<DictionaryDrawing, bool> isSame)
        {
            string key = id.StartsWith(RealSign) ? id : concept.Id;
            if (!known.Add(key))
                return;

            storage.Load((entries, error) =>
            {
                if (!this)
                    return;
                if (entries != null && entries.Any(isSame))
                    return;
                var page = new DictionaryDrawing
                {
                    id = id,
                    createdAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    png = Picture(drawing),
                    translation = concept.English
                };
                storage.Add(page, problem =>
                {
                    if (!this)
                        return;
                    if (!string.IsNullOrEmpty(problem))
                    {
                        Debug.LogWarning($"The word \"{concept.English}\" was not saved: {problem}");
                        known.Remove(key);
                        return;
                    }
                    written[id] = (concept.Id, id.StartsWith(RealSign) ? null : drawing);
                    var panel = FindFirstObjectByType<DictionaryController>(FindObjectsInactive.Include);
                    if (panel)
                        panel.AddExternal(page);
                    Changed?.Invoke();
                    Discovered?.Invoke(concept, drawing, source);
                });
            });
        }

        /// <summary>The drawing, centred and unstretched, in the size the dictionary panel expects.</summary>
        private static string Picture(IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            var all = drawing.SelectMany(stroke => stroke).ToList();
            double minX = all.Min(p => p.X), maxX = all.Max(p => p.X);
            double minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
            double scale = Math.Min((Width - 2 * Margin) / Math.Max(1, maxX - minX),
                (Height - 2 * Margin) / Math.Max(1, maxY - minY));
            Vector2 Place(Point p) => new((float)(Width / 2.0 + (p.X - (minX + maxX) / 2) * scale),
                (float)(Height / 2.0 + (p.Y - (minY + maxY) / 2) * scale));

            var pixels = new Color32[Width * Height];
            Array.Fill(pixels, White);
            foreach (var stroke in drawing)
            {
                var from = Place(stroke[0]);
                Stamp(pixels, from);
                foreach (var point in stroke.Skip(1))
                {
                    var to = Place(point);
                    int steps = Mathf.CeilToInt(Vector2.Distance(from, to));
                    for (int i = 1; i <= steps; i++)
                        Stamp(pixels, Vector2.Lerp(from, to, (float)i / steps));
                    from = to;
                }
            }

            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply(false);
            string png = Convert.ToBase64String(texture.EncodeToPNG());
            Destroy(texture);
            return png;
        }

        private static void Stamp(Color32[] pixels, Vector2 at)
        {
            int centreX = Mathf.RoundToInt(at.x);
            int centreY = Mathf.RoundToInt(at.y);
            for (int y = -PenRadius; y <= PenRadius; y++)
            for (int x = -PenRadius; x <= PenRadius; x++)
                if (x * x + y * y <= PenRadius * PenRadius && centreX + x >= 0 && centreX + x < Width
                    && centreY + y >= 0 && centreY + y < Height)
                    pixels[(centreY + y) * Width + centreX + x] = Ink;
        }
    }
}
