using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The guest counts what they send as "did" and "ask", in one row for the whole page (Website/COOP.md). Everybody who
    /// sends one takes the number from here. A world that has not seen the newest one is old news.
    /// </summary>
    internal static class CoopNumber
    {
        /// <summary>After this the guest takes a world again, also when the host has forgotten the numbers.</summary>
        private const float LongestWait = 5;

        private static float sentAt;

        internal static int Last { get; private set; }

        /// <summary>The "n" of the next "did" or "ask".</summary>
        internal static int Next()
        {
            sentAt = Time.unscaledTime;
            return ++Last;
        }

        /// <summary>A line or a game was made anew: what was sent before may never be answered, so nothing waits for it.</summary>
        internal static void Forget() => sentAt = -LongestWait;

        /// <summary>True when a world with this "ack" was made before the host saw what was sent last.</summary>
        internal static bool IsOld(int ack) => ack < Last && Time.unscaledTime - sentAt < LongestWait;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Reset() => Last = 0;
    }
}
