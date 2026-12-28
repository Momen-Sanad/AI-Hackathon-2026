using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.IO;
using System.Linq;
#endif

namespace Thoth.AI.Game
{
    /// <summary>Where saved games are kept. The game itself does not know where that is.</summary>
    internal interface ISaveStore
    {
        /// <summary>The saved game, or an empty text for a new one.</summary>
        string Load();
        void Save(string state, string summary);
        /// <summary>The first picture of the game is there.</summary>
        void Ready();
        /// <summary>True when there is a page to go back to. Then the buttons Menu and Quit lead there.</summary>
        bool CanLeave { get; }
        void Leave();
    }

    /// <summary>
    /// The connection to whoever started the game. On the website that is the page, through window.ThothHost, and the page calls
    /// <see cref="SaveNow"/> by the name of this object. Without a page nothing is saved and the game is as it always was, unless
    /// it was started with -savestory: then it uses story.json in its own data folder.
    /// </summary>
    internal sealed class ThothHost : MonoBehaviour
    {
        internal const string Village = "EgyptianVillage";
        /// <summary>A scene that never comes must not hide the game for ever.</summary>
        private const float LongestWait = 40;

        /// <summary>Null when nothing is saved.</summary>
        internal static ISaveStore Store { get; private set; }
        /// <summary>The furthest chapter of this player. It belongs to the player and not to the browser.</summary>
        internal static Chapter Reached { get; set; } = Chapter.Arrival;
        internal static bool CanLeave => Store is { CanLeave: true };
        private static StorySave waiting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            Store = null;
            waiting = null;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (BrowserStore.IsThere)
                Use(new BrowserStore());
#else
            if (Environment.GetCommandLineArgs().Contains("-savestory"))
                Use(new FileStore(Path.Combine(Application.persistentDataPath, "story.json")));
#endif
        }

        /// <summary>Loads the game that is kept there. The village goes on with it as soon as it is loaded.</summary>
        internal static void Use(ISaveStore store)
        {
            Store = store;
            Reached = Chapter.Arrival;
            waiting = null;
            if (store == null)
                return;
            string state = store.Load();
            if (!string.IsNullOrEmpty(state))
                try
                {
                    waiting = StorySave.Parse(state);
                    Reached = waiting.Reached;
                }
                catch (Exception exception)
                {
                    Refuse(exception);
                }
            // The page finds it by this name.
            var host = GameObject.Find("ThothHost");
            if (!host)
                DontDestroyOnLoad(host = new GameObject("ThothHost"));
            if (host.TryGetComponent<ThothHost>(out var old))
                Destroy(old);
            host.AddComponent<ThothHost>();
        }

        /// <summary>The saved game that the story has to go on with, or null. Only the first one who asks gets it.</summary>
        internal static StorySave Take()
        {
            var save = waiting;
            waiting = null;
            return save;
        }

        /// <summary>A save that cannot be used never stops the game: a new story begins.</summary>
        internal static void Refuse(Exception exception)
        {
            waiting = null;
            Debug.LogWarning("The saved game cannot be read, so a new story begins: " + exception.Message);
        }

        private IEnumerator Start()
        {
            // A saved game goes on in the village. Nobody needs the start screen for that.
            if (waiting != null && SceneManager.GetActiveScene().name != Village)
                SceneManager.LoadScene(Village);
            for (float end = Time.realtimeSinceStartup + LongestWait; Time.realtimeSinceStartup < end
                && (waiting != null || AIWorld.Instance && AIWorld.Instance.Story.IsReturning);)
                yield return null;
            // The next frames draw it.
            for (int frame = 0; frame < 3; frame++)
                yield return null;
            Store?.Ready();
        }

        /// <summary>The page calls this, for example when it is about to be closed.</summary>
        public void SaveNow()
        {
            if (AIWorld.Instance && AIWorld.Instance.Story && AIWorld.Instance.Story.Keeper)
                AIWorld.Instance.Story.Keeper.SaveNow();
        }

        /// <summary>Saves and goes back to the page.</summary>
        internal static void Leave()
        {
            if (AIWorld.Instance && AIWorld.Instance.Story && AIWorld.Instance.Story.Keeper)
                AIWorld.Instance.Story.Keeper.SaveNow();
            Store.Leave();
        }

        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused)
                SaveNow();
        }

        private void OnApplicationQuit() => SaveNow();
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    /// <summary>The page around the game: Plugins/ThothHost.jslib.</summary>
    internal sealed class BrowserStore : ISaveStore
    {
        [DllImport("__Internal")] private static extern int ThothHostIsThere();
        [DllImport("__Internal")] private static extern string ThothHostLoadState();
        [DllImport("__Internal")] private static extern void ThothHostSave(string state, string summary);
        [DllImport("__Internal")] private static extern void ThothHostReady();
        [DllImport("__Internal")] private static extern void ThothHostLeave();

        public static bool IsThere => ThothHostIsThere() != 0;
        public string Load() => ThothHostLoadState();
        public void Save(string state, string summary) => ThothHostSave(state, summary);
        public void Ready() => ThothHostReady();
        public bool CanLeave => true;
        public void Leave() => ThothHostLeave();
    }
#else
    /// <summary>One file on this computer. Only with -savestory.</summary>
    internal sealed class FileStore : ISaveStore
    {
        private readonly string path;

        public FileStore(string path) => this.path = path;

        public string Load()
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path) : "";
            }
            catch (IOException exception)
            {
                Debug.LogWarning("The saved game cannot be opened: " + exception.Message);
                return "";
            }
        }

        public void Save(string state, string summary)
        {
            try
            {
                // First beside it, so that a crash in the middle leaves the old one.
                File.WriteAllText(path + ".new", state);
                File.Copy(path + ".new", path, true);
                File.Delete(path + ".new");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning("The game was not saved: " + exception.Message);
            }
        }

        public void Ready()
        {
        }

        public bool CanLeave => false;

        public void Leave()
        {
        }
    }
#endif
}
