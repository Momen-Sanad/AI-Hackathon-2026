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

        // A phone held upright: the free part is above the pad or the bar. The view is turned the same way, so that the
        // things are never smaller than they have to be, unless a building hides one of them from there. Then it is the
        // nearest of these views that shows the most: first turned, and then from higher up.
        private const float Pitch = 49, Yaw = 45, Steep = 63;
        private static readonly Quaternion[] Views = new[] { Pitch, Steep }
            .SelectMany(pitch => new[] { 0, 20, -20, 40, -40, 60, -60, 90, -90 }.Select(turn => Quaternion.Euler(pitch, Yaw + turn, 0))).ToArray();
        private const float Side = 0.04f;
        private const float Smallest = 5.9f;      // about the walking view there
        private const float Spare = 0.4f;         // metres around the outermost points
        private const float Distance = 32;        // as far back as the title's and the trailer's shots
        private const float Clearance = 12;       // between the camera and the ground at the lower edge, for what stands on it
        private const float UprightClose = 1.6f;

        private CinemachineCamera shot;
        // What was asked for last, so that it can be framed again when the phone is turned. Null once released.
        private List<Vector3> asked;
        // What must not be behind a building: the middles of the things in a lesson.
        private List<Vector3> watched = new();
        private Camera view;
        private bool isLesson;
        private float askedLeft, askedTop;
        /// <summary>The player's camera before the shot. The size is the one of a screen that is not upright.</summary>
        private (Vector3 position, Quaternion rotation, float size) before;
        private (Vector3 place, float size)? closedIn;
        private bool isUpright;
        private int shots;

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

        /// <summary>Frames again after the phone was turned. Call it after whatever places the speak pad.</summary>
        public void Watch() => Portrait.Layout(this, () =>
        {
            if (asked != null && (Portrait.IsOn || isUpright))
                Show();
        });

        /// <param name="left">Where the free part of the screen begins, from 0 to 1.</param>
        public void Frame(Camera view, Vector3 villager, float left)
        {
            // One thing for each meaning is enough: a scroll in the library does not have to be in the picture. In the
            // library, on the other hand, the market is too far away to click.
            var things = AIWorld.Instance.NearestThings(villager)
                .Where(thing => Vector3.Distance(thing.transform.position, villager) < FarAway).ToList();
            var places = things.SelectMany(thing => new[] { thing.transform.position, thing.MarkerPosition })
                .Append(villager).Append(villager + Vector3.up * BodyHeight);
            FramePlaces(view, places, left, things.Select(thing => thing.Middle).ToList());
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
            closedIn = (place, size);
            if (Portrait.IsOn)
                size *= UprightClose;
            int mine = shots;
            var from = transform.position;
            float wide = shot.Lens.OrthographicSize;
            Vector2 off = transform.InverseTransformPoint(place);
            var to = from + transform.right * off.x + transform.up * off.y;
            for (float t = 0; t < 1 && gameObject.activeSelf && mine == shots; t += Time.deltaTime / seconds)
            {
                float part = Mathf.SmoothStep(0, 1, t);
                transform.position = Vector3.Lerp(from, to, part);
                var lens = shot.Lens;
                lens.OrthographicSize = Mathf.Lerp(wide, size, part);
                shot.Lens = lens;
                yield return null;
            }
        }

        private void FramePlaces(Camera camera, IEnumerable<Vector3> points, float left, List<Vector3> things = null)
        {
            if (!camera.orthographic || !camera.TryGetComponent<CinemachineBrain>(out _))
                return;
            bool isShown = gameObject.activeSelf, lesson = things != null;
            // What is framed stays. Only an upright lesson looks again: a new thing may be outside the picture.
            if (isShown && !(lesson && Portrait.IsOn))
                return;
            if (!isShown)
            {
                closedIn = null;
                // Upright the player's picture is moved up a little, which a wide screen does not do.
                float lift = Portrait.IsOn && AIWorld.Instance.Bar ? 0.5f - AIWorld.Instance.Bar.PlayerHeight : 0;
                before = (camera.transform.position - camera.transform.up * (lift * 2 * camera.orthographicSize), camera.transform.rotation,
                    camera.orthographicSize / (Portrait.IsOn ? 1.4f : 1));
            }
            watched = things ?? new List<Vector3>();
            (view, asked, isLesson, askedLeft, askedTop) = (camera, points.ToList(), lesson, left, Top);
            if (!isShown || !asked.All(IsFree))
                Show();
        }

        private void Show()
        {
            shots++;
            isUpright = Portrait.IsOn;
            if (isUpright)
                ShowUpright();
            else
                ShowWide();
            // The phone was turned during a close look.
            if (closedIn is not { } close || !gameObject.activeSelf)
                return;
            Vector2 off = transform.InverseTransformPoint(close.place);
            transform.position += transform.right * off.x + transform.up * off.y;
            var lens = shot.Lens;
            lens.OrthographicSize = close.size * (isUpright ? UprightClose : 1);
            shot.Lens = lens;
        }

        /// <summary>The player's own view, moved and made wider when something is not in the free part.</summary>
        private void ShowWide()
        {
            var back = Quaternion.Inverse(before.rotation);
            var places = asked.Select(place => (Vector2)(back * (place - before.position))).ToList();
            var min = places.Aggregate(Vector2.Min);
            var max = places.Aggregate(Vector2.Max);

            // The free part, measured from the middle of the screen for a camera of size 1.
            float left = isLesson ? AIWorld.Instance.Pad.FreeFrom + 0.03f : askedLeft;
            var low = new Vector2((2 * left - 1) * view.aspect, 2 * Bottom - 1);
            var high = new Vector2((2 * Right - 1) * view.aspect, 2 * askedTop - 1);
            float size = before.size;
            if (min.x >= size * low.x && min.y >= size * low.y && max.x <= size * high.x && max.y <= size * high.y)
            {
                gameObject.SetActive(false);
                return;
            }

            size = Mathf.Max(size, (max.x - min.x) / (high.x - low.x), (max.y - min.y) / (high.y - low.y));
            var move = (min + max) / 2 - size * (low + high) / 2;
            Shoot(before.position + before.rotation * Vector3.right * move.x + before.rotation * Vector3.up * move.y,
                before.rotation, size);
        }

        /// <summary>The free part of an upright screen, from its middle for a camera of size 1.</summary>
        private (Vector2 low, Vector2 high) FreePart()
        {
            var world = AIWorld.Instance;
            float tall = Portrait.Room.y;
            float bottom = ((isLesson ? Portrait.PadTop : world.Bar ? world.Bar.Top : 0) + 8) / tall;
            float top = isLesson ? 1 - Portrait.LessonReserve / tall : Mathf.Min(askedTop, world.Story.RoomBelowTheGoal);
            return (new Vector2((2 * Side - 1) * view.aspect, 2 * bottom - 1),
                new Vector2((1 - 2 * Side) * view.aspect, 2 * top - 1));
        }

        private bool IsFree(Vector3 place)
        {
            var (low, high) = FreePart();
            Vector2 at = Quaternion.Inverse(transform.rotation) * (place - transform.position);
            float size = shot.Lens.OrthographicSize;
            return at.x >= size * low.x && at.y >= size * low.y && at.x <= size * high.x && at.y <= size * high.y;
        }

        private void ShowUpright()
        {
            // Everything is measured from the world's origin, so where the camera is now plays no part.
            // The order stays among equals, so without anything in the way it is the first view.
            var rotation = watched.Count == 0 ? Views[0] : Views.OrderBy(Hidden).First();
            float pitch = rotation.eulerAngles.x * Mathf.Deg2Rad;
            var back = Quaternion.Inverse(rotation);
            var places = asked.Select(place => back * place).ToList();
            var flat = places.Select(place => (Vector2)place).ToList();
            var min = flat.Aggregate(Vector2.Min) - Vector2.one * Spare;
            var max = flat.Aggregate(Vector2.Max) + Vector2.one * Spare;

            var (low, high) = FreePart();
            float size = Mathf.Max(Smallest, (max.x - min.x) / (high.x - low.x), (max.y - min.y) / (high.y - low.y));
            var move = (min + max) / 2 - size * (low + high) / 2;
            // The wider the picture, the farther back: or the ground at the lower edge is behind the camera.
            // In an orthographic view this does not change the picture.
            float ground = asked.Min(place => place.y);
            float lowest = (move.y - size) / Mathf.Tan(pitch) - ground / Mathf.Sin(pitch);
            float depth = Mathf.Min(places.Average(place => place.z) - Distance, lowest - Clearance);
            // And what is at the upper edge of a very wide picture is still drawn.
            float highest = (move.y + size) / Mathf.Tan(pitch) - ground / Mathf.Sin(pitch);
            Shoot(rotation * new Vector3(move.x, move.y, depth), rotation, size, highest - depth + Clearance);
        }

        /// <summary>How many of the watched things have something between them and a camera that is turned like this.</summary>
        private int Hidden(Quaternion rotation)
        {
            var toCamera = rotation * Vector3.back;
            // The first metre is the thing itself and what it stands in. People walk on, so they do not count.
            return watched.Count(place => Physics.RaycastAll(place + toCamera, toCamera, Distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Any(hit => !hit.collider.GetComponentInParent<UnityEngine.AI.NavMeshAgent>()));
        }

        private void Shoot(Vector3 position, Quaternion rotation, float size, float farthest = 0)
        {
            transform.SetPositionAndRotation(position, rotation);
            var lens = LensSettings.FromCamera(view);
            lens.OrthographicSize = size;
            lens.FarClipPlane = Mathf.Max(lens.FarClipPlane, farthest);
            shot.Lens = lens;
            gameObject.SetActive(true);
        }

        public void Release()
        {
            asked = null;
            closedIn = null;
            gameObject.SetActive(false);
        }
    }
}
