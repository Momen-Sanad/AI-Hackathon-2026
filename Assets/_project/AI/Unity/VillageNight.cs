using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The light of the hour by which the people of the village live: a warm evening, a blue night with a moon and small oil
    /// lamps at the doors, and the morning. It only changes the light. Everything can still be seen at night, so that a
    /// lesson can go on.
    /// </summary>
    internal sealed class VillageNight : MonoBehaviour
    {
        // As on the clock of the screen: the night begins at 0.82, and the first light comes shortly before the day ends.
        private const float Dusk = 0.70f, Dark = 0.84f, FirstLight = 0.965f;
        private const float SecondsToFollow = 1.6f, LampRange = 6.5f, LampPower = 2.6f;
        private static readonly Color Moon = new(0.50f, 0.64f, 1.00f), Sunset = new(1.00f, 0.58f, 0.34f), NightAir = new(0.07f, 0.09f, 0.18f);
        private static readonly Color NightAmbient = new(0.46f, 0.55f, 0.82f);

        private AIWorld world;
        private Light sun;
        private Color daylight, fog, sky, equator, ground, background;
        private float power, shadow, pulse;
        private readonly List<(Light light, float phase)> lamps = new();
        private readonly List<Renderer> flames = new();

        /// <summary>0 by day and 1 in the middle of the night, as it can be seen now.</summary>
        internal float Darkness { get; private set; }
        internal float Warmth { get; private set; }

        public static VillageNight Create(AIWorld world, LifeScript script, Transform parent, Material plain)
        {
            var night = new GameObject("Night").AddComponent<VillageNight>();
            night.transform.SetParent(parent, false);
            night.world = world;
            night.sun = RenderSettings.sun ? RenderSettings.sun
                : FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(light => light.type == LightType.Directional);
            if (night.sun)
                (night.daylight, night.power, night.shadow) = (night.sun.color, night.sun.intensity, night.sun.shadowStrength);
            (night.fog, night.sky, night.equator, night.ground) = (RenderSettings.fogColor, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor);
            night.background = world.View.backgroundColor;
            Material clay = new(plain) { color = new Color(0.55f, 0.29f, 0.17f), mainTexture = null }, fire = new(plain) { color = new Color(1, 0.80f, 0.35f), mainTexture = null };
            fire.EnableKeyword("_EMISSION");
            fire.SetColor("_EmissionColor", new Color(2.2f, 1.2f, 0.35f));
            var places = script.People.Where(person => person.Lives).SelectMany(person => person.Day.Where(shift => shift.AtNight).Select(shift => shift.Place).Prepend(person.Home))
                .Concat(new[] { script.Water[0], script.Library[0], new Spot(1.4, -10.2), new Spot(8.2, 1.2) });
            foreach (var place in places)
                night.Light(VillagePlaces.Ground(new Vector3((float)place.X + 0.7f, 0, (float)place.Z + 0.7f)), clay, fire);
            return night;
        }

        private void Light(Vector3 place, Material clay, Material fire)
        {
            GameObject Part(PrimitiveType kind, Vector3 at, Vector3 size, Material paint)
            {
                var part = GameObject.CreatePrimitive(kind);
                Destroy(part.GetComponent<Collider>());
                part.name = "Oil lamp";
                part.transform.SetParent(transform, false);
                part.transform.SetPositionAndRotation(place + at, Quaternion.identity);
                part.transform.localScale = size;
                part.GetComponent<Renderer>().sharedMaterial = paint;
                return part;
            }
            Part(PrimitiveType.Sphere, Vector3.up * 0.07f, new Vector3(0.30f, 0.14f, 0.22f), clay);
            var flame = Part(PrimitiveType.Sphere, Vector3.up * 0.21f, new Vector3(0.07f, 0.17f, 0.07f), fire).GetComponent<Renderer>();
            flame.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flames.Add(flame);
            var light = new GameObject("Lamplight").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.position = place + Vector3.up * 1.3f;
            light.type = LightType.Point;
            light.color = new Color(1, 0.66f, 0.32f);
            light.range = LampRange;
            light.shadows = LightShadows.None;
            lamps.Add((light, 10 * lamps.Count));
        }

        /// <summary>In the story a whole day passes with one press, and a night with it.</summary>
        internal void Pass() => pulse = 1;

        /// <param name="share">The hour, from 0 to 1.</param>
        internal void Show(float share)
        {
            Color sunlight = world.Story.IsRunning ? world.Story.Sunlight : daylight;
            float dark = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Dusk + 0.05f, Dark, share)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(FirstLight, 1, share)));
            float warm = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Dusk - 0.08f, Dusk + 0.05f, share)) * (1 - dark) * (share < Dark ? 1 : 0);
            // The official comes by day, and his face has to be seen.
            if (world.Story.IsWithOfficial)
                dark = warm = 0;
            pulse = Mathf.MoveTowards(pulse, 0, Time.deltaTime / 1.5f);
            dark = Mathf.Max(dark, 0.9f * Mathf.Sin(Mathf.PI * pulse));
            float step = Time.deltaTime / (pulse > 0 ? 0.3f : SecondsToFollow);
            Darkness = Mathf.MoveTowards(Darkness, dark, step);
            Warmth = Mathf.MoveTowards(Warmth, warm, step);
            if (sun)
            {
                sun.color = Color.Lerp(Color.Lerp(sunlight, sunlight * Sunset * 1.25f, 0.8f * Warmth), Moon, Darkness);
                sun.intensity = power * Mathf.Lerp(1, 0.52f, Darkness);
                sun.shadowStrength = Mathf.Lerp(shadow, 0.55f, Darkness);
            }
            Color Air(Color day) => Color.Lerp(Color.Lerp(day, day * new Color(1, 0.80f, 0.70f), Warmth), day * NightAmbient, Darkness);
            RenderSettings.ambientSkyColor = Air(sky);
            RenderSettings.ambientEquatorColor = Air(equator);
            RenderSettings.ambientGroundColor = Air(ground);
            RenderSettings.fogColor = Color.Lerp(fog, NightAir, Darkness);
            world.View.backgroundColor = Color.Lerp(background, NightAir, Darkness);
            float lit = Mathf.Max(Darkness, 0.35f * Warmth);
            foreach (var (light, phase) in lamps)
            {
                light.enabled = lit > 0.02f;
                light.intensity = LampPower * lit * (0.86f + 0.28f * Mathf.PerlinNoise(phase, 2.2f * Time.time));
            }
            foreach (var flame in flames)
                flame.enabled = lit > 0.1f;
        }
    }
}
