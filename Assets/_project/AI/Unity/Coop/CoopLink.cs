#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Thoth.AI.Game
{
    /// <summary>The way to the other player. On the website that is the page; a check puts a pretended friend here.</summary>
    internal interface ICoopLink
    {
        /// <summary>The host's game decides about the story; the guest follows it.</summary>
        bool IsHost { get; }
        /// <summary>The oldest waiting message, or an empty text when there is none.</summary>
        string Next();
        void Send(string text);
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    /// <summary>The page around the game: Plugins/ThothCoop.jslib.</summary>
    internal sealed class BrowserLink : ICoopLink
    {
        [DllImport("__Internal")] private static extern int ThothCoopIsThere();
        [DllImport("__Internal")] private static extern int ThothCoopIsHost();
        [DllImport("__Internal")] private static extern string ThothCoopNext();
        [DllImport("__Internal")] private static extern void ThothCoopSend(string text);

        public static bool IsThere => ThothCoopIsThere() != 0;
        public bool IsHost { get; } = ThothCoopIsHost() != 0;
        public string Next() => ThothCoopNext();
        public void Send(string text) => ThothCoopSend(text);
    }
#endif
}
