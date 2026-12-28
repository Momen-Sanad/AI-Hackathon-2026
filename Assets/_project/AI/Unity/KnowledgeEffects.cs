using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Thoth.AI.Game
{
    /// <summary>Visualizes successful exchanges and dictionary discoveries without changing the learning model.</summary>
    internal sealed class KnowledgeEffects : MonoBehaviour
    {
        private AIWorld world;
        private Canvas notice;
        private Coroutine discoveryAnimation;
        private readonly Queue<(Concept concept, IReadOnlyList<IReadOnlyList<Point>> drawing, Transform source)> pendingDiscoveries = new();
        private static readonly Color BrightGold = new(1f, 0.78f, 0.24f);

        internal static KnowledgeEffects Create(AIWorld world)
        {
            var effects = new GameObject("Knowledge effects").AddComponent<KnowledgeEffects>();
            effects.transform.SetParent(world.transform, false);
            effects.world = world;
            return effects;
        }

        internal static ParticleSystem Motes(Transform parent, string name, Material material,
            float rate, float size, float lifetime, float alpha)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var particles = obj.AddComponent<ParticleSystem>();
            particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 32;
            main.startLifetime = lifetime;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.55f, size);
            main.startSpeed = 0.05f;
            main.startColor = new Color(BrightGold.r, BrightGold.g, BrightGold.b, alpha);
            var emission = particles.emission;
            emission.rateOverTime = rate;
            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.09f;
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] {new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1)},
                new[] {new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0, 1)});
            fade.color = gradient;
            var renderer = obj.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            return particles;
        }

        internal void Transfer(Transform teacher, Transform learner, IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            if (teacher && learner)
                StartCoroutine(Fly(teacher, learner, drawing));
        }

        private IEnumerator Fly(Transform teacher, Transform learner, IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            var canvas = UIKit.WorldCanvas("Shared glyph", transform, new Vector2(100, 100), 0.008f);
            ((RectTransform)canvas.transform).pivot = Vector2.one * 0.5f;
            var glyph = UIKit.Stretch(UIKit.Rect("Glyph", canvas.transform), 8).gameObject.AddComponent<HieroglyphRenderer>();
            glyph.color = BrightGold;
            glyph.raycastTarget = false;
            glyph.Show(HieroglyphRenderer.Centred(GlyphTemplateFile.FitToBox(drawing)), 8);
            var from = teacher.position + Vector3.up * 2.0f;
            var to = learner.position + Vector3.up * 2.0f;
            Vector3 offset = -world.View.transform.forward * (world.View.orthographic ? 3 : 0);
            ParticleSystem trail = null;
            if (world.LearningMaterial)
            {
                trail = Motes(transform, "Glyph trail", world.LearningMaterial, 22, 0.13f, 0.32f, 0.65f);
                trail.transform.position = from + offset;
                trail.Play();
            }
            const float duration = 0.82f;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                if (learner)
                    to = learner.position + Vector3.up * 2.0f;
                float t = Mathf.Clamp01(elapsed / duration);
                var at = Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(Mathf.PI * t) * 0.7f);
                UIKit.FaceCamera(canvas, world.View, at);
                if (trail)
                    trail.transform.position = at + offset;
                yield return null;
            }
            Destroy(canvas.gameObject);
            if (trail)
            {
                trail.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                Destroy(trail.gameObject, 0.5f);
            }
            if (learner)
                world.LearningEffect(learner);
        }

        internal void Discover(Concept concept, IReadOnlyList<IReadOnlyList<Point>> drawing, Transform source)
        {
            pendingDiscoveries.Enqueue((concept, drawing, source));
            if (discoveryAnimation == null)
                discoveryAnimation = StartCoroutine(ShowDiscoveries());
        }

        private IEnumerator ShowDiscoveries()
        {
            while (pendingDiscoveries.Count > 0)
            {
                var next = pendingDiscoveries.Dequeue();
                yield return FlyToBook(next.concept, next.drawing, next.source);
            }
            discoveryAnimation = null;
        }

        private IEnumerator FlyToBook(Concept concept, IReadOnlyList<IReadOnlyList<Point>> drawing, Transform source)
        {
            var book = FindFirstObjectByType<DictionaryController>(FindObjectsInactive.Include);
            notice = UIKit.Canvas("Dictionary discovery", transform, 50, false);
            var root = (RectTransform)notice.transform;
            var flying = UIKit.Rect("Discovered glyph", root);
            flying.sizeDelta = new Vector2(72, 72);
            var mark = UIKit.Stretch(UIKit.Rect("Sign", flying), 4).gameObject.AddComponent<HieroglyphRenderer>();
            mark.color = BrightGold;
            mark.raycastTarget = false;
            mark.Show(HieroglyphRenderer.Centred(GlyphTemplateFile.FitToBox(drawing)), 7);
            Vector2 fromScreen = source ? world.View.WorldToScreenPoint(source.position + Vector3.up * 2.2f)
                : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            fromScreen = new Vector2(Mathf.Clamp(fromScreen.x, 30, Screen.width - 30), Mathf.Clamp(fromScreen.y, 30, Screen.height - 30));
            const float duration = 0.85f;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                Vector2 target = book && book.IconRect ? RectTransformUtility.WorldToScreenPoint(null, book.IconRect.TransformPoint(book.IconRect.rect.center))
                    : new Vector2(Screen.width - 70, Screen.height - 70);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, fromScreen, null, out var from);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, target, null, out var to);
                float t = Mathf.Clamp01(elapsed / duration);
                flying.anchoredPosition = Vector2.Lerp(from, to, t) + Vector2.up * (Mathf.Sin(Mathf.PI * t) * 95);
                flying.localScale = Vector3.one * Mathf.Lerp(1.25f, 0.35f, t);
                yield return null;
            }
            Destroy(flying.gameObject);
            if (book)
                book.PulseDiscovery();
            world.PlayDiscoverySound();
            var toast = UIKit.Rect("New dictionary entry", root);
            toast.anchorMin = toast.anchorMax = toast.pivot = new Vector2(1, 1);
            toast.anchoredPosition = new Vector2(-24, -173);
            toast.sizeDelta = new Vector2(365, 116);
            if (Portrait.IsOn)
            {
                toast.anchoredPosition = new Vector2(-Portrait.Edge, -Portrait.ListTop);
                toast.sizeDelta = new Vector2(360, 116);
            }
            UIKit.Fill(toast, UIKit.Night);
            var icon = UIKit.Box("Glyph", toast, 12, 19, 82, 82).gameObject.AddComponent<HieroglyphRenderer>();
            icon.color = BrightGold;
            icon.raycastTarget = false;
            icon.Show(HieroglyphRenderer.Centred(GlyphTemplateFile.FitToBox(drawing)), 7);
            var heading = UIKit.Text(UIKit.Box("Meaning", toast, 104, 58, 248, 42), 27, BrightGold, TextAlignmentOptions.MidlineLeft);
            heading.text = concept.English;
            heading.fontStyle = FontStyles.Bold;
            var status = UIKit.Text(UIKit.Box("Confirmation", toast, 104, 19, 248, 38), 19, UIKit.Paper, TextAlignmentOptions.MidlineLeft);
            status.text = "Added to the dictionary";
            yield return new WaitForSecondsRealtime(3);
            Destroy(notice.gameObject);
            notice = null;
        }

        internal void Clear()
        {
            StopAllCoroutines();
            pendingDiscoveries.Clear();
            discoveryAnimation = null;
            notice = null;
            foreach (Transform child in transform)
                Destroy(child.gameObject);
        }
    }
}
