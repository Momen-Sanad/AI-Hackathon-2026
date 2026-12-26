using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace EgyptianVillage
{
    /// <summary>Lightweight, scene-owned desert ambience. All positions refer to the existing village.</summary>
    public sealed class VillageAtmosphere : MonoBehaviour
    {
        [SerializeField] private GameObject dustPrefab;
        [SerializeField] private GameObject smokePrefab;
        [SerializeField] private GameObject firePrefab;
        [SerializeField] private GameObject ripplesPrefab;
        [SerializeField] private GameObject windPrefab;
        [SerializeField] private Material dustMaterial;
        [SerializeField] private Material glowMaterial;
        [SerializeField] private Transform teaService;
        [SerializeField] private Transform well;
        [SerializeField] private Transform[] braziers;
        [FormerlySerializedAs("desertWind")]
        [SerializeField] private AudioClip desertAtmosphere;
        [FormerlySerializedAs("sandBreeze")]
        [SerializeField] private AudioClip desertCountryside;
        [SerializeField] private AudioClip distantBirds;
        [SerializeField, Range(0, 1)] private float atmosphereVolume = 0.24f;
        [SerializeField, Range(0, 1)] private float countrysideVolume = 0.55f;
        [SerializeField, Range(0, 1)] private float birdVolume = 0.12f;
        [SerializeField] private AudioClip[] marketSounds;
        private readonly List<LineRenderer> birds = new();
        private readonly Vector3[] wing = new Vector3[5];
        private static readonly Vector3[] FlightCenters =
        {
            new(0, 3.4f, 5), new(-14, 3.1f, 2), new(-32, 3.8f, 11),
            new(49, 3.3f, -18), new(76, 3.6f, 3), new(96, 3.7f, 11),
            new(101, 3.2f, 34), new(92, 3.1f, -24), new(63, 3.5f, 29)
        };
        private AudioSource desertLoop, breezeLoop, birdLoop, market;
        private const float MarketVolume = 0.2f;

        /// <summary>1 and 1 is the usual village. The story makes the birds and the market quieter and the wind stronger.</summary>
        public void SetBalance(float life, float wind)
        {
            if (desertLoop) desertLoop.volume = Mathf.Clamp01(atmosphereVolume * wind);
            if (breezeLoop) breezeLoop.volume = Mathf.Clamp01(countrysideVolume * wind);
            if (birdLoop) birdLoop.volume = birdVolume * life;
            if (market) market.volume = MarketVolume * life;
        }

        private void Start()
        {
            desertLoop = Loop("Desert atmosphere", desertAtmosphere, atmosphereVolume);
            breezeLoop = Loop("Recorded countryside breeze", desertCountryside, countrysideVolume);
            birdLoop = Loop("Distant desert birds", distantBirds, birdVolume);
            if (teaService && marketSounds != null && marketSounds.Length > 0)
                StartCoroutine(MarketSounds());

            // Three small drifting patches, spread over the gate, lane and market paths.
            Dust(new Vector3(0, 0.10f, -11.5f));
            Dust(new Vector3(0, 0.10f, -6.4f));
            Dust(new Vector3(4.2f, 0.10f, 1.5f));
            Wind(new Vector3(0, 0.22f, -8));
            Wind(new Vector3(4, 0.22f, 0));
            if (teaService)
                Steam(teaService.position + Vector3.up * 0.24f);
            if (braziers != null)
                foreach (var brazier in braziers)
                    if (brazier && brazier.TryGetComponent<Renderer>(out var bowl))
                    {
                        float scale = bowl.bounds.size.y * 0.5f;
                        var origin = bowl.bounds.center + Vector3.up * (scale * 0.64f);
                        Fire(brazier, origin, scale);
                        if (scale > 0.64f)
                            Steam(origin + Vector3.up * 0.33f);
                    }
            if (well && ripplesPrefab)
                Ripple(well.position + Vector3.up * 0.65f);
            CreateBirds();
            CreateSunShaft();
        }

        private AudioSource Loop(string name, AudioClip clip, float volume)
        {
            if (!clip) return null;
            var obj = new GameObject(name);
            obj.transform.SetParent(transform, false);
            var audio = obj.AddComponent<AudioSource>();
            audio.clip = clip;
            audio.loop = true;
            audio.playOnAwake = false;
            audio.spatialBlend = 0;
            audio.volume = volume;
            audio.Play();
            return audio;
        }

        private IEnumerator MarketSounds()
        {
            var obj = new GameObject("Occasional tea service sounds");
            obj.transform.SetParent(transform, false);
            obj.transform.position = teaService.position;
            var audio = obj.AddComponent<AudioSource>();
            audio.spatialBlend = 1;
            audio.rolloffMode = AudioRolloffMode.Linear;
            audio.minDistance = 2;
            audio.maxDistance = 10;
            audio.volume = MarketVolume;
            market = audio;
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(14f, 26f));
                var clip = marketSounds[Random.Range(0, marketSounds.Length)];
                if (clip) audio.PlayOneShot(clip);
            }
        }

        private ParticleSystem Spawn(GameObject prefab, string name, Vector3 position, Material material,
            float rate, int limit, Vector2 lifetime, Vector2 size, Vector2 speed, Color color)
        {
            if (!prefab) return null;
            var obj = Instantiate(prefab, position, Quaternion.identity, transform);
            obj.name = name;
            foreach (var effect in obj.GetComponentsInChildren<CartoonFX.CFXR_Effect>())
                effect.clearBehavior = CartoonFX.CFXR_Effect.ClearBehavior.None;
            var particles = obj.GetComponentInChildren<ParticleSystem>();
            if (!particles) return null;
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = true;
            main.stopAction = ParticleSystemStopAction.None;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startDelay = 0;
            main.maxParticles = limit;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
            main.startSize3D = false;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startColor = color;
            var emission = particles.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
            emission.SetBursts(System.Array.Empty<ParticleSystem.Burst>());
            var shape = particles.shape;
            shape.enabled = true;
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = false;
            var force = particles.forceOverLifetime;
            force.enabled = false;
            var collision = particles.collision;
            collision.enabled = false;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            if (material && renderer) renderer.sharedMaterial = material;
            return particles;
        }

        private void Dust(Vector3 origin)
        {
            var particles = Spawn(dustPrefab, "Floating desert dust", origin, dustMaterial, 4, 18,
                new Vector2(2.4f, 4), new Vector2(0.16f, 0.42f), new Vector2(0.12f, 0.3f), new Color(0.88f, 0.72f, 0.48f, 0.18f));
            if (!particles) return;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(4.2f, 0.45f, 2.1f);
            shape.rotation = Vector3.zero;
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = 0.45f;
            velocity.y = 0.06f;
            velocity.z = 0.10f;
            particles.Play();
        }

        private void Wind(Vector3 origin)
        {
            var particles = Spawn(windPrefab, "Ground-level wind trails", origin, null, 1.3f, 8,
                new Vector2(2, 3), new Vector2(0.2f, 0.42f), new Vector2(0.4f, 0.65f), new Color(0.93f, 0.78f, 0.55f, 0.17f));
            if (!particles) return;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.5f, 0.12f, 2.2f);
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = 1.2f;
            velocity.y = 0.015f;
            velocity.z = 0.25f;
            particles.Play();
        }

        private void Steam(Vector3 origin)
        {
            var particles = Spawn(smokePrefab, "Cooking steam and smoke", origin, dustMaterial, 3, 11,
                new Vector2(1.6f, 2.7f), new Vector2(0.10f, 0.30f), new Vector2(0.16f, 0.3f), new Color(0.74f, 0.69f, 0.61f, 0.27f));
            if (!particles) return;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.07f;
            shape.angle = 12;
            shape.rotation = new Vector3(-90, 0, 0);
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = 0.16f;
            velocity.y = 0.36f;
            velocity.z = 0.035f;
            particles.Play();
        }

        private void Fire(Transform bowl, Vector3 origin, float scale)
        {
            var particles = Spawn(firePrefab, "Brazier flame", origin, glowMaterial, 7, 10,
                new Vector2(0.25f, 0.65f), new Vector2(0.14f, 0.29f) * scale,
                new Vector2(0.3f, 0.46f) * scale, new Color(1f, 0.54f, 0.12f, 0.65f));
            if (!particles) return;
            particles.transform.SetParent(bowl, true);
            foreach (var light in particles.GetComponentsInChildren<Light>())
                light.enabled = false;
            var lights = particles.lights;
            lights.enabled = false;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14;
            shape.radius = 0.09f * scale;
            shape.rotation = new Vector3(-90, 0, 0);
            particles.Play();
        }

        private void Ripple(Vector3 origin)
        {
            var particles = Spawn(ripplesPrefab, "Well water ripples", origin, null, 0.65f, 3,
                new Vector2(2, 2.5f), new Vector2(0.32f, 0.72f), Vector2.zero, new Color(0.57f, 0.86f, 0.9f, 0.22f));
            if (!particles) return;
            particles.transform.rotation = Quaternion.Euler(-90, 0, 0);
            var shape = particles.shape;
            shape.enabled = false;
            particles.Play();
        }

        private LineRenderer Line(string name, Material material, int count, float width, Color color)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.positionCount = count;
            line.startWidth = line.endWidth = width;
            line.startColor = line.endColor = color;
            line.useWorldSpace = true;
            return line;
        }

        private void CreateBirds()
        {
            if (!dustMaterial) return;
            for (int i = 0; i < FlightCenters.Length; i++)
                birds.Add(Line("Distant bird silhouette", dustMaterial, 5, 0.036f, new Color(0.23f, 0.17f, 0.12f, 0.65f)));
        }

        private void LateUpdate()
        {
            for (int i = 0; i < birds.Count; i++)
            {
                float phase = Time.time * (0.16f + 0.024f * (i % 4)) + i * 2.4f;
                float radius = 7 + i % 3;
                var center = FlightCenters[i] + new Vector3(radius * Mathf.Cos(phase),
                    0.65f * Mathf.Sin(phase * 2), 5 * Mathf.Sin(phase));
                float flap = 0.12f * Mathf.Sin(Time.time * (7 + i % 3) + i);
                Vector3 span = new Vector3(Mathf.Cos(phase), 0, Mathf.Sin(phase)) * 0.24f;
                wing[0] = center - span + Vector3.up * flap;
                wing[1] = center - span * 0.5f + Vector3.up * 0.06f;
                wing[2] = center;
                wing[3] = center + span * 0.5f + Vector3.up * 0.06f;
                wing[4] = center + span + Vector3.up * flap;
                birds[i].SetPositions(wing);
            }
        }

        private void CreateSunShaft()
        {
            if (!dustMaterial) return;
            for (int i = 0; i < 2; i++)
            {
                var ray = Line("Faint late-afternoon shaft", dustMaterial, 2, 0.4f, new Color(1, 0.85f, 0.55f, 0.045f));
                ray.SetPosition(0, new Vector3(-3.5f + i * 0.6f, 5.2f, -5.3f));
                ray.SetPosition(1, new Vector3(0.8f + i * 0.6f, 0.5f, -9.4f));
            }
        }
    }
}
