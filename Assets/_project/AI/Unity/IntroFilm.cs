using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The film between the title and the village. It only plays a finished file. Whatever goes wrong with it, the story
    /// goes on: then <see cref="WasShown"/> stays false and the story tells its beginning with text cards.
    /// </summary>
    internal sealed class IntroFilm : MonoBehaviour
    {
        internal enum Ending { None, Watched, Skipped, Failed }
        /// <summary>What a check wants to go wrong.</summary>
        internal enum Trial { None, Off, Missing, Broken }

        private const float Patience = 3, HintSeconds = 3, FadeOut = 1, OpenSeconds = 1.2f;
        private const float WebPreparePatience = 15, WebStallPatience = 10;

        internal static Trial Try;
        internal const string NoFilm = "file:///nowhere/no_film.mp4";
        internal const string WebFilmFile = "game_intro.mp4";
        /// <summary>True once the player has seen the film or has skipped it, also after Play again. A new title starts afresh.</summary>
        internal static bool WasShown { get; private set; }

        /// <summary>For the checks: as if the program had just started.</summary>
        internal static void Forget() => WasShown = false;

        private StoryMusic music;
        private VideoPlayer player;
        private AudioSource sound;
        private RenderTexture picture;
        private Canvas canvas;
        private Image black;
        private RawImage image;
        private GameObject hint;
        private float hintUntil;
        private bool isOver, web;

        public Ending End { get; private set; }
        public string Problem { get; private set; }
        /// <summary>From the click on Begin until the village is open.</summary>
        public bool IsRunning { get; private set; }
        public bool IsPlaying => IsRunning && player && player.isPlaying;
        public bool IsHintVisible => hint && hint.activeInHierarchy;
        public bool CoversAll => canvas && canvas.gameObject.activeInHierarchy && black.color.a > 0.99f;
        public double Position => player ? player.time : 0;
        public double Length => player ? player.clip ? player.clip.length : player.length : 0;
        public AudioSource Sound => sound;
        public Texture Picture => picture;

        /// <summary>Loads the film while the title is on the screen. Null when it is switched off.</summary>
        public static IntroFilm Create(AIWorld world, Transform parent, StoryScript script)
        {
            WasShown = false;
            if (!world.Tuning.Features.Film || Try == Trial.Off)
                return null;
            var film = new GameObject("Intro film").AddComponent<IntroFilm>();
            film.transform.SetParent(parent, false);
            film.Build(world, script);
            return film;
        }

        private void Build(AIWorld world, StoryScript script)
        {
            // Only the note "Sound off" may stand above it.
            canvas = UIKit.Canvas("Film", transform, 88, true);
            black = UIKit.Fill(UIKit.Stretch(UIKit.Rect("Black", canvas.transform)), Color.clear, true);
            var frame = UIKit.Stretch(UIKit.Rect("Picture", canvas.transform));
            image = frame.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.enabled = false;
            var shape = frame.gameObject.AddComponent<AspectRatioFitter>();
            shape.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            shape.aspectRatio = 16 / 9f;
            var box = StoryUI.FromTop("Skip hint", canvas.transform, 24, 360, 62);
            UIKit.Fill(box, UIKit.Night);
            // Upright, the website's button is at the top centre.
            box.Move(0, -92);
            TwoLanguages.Create(UIKit.Box("Text", box, 10, 4, 340, 54), 22, UIKit.Paper).Show(script.Text("filmSkip"));
            hint = box.gameObject;
            hint.SetActive(false);
            canvas.gameObject.SetActive(false);

            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Problem = "there is no graphics device";
                return;
            }
            web = Application.platform == RuntimePlatform.WebGLPlayer;
            var reel = Try == Trial.Missing || web ? null : AIData.LoadFilm();
            if (Try == Trial.Missing || (!web && (!reel || !reel.Clip)))
            {
                Problem = "the film is missing";
                return;
            }
            picture = new RenderTexture(1920, 1080, 0) { name = "Intro film" };
            picture.Create();
            Clear();
            image.texture = picture;
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0;
            sound.volume = world.Tuning.Sound.Enabled ? world.Tuning.Sound.Film : 0;
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.waitForFirstFrame = true;
            player.isLooping = false;
            player.skipOnDrop = true;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = picture;
            player.audioOutputMode = web ? VideoAudioOutputMode.Direct : VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            if (!web)
                player.SetTargetAudioSource(0, sound);
            player.errorReceived += (_, message) => Problem ??= message;
            player.loopPointReached += _ => isOver = true;
            if (Try == Trial.Broken)
            {
                player.source = VideoSource.Url;
                player.url = NoFilm;
            }
            else if (web)
            {
                player.source = VideoSource.Url;
                player.url = Application.streamingAssetsPath + "/" + WebFilmFile;
            }
            else
            {
                player.source = VideoSource.VideoClip;
                player.clip = reel.Clip;
            }
            player.Prepare();
        }

        private void Clear()
        {
            var before = RenderTexture.active;
            RenderTexture.active = picture;
            GL.Clear(false, true, Color.black);
            RenderTexture.active = before;
        }

        /// <summary>
        /// The title fades to black, the film runs, and the screen stays black. <see cref="Open"/> then shows the village.
        /// </summary>
        public IEnumerator Play(StoryMusic quiet)
        {
            IsRunning = true;
            music = quiet;
            music.Rests = true;
            canvas.gameObject.SetActive(true);
            for (float t = 0; t < FadeOut && End == Ending.None; t += Time.unscaledDeltaTime)
            {
                black.color = new Color(0, 0, 0, t / FadeOut);
                yield return null;
            }
            black.color = Color.black;
            float patience = web ? WebPreparePatience : Patience;
            for (float waited = FadeOut; Problem == null && End == Ending.None && !player.isPrepared; waited += Step)
            {
                if (waited > patience)
                    Problem = $"the film was not ready after {patience:0} seconds";
                yield return null;
            }
            if (Problem == null && End == Ending.None)
                yield return Run();
            if (End == Ending.None)
                End = Problem == null ? Ending.Watched : Ending.Failed;
            hint.SetActive(false);
            if (End == Ending.Failed)
                Debug.LogWarning("[Thoth AI] The intro film was left out, so the text cards tell the beginning: " + Problem);
            else
                WasShown = true;
            float loud = sound ? sound.volume : 0;
            for (float t = 0; image.enabled && t < 0.4f; t += Step)
            {
                image.color = Color.Lerp(Color.white, Color.black, t / 0.4f);
                SetFilmVolume(loud * (1 - t / 0.4f));
                yield return null;
            }
            image.enabled = false;
            if (player)
                player.Stop();
        }

        private IEnumerator Run()
        {
            SetFilmVolume(sound.volume);
            player.Play();
            double position = -1;
            float patience = web ? WebStallPatience : Patience;
            for (float still = 0; !isOver && Problem == null && End == Ending.None; still += Step)
            {
                // Web video does not guarantee accurate frame indices, but the playback clock advances.
                double current = web ? player.time : player.frame;
                if (current != position)
                {
                    position = current;
                    still = 0;
                }
                // The first frame is in the texture now, so nothing old can flash up.
                if (position > 0)
                    image.enabled = true;
                if (still > patience)
                    Problem = $"the film stood still at {player.time:0.0} s";
                yield return null;
            }
        }

        private void SetFilmVolume(float volume)
        {
            sound.volume = volume;
            if (!web || !player || !player.isPrepared || player.audioTrackCount == 0)
                return;
            player.SetDirectAudioMute(0, volume <= 0 || (music && music.IsMuted));
            if (player.canSetDirectAudioVolume)
                player.SetDirectAudioVolume(0, volume);
        }

        /// <summary>A frame that took very long, for example while the window was away, is not the film's fault.</summary>
        private static float Step => Mathf.Min(Time.unscaledDeltaTime, 0.2f);

        /// <summary>The village appears out of the black.</summary>
        public IEnumerator Open()
        {
            // The camera of the title has to hand over first.
            for (float t = 0; t < 0.5f; t += Step)
                yield return null;
            music.Rests = false;
            for (float t = 0; t < OpenSeconds; t += Step)
            {
                black.color = new Color(0, 0, 0, 1 - Mathf.SmoothStep(0, 1, t / OpenSeconds));
                yield return null;
            }
            canvas.gameObject.SetActive(false);
            IsRunning = false;
            Free();
        }

        public void Skip()
        {
            if (IsRunning && End == Ending.None)
                End = Ending.Skipped;
        }

        private void Update()
        {
            if (!IsRunning || End != Ending.None)
                return;
            if (web && sound)
                SetFilmVolume(sound.volume);
            if (Keyboard.current is { } keys && keys.escapeKey.wasPressedThisFrame)
            {
                Skip();
                return;
            }
            if (Mouse.current is { } mouse && mouse.leftButton.wasPressedThisFrame && black.color.a > 0.99f)
            {
                if (hint.activeSelf)
                {
                    Skip();
                    return;
                }
                hintUntil = Time.unscaledTime + HintSeconds;
            }
            hint.SetActive(Time.unscaledTime < hintUntil);
        }

        private void Free()
        {
            if (player)
                Destroy(player);
            if (!picture)
                return;
            image.texture = null;
            picture.Release();
            Destroy(picture);
        }

        private void OnDestroy()
        {
            if (music)
                music.Rests = false;
            Free();
        }
    }
}
