using System;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>Saves the story soon after something has changed, and never more often than every two seconds.</summary>
    internal sealed class SaveKeeper : MonoBehaviour
    {
        private const float Pause = 2;

        private AIWorld world;
        private StoryMode story;
        private bool hasChanged;
        private float savedAt = float.NegativeInfinity;
        private object seen;

        /// <summary>How often this game was saved, for the checks.</summary>
        internal int Saves { get; private set; }

        public static SaveKeeper Create(AIWorld world, StoryMode story)
        {
            var keeper = new GameObject("Save keeper").AddComponent<SaveKeeper>();
            keeper.transform.SetParent(story.transform, false);
            keeper.world = world;
            keeper.story = story;
            return keeper;
        }

        /// <summary>Somebody has learned something that <see cref="Look"/> does not see.</summary>
        internal void Touch() => hasChanged = true;

        /// <summary>Free play and the title have nothing to save, and must not touch the story that is there.</summary>
        private bool CanSave => ThothHost.Store != null && (story.IsRunning || story.IsStaying) && !story.IsReturning;

        // After everything else in this frame.
        private void LateUpdate()
        {
            if (!CanSave)
                return;
            var now = Look();
            hasChanged |= !now.Equals(seen);
            seen = now;
            if (hasChanged && Time.unscaledTime - savedAt >= Pause)
                SaveNow();
        }

        /// <summary>Everything that says that the story has moved on.</summary>
        private object Look() => (story.Now, story.Log.Events.Count, world.Village.Society.Day, story.Official ? story.Official.Chosen : null,
            story.IsFinished, story.IsStaying, story.AtGathering, story.Quests ? story.Quests.Book.Notes.Count : 0, story.Screen.Asked, (world.Help.Difficulty, world.Help.Level, DictionaryStorage.Changes));

        internal void SaveNow()
        {
            if (!CanSave)
                return;
            hasChanged = false;
            savedAt = Time.unscaledTime;
            try
            {
                var (state, summary) = story.Save();
                ThothHost.Store.Save(state, summary);
                Saves++;
            }
            catch (Exception exception)
            {
                // The game goes on. The next change tries again.
                Debug.LogError("The game was not saved: " + exception);
            }
        }
    }
}
