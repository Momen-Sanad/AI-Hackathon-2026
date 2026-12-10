using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Nobody tells the player in words where to begin, so a soft light lies around Meryt and the well. Meryt's goes
    /// out when the player speaks to her, and the well's when she has understood the first word.
    /// </summary>
    internal sealed class StartGuide : MonoBehaviour
    {
        private const int Pixels = 128;
        private const float FadeSeconds = 1.2f;
        private const float AboveGround = 0.12f;

        private AIWorld world;
        private VillagerMind villager;
        private Glow person;
        private Glow thing;
        private bool hasSpoken;
        private bool hasTaught;

        internal bool ShowsVillager => person != null && person.Strength > 0;
        internal bool ShowsThing => thing != null && thing.Strength > 0;

        public static StartGuide Create(AIWorld world)
        {
            var guide = new GameObject("Start guide").AddComponent<StartGuide>();
            guide.transform.SetParent(world.transform, false);
            guide.world = world;
            return guide;
        }

        private void Start()
        {
            var style = world.Tuning.Guide;
            foreach (var mind in world.Minds)
                if (mind.Brain.Profile.Id == style.Villager)
                    villager = mind;
            if (!villager)
                return;
            var ring = Ring();
            person = new Glow(transform, villager.transform, ring, style.VillagerRadius);
            foreach (var item in ConceptObject.All)
                if (item.ObjectId == style.Thing)
                    thing = new Glow(transform, item.transform, ring, style.ThingRadius);
        }

        /// <summary>The light comes back when the lesson starts again.</summary>
        public void Restart() => hasSpoken = hasTaught = false;

        private void LateUpdate()
        {
            if (!villager)
                return;
            hasSpoken |= world.Pad.Villager == villager;
            hasTaught |= villager.Brain.Now.State == MindState.Understood;
            float pulse = 0.45f + 0.2f * Mathf.Sin(2.5f * Time.time);
            person.Show(!hasSpoken && !hasTaught, pulse);
            thing?.Show(!hasTaught, pulse);
        }

        /// <summary>A bright ring that fades to both sides.</summary>
        private static Sprite Ring()
        {
            var texture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Pixels * Pixels];
            const float middle = (Pixels - 1) / 2f;
            for (int y = 0; y < Pixels; y++)
            for (int x = 0; x < Pixels; x++)
            {
                float away = new Vector2(x - middle, y - middle).magnitude / middle;
                float ring = Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(away - 0.78f) / 0.2f);
                float inside = away < 0.78f ? 0.35f * away : 0;
                pixels[y * Pixels + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Max(ring, inside)));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return Sprite.Create(texture, new Rect(0, 0, Pixels, Pixels), Vector2.one / 2);
        }

        private sealed class Glow
        {
            private readonly Transform target;
            private readonly Image light;

            public float Strength { get; private set; }

            public Glow(Transform parent, Transform target, Sprite ring, float radius)
            {
                this.target = target;
                var canvas = UIKit.WorldCanvas($"Light around {target.name}", parent, Vector2.one * 2, radius);
                ((RectTransform)canvas.transform).pivot = Vector2.one / 2;
                canvas.transform.rotation = Quaternion.Euler(90, 0, 0);
                light = UIKit.Fill(UIKit.Stretch(UIKit.Rect("Ring", canvas.transform)), UIKit.Gold);
                light.sprite = ring;
            }

            public void Show(bool on, float pulse)
            {
                Strength = Mathf.MoveTowards(Strength, on && target ? 1 : 0, Time.deltaTime / FadeSeconds);
                light.enabled = Strength > 0;
                if (!light.enabled || !target)
                    return;
                light.color = new Color(UIKit.Gold.r, UIKit.Gold.g, UIKit.Gold.b, Strength * pulse);
                light.canvas.transform.position = new Vector3(target.position.x, AboveGround, target.position.z);
            }
        }
    }
}
