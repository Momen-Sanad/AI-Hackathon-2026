using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>A small arrow that floats above a thing: what a villager guesses, or what the player points at.</summary>
    internal sealed class ObjectMarker : MonoBehaviour
    {
        private const float MetresPerPixel = 0.0085f;
        private static readonly Point[][] Arrow =
        {
            new[] { new Point(50, 90), new Point(50, 15) },
            new[] { new Point(22, 45), new Point(50, 15), new Point(78, 45) }
        };

        private AIWorld world;
        private Canvas canvas;
        private HieroglyphRenderer arrow;

        public ConceptObject Target { get; private set; }

        public static ObjectMarker Create(string name, AIWorld world)
        {
            var marker = new GameObject(name).AddComponent<ObjectMarker>();
            marker.transform.SetParent(world.transform, false);
            marker.world = world;
            marker.canvas = UIKit.WorldCanvas("Arrow", marker.transform, new Vector2(70, 70), MetresPerPixel);
            marker.arrow = UIKit.Stretch(UIKit.Rect("Lines", marker.canvas.transform)).gameObject
                .AddComponent<HieroglyphRenderer>();
            marker.arrow.raycastTarget = false;
            marker.arrow.Show(Arrow, 11);
            marker.Show(null, Color.white);
            return marker;
        }

        /// <param name="target">The thing to mark, or null to hide the arrow.</param>
        public void Show(ConceptObject target, Color color)
        {
            Target = target;
            arrow.color = color;
            canvas.gameObject.SetActive(target);
        }

        private void LateUpdate()
        {
            if (!Target)
            {
                canvas.gameObject.SetActive(false);
                return;
            }
            float bob = 0.12f * Mathf.Sin(Time.time * 4);
            canvas.transform.localScale = Vector3.one * (MetresPerPixel * Portrait.WorldScale(world.View));
            UIKit.FaceCamera(canvas, world.View, Target.MarkerPosition + Vector3.up * (0.35f + bob));
        }
    }
}
