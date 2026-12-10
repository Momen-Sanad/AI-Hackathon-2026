using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>Writes every understood word into the team's dictionary, once, with the player's own drawing.</summary>
    internal sealed class PlayerDictionary : MonoBehaviour
    {
        private const int Width = 768;
        private const int Height = 320;
        private const int Margin = 36;
        private const int PenRadius = 4;
        private static readonly Color32 White = new(255, 255, 255, 255);
        private static readonly Color32 Ink = new(45, 28, 20, 255);

        private readonly HashSet<string> known = new();
        private DictionaryStorage storage;

        public static PlayerDictionary Create(Transform parent)
        {
            // In a web build the browser answers by GameObject name, so the name has to be unique.
            var book = new GameObject($"ThothAIDictionary-{Guid.NewGuid():N}").AddComponent<PlayerDictionary>();
            book.transform.SetParent(parent, false);
            book.storage = book.gameObject.AddComponent<DictionaryStorage>();
            return book;
        }

        public void Remember(Concept concept, IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            if (!known.Add(concept.Id))
                return;

            storage.Load((entries, error) =>
            {
                // A word learned in an earlier session is already there.
                if (!this || entries != null && entries.Any(entry => entry.translation == concept.English))
                    return;
                var page = new DictionaryDrawing
                {
                    id = Guid.NewGuid().ToString("N"),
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
                        known.Remove(concept.Id);
                        return;
                    }
                    var panel = FindFirstObjectByType<DictionaryController>(FindObjectsInactive.Include);
                    if (panel)
                        panel.AddExternal(page);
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
