using System;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Normal or large letters, for the texts that a player has to read. Every text still stays inside its box: it grows as
    /// far as there is room. The choice is kept on this computer, but a check never changes it.
    /// </summary>
    internal static class TextSize
    {
        private const string Key = "ThothLargeText";
        private const float Large = 1.25f;
        private static bool? large;

        internal static event Action Changed;

        internal static bool IsLarge
        {
            get => large ??= !Application.isBatchMode && PlayerPrefs.GetInt(Key, 0) == 1;
            set
            {
                if (value == IsLarge)
                    return;
                large = value;
                if (!Application.isBatchMode)
                {
                    PlayerPrefs.SetInt(Key, value ? 1 : 0);
                    PlayerPrefs.Save();
                }
                Changed?.Invoke();
            }
        }

        internal static float Scale => IsLarge ? Large : 1;

        /// <summary>How much further down everything stands that comes under the goal.</summary>
        internal static float UnderGoal => IsLarge ? 14 : 0;
    }
}
