using System.Linq;
using System.Collections.Generic;
using EgyptianVillage;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// A papyrus with a text in columns of hieroglyphs, read from top to bottom and from left to right. It looks like
    /// the team's reading panel. One per scene.
    /// </summary>
    internal sealed class GlyphPanel : MonoBehaviour
    {
        private const float Width = 1216;
        private const float Height = 720;
        private const float Border = 5;
        private const float Top = 112;
        private const float Bottom = 64;
        /// <summary>The plain part of the team's dictionary picture, without the title that is painted on it.</summary>
        private static readonly Rect PlainPaper = new(0.13f, 0.15f, 0.74f, 0.61f);
        private static readonly Color Shade = new(0.07f, 0.05f, 0.03f, 0.73f);
        private static readonly Color Frame = new(0.71f, 0.46f, 0.20f);

        private AIWorld world;
        private WorldText text;
        private VillageInteractionUI player;
        private Canvas canvas;
        private RawImage paper;
        private RectTransform title;
        private RectTransform signs;
        private RectTransform frame;
        private TMP_Text footer;
        private readonly HashSet<string> revealedSigns = new();

        public bool IsOpen => canvas.gameObject.activeSelf;
        public Reading Reading { get; private set; }
        internal Button CloseButton { get; private set; }

        public static GlyphPanel Create(AIWorld world)
        {
            var panel = new GameObject("Glyph Scroll").AddComponent<GlyphPanel>();
            panel.transform.SetParent(world.transform, false);
            panel.world = world;
            panel.Build();
            world.KnowledgeChanged += panel.Redraw;
            return panel;
        }

        private void Build()
        {
            canvas = UIKit.Canvas("Canvas", transform, 12, clickable: true);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Shade", canvas.transform)), Shade, blocksClicks: true);
            frame = UIKit.Rect("Papyrus", canvas.transform);
            frame.sizeDelta = new Vector2(Width, Height);
            UIKit.Fill(frame, Frame);
            paper = UIKit.Stretch(UIKit.Rect("Paper", frame), Border).gameObject.AddComponent<RawImage>();
            paper.raycastTarget = false;
            title = UIKit.Box("Title", frame, 36, Height - 92, Width - 220, 70);
            UIKit.Fill(UIKit.Box("Rule", frame, 36, Height - 98, Width - 72, 2), Frame);
            signs = UIKit.Box("Signs", frame, 36, Bottom, Width - 72, Height - Top - Bottom);
            footer = UIKit.Text(UIKit.Box("Understood", frame, 36, 16, Width - 72, 36), 24, UIKit.Ink,
                TextAlignmentOptions.Center);
            footer.rectTransform.At(16, 16, 592, 36);
            footer.Letters(24, 16);
            CloseButton = UIKit.Button(UIKit.Box("Close glyphs", frame, Width - 134, Height - 71, 100, 45), "Close",
                UIKit.Ink);
            CloseButton.onClick.AddListener(Close);
            canvas.gameObject.SetActive(false);
            // Upright the papyrus is tall, and its columns stand in bands under each other.
            title.At(24, 800, 444, 70);
            frame.Find("Rule").At(24, 792, 576, 2);
            signs.At(24, Bottom, 576, 720);
            CloseButton.At(492, 812, 112, 76);
            var size = frame.sizeDelta;
            Portrait.Layout(frame, () =>
            {
                frame.sizeDelta = Portrait.IsOn ? new Vector2(624, 900) : size;
                Redraw();
            });
        }

        /// <param name="texture">The team's parchment, or null for plain paper.</param>
        public void Open(WorldText scroll, Texture2D texture, VillageInteractionUI reader)
        {
            Close();
            text = scroll;
            player = reader;
            paper.texture = texture;
            paper.uvRect = PlainPaper;
            paper.color = texture ? Color.white : UIKit.Paper;
            if (player.TryGetComponent<NavMeshAgent>(out var agent) && agent.isOnNavMesh)
                agent.ResetPath();
            // Hides the labels. They come back when it is enabled again.
            player.enabled = false;
            canvas.gameObject.SetActive(true);
            Redraw();
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            canvas.gameObject.SetActive(false);
            if (player)
                player.enabled = true;
        }

        private void Redraw()
        {
            if (!IsOpen)
                return;
            Reading = world.Vocabulary.Read(text);
            GlyphCell.Clear(title);
            GlyphCell.Draw(title, 0, 4, 62, world.Texts.Icon(text.Icon));
            for (int i = 0; i < text.Title.Count; i++)
                GlyphCell.Draw(title, 82 + 72 * i, 4, 62, text.Title[i].Hieroglyph);

            GlyphCell.Clear(signs);
            const float gap = 0.18f;
            var area = signs.sizeDelta;
            int across = Portrait.IsOn ? Mathf.Min(4, Reading.Lines.Count) : Reading.Lines.Count;
            int bands = (Reading.Lines.Count + across - 1) / across;
            float column = area.x / across, band = area.y / bands;
            float row = band / Reading.Lines.Max(line => line.Count);
            float size = Mathf.Min(column / 1.45f, row / (1 + GlyphCell.WordShare + gap));
            bool newlyReadable = false;
            for (int x = 0; x < Reading.Lines.Count; x++)
            {
                float left = x % across * column, top = area.y - x / across * band;
                if (x % across > 0)
                    UIKit.Fill(UIKit.Box("Line", signs, left - 1, top - band + 8, 2, band - 16),
                        new Color(Frame.r, Frame.g, Frame.b, 0.45f));
                for (int y = 0; y < Reading.Lines[x].Count; y++)
                {
                    var sign = Reading.Lines[x][y];
                    string key = $"{text.Name}:{x}:{y}";
                    bool reveal = sign.IsKnown && revealedSigns.Add(key);
                    if (!sign.IsKnown) revealedSigns.Remove(key);
                    newlyReadable |= reveal;
                    GlyphCell.Add(signs, left + (column - size) / 2,
                        top - (y + 1) * row + (row - size * (1 + GlyphCell.WordShare)) / 2, size,
                        sign, world.ArabicFont, reveal);
                }
            }
            footer.text = Reading.Summary;
            if (newlyReadable) world.PlayInscriptionSound();
        }

        private void Update()
        {
            if (IsOpen && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                Close();
        }

        private void OnDestroy()
        {
            if (world)
                world.KnowledgeChanged -= Redraw;
        }
    }
}
