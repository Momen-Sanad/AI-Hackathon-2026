using System.Collections.Generic;
using System.Linq;
using EgyptianVillage;
using TMPro;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Turns the name labels of the team's interaction menu into drawings: a plain icon for a stranger, and an icon
    /// with the hieroglyph after the first meeting. The labels of Meryt and Amennakht stay as they are.
    /// </summary>
    internal sealed class GlyphLabels : MonoBehaviour
    {
        private const float Size = 46;
        private const float Padding = 8;
        private const string Drawn = "Signs";

        private readonly Dictionary<string, GlyphInteractable> owners = new();
        private AIWorld world;
        private Transform labels;

        public static GlyphLabels Create(AIWorld world)
        {
            var labels = new GameObject("Glyph Labels").AddComponent<GlyphLabels>();
            labels.transform.SetParent(world.transform, false);
            labels.world = world;
            return labels;
        }

        private void Start()
        {
            if (world.Player)
                labels = world.Player.Find("Village Interaction/Nearby Names");
            foreach (var owner in FindObjectsByType<GlyphInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                owners[owner.DisplayName] = owner;
        }

        // Labels are made in the physics step, so a name is never on the screen, not even for one frame.
        private void LateUpdate()
        {
            if (!labels)
                return;
            foreach (RectTransform label in labels)
                if (owners.TryGetValue(label.name, out var owner) && owner.Text != null)
                    Draw(label, owner.Text);
        }

        private void Draw(RectTransform label, WorldText text)
        {
            bool met = world.HasMet(text.Name);
            string state = Drawn + (met ? " of somebody known" : " of a stranger");
            if (label.Find(state))
                return;
            foreach (var caption in label.GetComponentsInChildren<TMP_Text>(true))
            {
                caption.text = "";
                caption.gameObject.SetActive(false);
            }
            foreach (var old in label.Cast<Transform>().Where(child => child.name.StartsWith(Drawn)).ToList())
                Destroy(old.gameObject);

            var drawings = new List<IReadOnlyList<IReadOnlyList<Point>>>();
            if (met)
            {
                drawings.Add(world.Texts.Icon(text.Icon));
                drawings.AddRange(text.Title.Select(sign => sign.Hieroglyph));
            }
            else
                drawings.Add(world.Texts.Icon(text.IsScroll ? "scroll" : "person"));
            label.sizeDelta = new Vector2(Padding + drawings.Count * (Size + Padding), Size + Padding);
            var signs = UIKit.Stretch(UIKit.Rect(state, label));
            for (int i = 0; i < drawings.Count; i++)
                GlyphCell.Draw(signs, Padding + i * (Size + Padding) + 3, Padding / 2 + 3, Size - 6, drawings[i]);
        }
    }
}
