using UnityEngine;

namespace EgyptianVillage
{
    /// <summary>Small movements of a donkey that stands and waits: it looks round, nods and swishes its tail.</summary>
    public sealed class DonkeyIdle : MonoBehaviour
    {
        [SerializeField] private Transform head;
        [SerializeField] private Transform tail;
        [SerializeField, Range(0, 40)] private float lookAngle = 16;
        [SerializeField, Range(0, 40)] private float nodAngle = 9;
        [SerializeField, Range(0, 40)] private float tailAngle = 20;

        private Renderer body;
        private Quaternion headRest, tailRest;
        private float offset;

        private void Awake()
        {
            body = head ? head.GetComponent<Renderer>() : null;
            if (head) headRest = head.localRotation;
            if (tail) tailRest = tail.localRotation;
            // Two donkeys next to each other should not move together.
            offset = Mathf.Repeat(transform.position.x * 7.3f + transform.position.z * 3.1f, 100);
        }

        private void Update()
        {
            if (body && !body.isVisible)
                return;

            float time = Time.time + offset;
            float look = Mathf.PerlinNoise(time * 0.22f, offset) * 2 - 1;
            float graze = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.62f, 0.8f, Mathf.PerlinNoise(offset, time * 0.13f)));
            float nod = Mathf.Sin(time * 1.3f) * 0.25f + graze * 2.2f;
            if (head) head.localRotation = headRest * Quaternion.Euler(nod * nodAngle, look * lookAngle, 0);

            float swish = Mathf.Sin(time * 3.4f) * Mathf.PerlinNoise(time * 0.4f, offset + 9);
            if (tail) tail.localRotation = tailRest * Quaternion.Euler(0, 0, swish * tailAngle);
        }
    }
}
