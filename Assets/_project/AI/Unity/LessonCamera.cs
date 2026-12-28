using System.Linq;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The player answers by clicking a thing, so during a lesson all the things must be on the screen and not behind
    /// the pad. When they are not, a second Cinemachine camera takes over for a while. The team's camera stays as it is.
    /// </summary>
    internal sealed class LessonCamera : MonoBehaviour
    {
        // The free part of the screen, between the pad and the team's HUD.
        private const float Right = 0.9f;
        private const float Bottom = 0.16f;
        /// <summary>The upper end of the free part. The story's goal and the day strip need more room there.</summary>
        internal float Top { get; set; } = 0.86f;
        private const float BodyHeight = 1.8f;
        /// <summary>A thing farther from the teacher than this is no part of the lesson: it stays outside the picture.</summary>
        internal const float FarAway = 16;

        private CinemachineCamera shot;

        public static LessonCamera Create(Transform parent)
        {
            var holder = new GameObject("Lesson camera");
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            var camera = holder.AddComponent<LessonCamera>();
            camera.shot = holder.AddComponent<CinemachineCamera>();
            camera.shot.Priority = 100;
            return camera;
        }

        /// <param name="left">Where the free part of the screen begins, from 0 to 1.</param>
        public void Frame(Camera view, Vector3 villager, float left)
        {
            // One thing for each meaning is enough: a scroll in the library does not have to be in the picture. In the
            // library, on the other hand, the market is too far away to click.
            var places = AIWorld.Instance.NearestThings(villager)
                .Where(thing => Vector3.Distance(thing.transform.position, villager) < FarAway).SelectMany(thing => new[] { thing.transform.position, thing.MarkerPosition })
                .Append(villager).Append(villager + Vector3.up * BodyHeight);
            FramePlaces(view, places, left);
        }

        public void FrameMeeting(Camera view, Vector3 teacher, Vector3 learner) => FramePlaces(view,
            new[] { teacher, teacher + Vector3.up * 3.7f, learner, learner + Vector3.up * 3.7f }, 0.10f);

        public void FramePeople(Camera view, IEnumerable<Vector3> people) => FramePlaces(view,
            people.SelectMany(place => new[] { place, place + Vector3.up * 3 }), 0.06f);

        /// <summary>From a wide picture to a close one of a place, which ends up in the middle of the screen.</summary>
        public System.Collections.IEnumerator CloseIn(Vector3 place, float size, float seconds)
        {
            if (!gameObject.activeSelf)
                yield break;
            var from = transform.position;
            float wide = shot.Lens.OrthographicSize;
            Vector2 off = transform.InverseTransformPoint(place);
            var to = from + transform.right * off.x + transform.up * off.y;
            for (float t = 0; t < 1 && gameObject.activeSelf; t += Time.deltaTime / seconds)
            {
                float part = Mathf.SmoothStep(0, 1, t);
                transform.position = Vector3.Lerp(from, to, part);
                var lens = shot.Lens;
                lens.OrthographicSize = Mathf.Lerp(wide, size, part);
                shot.Lens = lens;
                yield return null;
            }
        }

        private void FramePlaces(Camera view, IEnumerable<Vector3> points, float left)
        {
            if (gameObject.activeSelf || !view.orthographic || !view.TryGetComponent<CinemachineBrain>(out _))
                return;
            var eye = view.transform;
            var places = points.Select(place => (Vector2)eye.InverseTransformPoint(place)).ToList();
            var min = places.Aggregate(Vector2.Min);
            var max = places.Aggregate(Vector2.Max);

            // The free part, measured from the middle of the screen for a camera of size 1.
            var low = new Vector2((2 * left - 1) * view.aspect, 2 * Bottom - 1);
            var high = new Vector2((2 * Right - 1) * view.aspect, 2 * Top - 1);
            float size = view.orthographicSize;
            if (min.x >= size * low.x && min.y >= size * low.y && max.x <= size * high.x && max.y <= size * high.y)
                return;

            size = Mathf.Max(size, (max.x - min.x) / (high.x - low.x), (max.y - min.y) / (high.y - low.y));
            var move = (min + max) / 2 - size * (low + high) / 2;
            transform.SetPositionAndRotation(eye.position + eye.right * move.x + eye.up * move.y, eye.rotation);
            var lens = LensSettings.FromCamera(view);
            lens.OrthographicSize = size;
            shot.Lens = lens;
            gameObject.SetActive(true);
        }

        public void Release() => gameObject.SetActive(false);
    }
}
