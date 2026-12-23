using UnityEngine;
using UnityEngine.UI;

/// <summary>Simulates golden sparks with a Unity ParticleSystem and draws them on the overlay canvas.</summary>
[RequireComponent(typeof(CanvasRenderer), typeof(ParticleSystem))]
public sealed class MainMenuParticles : MaskableGraphic
{
    private const int MaxParticles = 112;
    private const int SparkPoints = 8;
    private readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[MaxParticles];
    private readonly System.Random random = new System.Random();
    private ParticleSystem sparks;
    private bool hovered;
    private float emission;
    private float burstCooldown;

    protected override void Awake()
    {
        base.Awake();
        if (!Application.isPlaying) return;
        sparks = GetComponent<ParticleSystem>();
        sparks.Play();
        Emit(14, false);
    }

    public void SetHovered(bool value)
    {
        if (hovered == value) return;
        hovered = value;
        if (hovered && sparks && burstCooldown <= 0f)
        {
            Emit(24, true);
            burstCooldown = 0.45f;
        }
    }

    private void Update()
    {
        if (!sparks) return;
        float delta = Time.unscaledDeltaTime;
        burstCooldown = Mathf.Max(0f, burstCooldown - delta);
        emission += delta * (hovered ? 36f : 10f);
        int count = Mathf.FloorToInt(emission);
        emission -= count;
        Emit(count, hovered);
        SetVerticesDirty();
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    private void Emit(int count, bool bright)
    {
        count = Mathf.Min(count, MaxParticles - sparks.particleCount);
        for (int i = 0; i < count; i++)
        {
            float angle = Range(0f, Mathf.PI * 2f);
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 rim = new Vector2(direction.x * 154f, direction.y * 70f);
            Color gold = Color.Lerp(new Color(1f, 0.57f, 0.05f), new Color(1f, 0.93f, 0.4f), Range(0f, 1f));
            var particle = new ParticleSystem.EmitParams
            {
                position = rim + direction * Range(-5f, 12f),
                velocity = direction * Range(12f, bright ? 42f : 24f) + Vector2.up * Range(8f, 30f),
                startLifetime = Range(1.25f, bright ? 2.5f : 2.1f),
                startSize = Range(bright ? 4f : 2.8f, bright ? 9f : 6.5f),
                startColor = gold,
                randomSeed = (uint)random.Next(1, int.MaxValue)
            };
            sparks.Emit(particle, 1);
        }
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (!sparks) return;
        int count = sparks.GetParticles(particles);
        for (int index = 0; index < count; index++)
        {
            ParticleSystem.Particle particle = particles[index];
            float age = particle.startLifetime - particle.remainingLifetime;
            float fade = Mathf.Min(Mathf.Clamp01(age / 0.16f), Mathf.Clamp01(particle.remainingLifetime / 0.55f));
            float twinkle = 0.65f + 0.35f * Mathf.Sin(age * 9f + (particle.randomSeed % 100) * 0.12f);
            Color gold = particle.startColor;
            gold.a *= fade * twinkle;
            Vector2 center = rectTransform.rect.center + (Vector2)particle.position;
            float size = particle.GetCurrentSize(sparks);
            DrawSpark(mesh, center, size, gold);
        }
    }

    private static void DrawSpark(VertexHelper mesh, Vector2 center, float size, Color gold)
    {
        int halo = mesh.currentVertCount;
        Color transparent = gold;
        transparent.a = 0f;
        Color haloColor = gold;
        haloColor.a *= 0.8f;
        mesh.AddVert(center, haloColor, Vector2.zero);
        for (int point = 0; point < SparkPoints; point++)
        {
            float angle = point * Mathf.PI * 2f / SparkPoints;
            Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            mesh.AddVert(center + radial * size * 2f, transparent, Vector2.zero);
        }
        for (int point = 0; point < SparkPoints; point++)
            mesh.AddTriangle(halo, halo + 1 + point, halo + 1 + (point + 1) % SparkPoints);

        int star = mesh.currentVertCount;
        Color core = new Color(1f, 1f, 0.78f, gold.a);
        mesh.AddVert(center, core, Vector2.zero);
        for (int point = 0; point < SparkPoints; point++)
        {
            float angle = point * Mathf.PI * 2f / SparkPoints;
            float radius = point % 2 == 0 ? size : size * 0.24f;
            Vector2 radial = new Vector2(Mathf.Cos(angle) * 0.72f, Mathf.Sin(angle));
            mesh.AddVert(center + radial * radius, gold, Vector2.zero);
        }
        for (int point = 0; point < SparkPoints; point++)
            mesh.AddTriangle(star, star + 1 + point, star + 1 + (point + 1) % SparkPoints);
    }
}
