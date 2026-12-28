using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// A shortcut for the live demo of the learned places. It gives Meryt the lessons from places.json, as if the player
    /// had confirmed them before, and takes her and the player to the House of Life. The next time it takes them back to
    /// the well. A note on the screen always says that these lessons were loaded.
    /// </summary>
    internal sealed class PlaceDemo : MonoBehaviour
    {
        private const string Library = "house_of_life";

        private AIWorld world;
        private VillagerMind villager;
        private Vector3 well;
        private Vector3 before;
        private Canvas canvas;
        private TMP_Text note;
        private RectTransform noteBox;
        private bool loaded;

        internal bool IsInLibrary { get; private set; }
        internal string Note => canvas.gameObject.activeSelf ? note.text : "";

        public static PlaceDemo Create(AIWorld world)
        {
            var demo = new GameObject("Place demo").AddComponent<PlaceDemo>();
            demo.transform.SetParent(world.transform, false);
            demo.world = world;
            demo.canvas = UIKit.Canvas("Pre-trained note", demo.transform, 30, false);
            var box = demo.noteBox = UIKit.Box("Note", demo.canvas.transform, 85, 194, 620, 32);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0);
            UIKit.Fill(box, UIKit.Night);
            demo.note = UIKit.Text(UIKit.Stretch(UIKit.Rect("Text", box)), 17, UIKit.Amber, TextAlignmentOptions.Center);
            demo.canvas.gameObject.SetActive(false);
            return demo;
        }

        /// <summary>Upright it takes the place of the goal, which free play does not have, in two lines.</summary>
        private void LateUpdate()
        {
            bool up = Portrait.IsOn;
            noteBox.anchoredPosition = up
                ? new Vector2(0, Portrait.Room.y - (world.Pad.IsOpen ? Portrait.PadGoalTop : Portrait.GoalTop) - 60)
                : new Vector2(85, 194);
            noteBox.sizeDelta = up ? new Vector2(Portrait.PageWidth, 60) : new Vector2(620, 32);
            note.textWrappingMode = up ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        }

        internal bool IsPretrained(VillagerBrain brain) => loaded && villager && villager.Brain == brain;

        /// <summary>Loads the lessons the first time, and changes between the well and the House of Life.</summary>
        internal void Switch()
        {
            if (!villager)
                villager = world.Minds.FirstOrDefault(mind => mind.Brain.Profile.Id == world.Tuning.Guide.Villager);
            var library = world.Places.First(place => place.Id == Library);
            var middle = new Vector3((float)library.X, 0, (float)library.Z);
            if (!villager || !NavMesh.SamplePosition(middle, out var ground, 3, NavMesh.AllAreas))
                return;
            world.Pad.Close();
            world.Spreading.Cancel();
            if (!loaded)
            {
                well = villager.Home;
                before = world.Player ? world.Player.position : well + Vector3.back * 1.6f;
                foreach (var lesson in AIData.LoadPlaceLessons())
                    villager.Brain.Places.Confirm(lesson.Place, lesson.Concept, lesson.Times);
                loaded = true;
            }
            IsInLibrary = !IsInLibrary;
            Move(IsInLibrary ? ground.position : well, IsInLibrary ? ground.position + Vector3.back * 1.6f : before);
            int lessons = AIData.LoadPlaceLessons().Sum(lesson => lesson.Times);
            note.text = $"PRE-TRAINED: {villager.Brain.Profile.Name} already had {lessons} lessons about places (loaded with F10)";
            canvas.gameObject.SetActive(true);
        }

        internal void Restart()
        {
            if (IsInLibrary)
                Move(well, before);
            loaded = IsInLibrary = false;
            canvas.gameObject.SetActive(false);
        }

        private void Move(Vector3 home, Vector3 player)
        {
            villager.Home = home;
            villager.GetComponent<VillagerBody>().Warp(home);
            if (world.Player && world.Player.TryGetComponent<NavMeshAgent>(out var agent)
                && NavMesh.SamplePosition(player, out var ground, 2, NavMesh.AllAreas))
                agent.Warp(ground.position);
        }
    }
}
