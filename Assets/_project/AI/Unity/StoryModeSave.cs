using System;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>Saving the story and going on with it. What a save holds is up to <see cref="StorySave"/>.</summary>
    internal sealed partial class StoryMode
    {
        /// <summary>The saved game that this one goes on with, until everything is in its place.</summary>
        private StorySave returning;
        /// <summary>A question that was open in the journal when the game was saved.</summary>
        private JournalQuestion openQuestion;

        /// <summary>Null in free play.</summary>
        internal SaveKeeper Keeper { get; private set; }
        /// <summary>True until a saved game is back.</summary>
        internal bool IsReturning => returning != null;
        /// <summary>The player has seen the last page.</summary>
        internal bool IsFinished { get; private set; }

        /// <summary>A villager or the player learned something from an answer.</summary>
        internal void Touch()
        {
            if (Keeper)
                Keeper.Touch();
        }

        private StoryParts Parts() => new()
        {
            Log = Log, Help = world.Help, Village = world.Village.Society, Recognizer = world.Recognizer,
            Teachers = world.Teachers, Days = days, Luck = random, Quests = Quests ? Quests.Book : null
        };

        internal (string state, string summary) Save()
        {
            var save = new StorySave
            {
                // Only a game of two is saved before the first chapter, for the guest who waits.
                Chapter = Now == Chapter.Title ? Chapter.Arrival : Now, Reached = MapScreen.Reached, Difficulty = world.Help.Difficulty,
                Answer = Official ? Official.Chosen : null, IsAnswerSkipped = Official && Official.IsSkipped,
                SkippedDays = skippedDays, IsFinished = IsFinished, Meetings = meetings, SeenSources = seenSources,
                Place = new Point(world.Player.position.x, world.Player.position.z),
                IsStaying = IsStaying, AtGathering = AtGathering,
                Sides = world.Sides ? world.Sides.Saved() : Array.Empty<SavedSide>()
            };
            world.Write(save);
            var parts = Parts();
            // An answer that was given stays on the screen for a moment.
            parts.Question = Screen.Asked ?? openQuestion;
            if (parts.Question is { True: { IsConfirmed: true } })
                parts.Question = null;
            return (CoopWorld.MarkStory(save.Write(parts), storyMark), save.Summary(parts));
        }

        /// <summary>Puts the saved game into the village. False when that is not possible: then a new story begins.</summary>
        private bool Return()
        {
            var save = returning;
            try
            {
                if (world.Tuning.Features.Difficulty)
                    world.SetDifficulty(save.Difficulty);
                // The villagers have to know of the later words before what they learned of them comes back.
                if (save.IsStaying)
                    world.OpenMoreSigns();
                world.Read(save);
                if (save.HasDays)
                    days = new StoryDays(world.Village.Society, Log);
                var parts = Parts();
                hasBegun = true;
                progress.Resume(save.Chapter);
                // Since chapter 5 the grain is late, also behind the card of a later chapter.
                // Setting it shows the day's strip, which the story brings in only when the grain is late.
                if (Now >= Chapter.EmptyBowl)
                    world.Village.RationsLate = !save.IsStaying && Now > Chapter.EmptyBowl;
                world.Village.Settle(() => save.Restore(parts));
                openQuestion = parts.Question;
                meetings = save.Meetings;
                seenSources = save.SeenSources;
                skippedDays = save.SkippedDays;
                IsFinished = save.IsFinished;
                IsStaying = save.IsStaying;
                AtGathering = save.AtGathering;
                if (world.Sides)
                    world.Sides.Restore(save.Sides);
                arrivedLate = days is { IsOver: true };
                if (save.Answer is { } answer && Official)
                    Official.Return(answer, save.IsAnswerSkipped, Log);
                if (save.Place is { } place)
                    MovePlayer(new Vector3((float)place.X, 0, (float)place.Y));
                // The strike is behind the player. What came right after it has to be made again.
                if (Now == Chapter.Stone && !IsStaying)
                {
                    if (!skippedDays)
                        Scribe?.Write(Log, world.Village.Society);
                    Lament();
                }
                returning = null;
                cannotFollow = false;
                return true;
            }
            catch (Exception exception)
            {
                ThothHost.Refuse(exception);
                cannotFollow = Coop.IsGuest;
                // Half of it may be in the village already, so the village is loaded again.
                Open(Opening.Title);
                return false;
            }
        }

        /// <summary>The question that was open, or the one that this day has still to bring.</summary>
        private void AskOnReturn()
        {
            var question = openQuestion ?? (!Coop.IsGuest && days.ShouldAsk ? days.Ask(random) : null);
            openQuestion = null;
            if (question != null)
                Screen.Ask(question);
        }
    }
}
