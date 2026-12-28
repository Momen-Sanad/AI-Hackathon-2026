using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EgyptianVillage;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The music and the sounds of the story. The music follows the chapter, and the trouble of the village makes it dull.
    /// All loops have the same length and beat, so a new one goes on at the place of the old one. A clip that is missing
    /// is left out, and nothing here ever holds the story up.
    /// </summary>
    internal sealed class StoryMusic : MonoBehaviour
    {
        private const string Folder = "ThothAudio/";
        /// <summary>The presenter's choice lasts when the story starts again.</summary>
        private static bool isMuted;

        private AIWorld world;
        private SoundTuning tuning;
        private AudioSource effects;
        private readonly AudioSource[] layers = new AudioSource[2];
        private readonly AudioLowPassFilter[] filters = new AudioLowPassFilter[2];
        private readonly CrossFade fade = new();
        private readonly Dictionary<string, float> lastCues = new();
        private readonly Dictionary<string, AudioClip> clips = new();
        private readonly Queue<string> waiting = new();
        private Coroutine queue;
        private VillageAtmosphere village;
        private GameObject note;
        private RectTransform noteBox;
        private float level, trouble, voice, life = 1, wind = 1;

        public bool IsOn => tuning is { Enabled: true };
        public bool IsMuted => isMuted;
        /// <summary>The loop that plays, or that comes in.</summary>
        public string Loop { get; private set; }
        /// <summary>How much of the music is heard, without the volume settings: 1 all the time.</summary>
        public float Power => (float)(Sounding(0) + Sounding(1));
        public string State => string.Join(" | ", Enumerable.Range(0, 2).Select(i => $"{(i == fade.Now ? "in" : "out")} {layers[i].clip?.name} {(layers[i].isPlaying ? "plays" : "stopped")} at {layers[i].time:0.0}, gain {fade.Gain(i):0.00}")) + $", frame {Time.unscaledDeltaTime:0.00} s";
        public float Cutoff => filters[fade.Now] ? filters[fade.Now].cutoffFrequency : tuning.OpenHertz;
        public float Position => layers[fade.Now].time;
        /// <summary>The seconds between the places of both layers. 0 when only one plays.</summary>
        public float Drift
        {
            get
            {
                if (!layers[0].isPlaying || !layers[1].isPlaying)
                    return 0;
                var clip = layers[0].clip;
                if (!clip || clip.length <= 0 || clip.frequency <= 0)
                    return 0;
                float apart = Application.platform == RuntimePlatform.WebGLPlayer
                    ? Mathf.Abs(layers[0].time - layers[1].time)
                    : Mathf.Abs(layers[0].timeSamples - layers[1].timeSamples) / (float)clip.frequency;
                return Mathf.Max(0, Mathf.Min(apart, clip.length - apart));
            }
        }
        /// <summary>Every loop and every effect that was played, for the check.</summary>
        public List<string> Loops { get; } = new();
        public List<string> Played { get; } = new();

        /// <summary>The endings may ask for another loop than their chapter has.</summary>
        internal string Instead { get; set; }
        /// <summary>The chapter that a trailer looks ahead to. Its music comes in already.</summary>
        internal Chapter? Ahead { get; set; }
        /// <summary>1 is the usual volume of the music. It sinks before the official speaks.</summary>
        internal float Hush { get; set; } = 1;
        private float hushed = 1;
        /// <summary>While the film plays, neither the music nor the village is heard. The loops go on without a sound.</summary>
        internal bool Rests { get; set; }
        /// <summary>1 when everything is heard, 0 when all of it rests.</summary>
        public float Calm { get; private set; } = 1;

        public static StoryMusic Create(AIWorld world)
        {
            var music = new GameObject("Story music").AddComponent<StoryMusic>();
            music.transform.SetParent(world.transform, false);
            music.world = world;
            music.tuning = world.Tuning.Sound;
            music.Build();
            return music;
        }

        private void Build()
        {
            effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            effects.spatialBlend = 0;
            for (int i = 0; i < 2; i++)
            {
                var layer = new GameObject("Layer " + (i + 1));
                layer.transform.SetParent(transform, false);
                layers[i] = layer.AddComponent<AudioSource>();
                layers[i].playOnAwake = false;
                layers[i].loop = true;
                layers[i].spatialBlend = 0;
                layers[i].volume = 0;
                if (Application.platform != RuntimePlatform.WebGLPlayer)
                {
                    filters[i] = layer.AddComponent<AudioLowPassFilter>();
                    filters[i].cutoffFrequency = tuning.OpenHertz;
                }
            }
            level = 1;
            var canvas = UIKit.Canvas("Sound off", transform, 90, false);
            var box = UIKit.Box("Note", canvas.transform, -14, 14, 170, 44);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(1, 0);
            UIKit.Fill(box, UIKit.Night);
            var text = TwoLanguages.Create(UIKit.Box("Text", box, 6, 2, 158, 40), 16, UIKit.Amber);
            text.Show(AIData.LoadStory().Text("soundOff"));
            note = box.gameObject;
            noteBox = box;
            Mute(isMuted);
        }

        private void Start() => village = FindFirstObjectByType<VillageAtmosphere>();

        internal void Mute(bool on)
        {
            isMuted = on;
            AudioListener.volume = on ? 0 : 1;
            note.SetActive(on);
        }

        private double Sounding(int layer) => layers[layer].isPlaying ? fade.Gain(layer) * fade.Gain(layer) : 0;

        private AudioClip Clip(string name)
        {
            if (!clips.TryGetValue(name, out var clip))
                clips[name] = clip = Resources.Load<AudioClip>(Folder + name);
            return clip;
        }

        /// <summary>Plays an effect. False when the sound is off or its clip is missing, so the older sound can take its place.</summary>
        internal bool Cue(string name)
        {
            if (!IsOn || Clip("effects/" + name) is not { } clip || !clip)
                return false;
            if (lastCues.TryGetValue(name, out float last) && Time.unscaledTime - last < tuning.RepeatSeconds)
                return true;
            lastCues[name] = Time.unscaledTime;
            Played.Add(name);
            effects.PlayOneShot(clip, tuning.Effects);
            return true;
        }

        /// <summary>One after the other, for things that happen at the same moment.</summary>
        internal void CueInTurn(string name)
        {
            waiting.Enqueue(name);
            queue ??= StartCoroutine(PlayWaiting());
        }

        private IEnumerator PlayWaiting()
        {
            while (waiting.Count > 0)
            {
                Cue(waiting.Dequeue());
                yield return new WaitForSecondsRealtime(Mathf.Max(0.6f, tuning.RepeatSeconds));
            }
            queue = null;
        }

        private void Play(string name)
        {
            if (name == Loop)
                return;
            var clip = Clip("music/" + name);
            if (clip && clip.loadState == AudioDataLoadState.Loading)
                return;
            if (clip && Application.platform != RuntimePlatform.WebGLPlayer
                && clip.loadState == AudioDataLoadState.Unloaded && clip.LoadAudioData()
                && clip.loadState == AudioDataLoadState.Loading)
                return;
            Loop = name;
            Loops.Add(name);
            if (!clip || clip.loadState == AudioDataLoadState.Failed)
                return;
            int next = fade.Change();
            var old = layers[1 - next];
            layers[next].Stop();
            layers[next].clip = clip;
            layers[next].Play();
            if (old.isPlaying)
                Seek(layers[next], old.timeSamples, old.time);
            else
                fade.Step(1);
        }

        /// <summary>Browser audio can decode at a different sampling rate or expose no samples yet.</summary>
        private static void Seek(AudioSource source, long samples, float seconds)
        {
            var clip = source.clip;
            if (!clip)
                return;
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                if (clip.length > 0 && float.IsFinite(seconds))
                    source.time = Mathf.Repeat(seconds, clip.length);
            }
            else if (clip.samples > 0)
                source.timeSamples = (int)(samples % clip.samples);
        }

        /// <summary>
        /// Windows stops every source when the output changes, for example when headphones or a projector are plugged in.
        /// The music then goes on at the place where it would be. When that does not help, the whole output is dead, and
        /// only a new one brings the sound back.
        /// </summary>
        private void KeepPlaying()
        {
            var layer = layers[fade.Now];
            if (layer.isPlaying)
            {
                place = layer.timeSamples;
                placeSeconds = layer.time;
                heardAt = Time.unscaledTime;
                // A dead output can seem to play for a moment.
                if (Time.unscaledTime >= retryAt)
                    tries = 0;
                return;
            }
            // A new output can leave a clip without its data.
            if (layer.clip && layer.clip.loadState == AudioDataLoadState.Unloaded)
                layer.clip.LoadAudioData();
            if (!layer.clip || layer.clip.loadState != AudioDataLoadState.Loaded || Time.unscaledTime < retryAt)
                return;
            Debug.Log($"[Thoth AI] The music had stopped: {layer.clip.name}, {layer.clip.loadState}, at {placeSeconds:0.0} s, sound clock {AudioSettings.dspTime:0.00}. It goes on.");
            if (++tries % TriesBeforeReset == 0)
                Reconnect();
            retryAt = Time.unscaledTime + 1;
            Restarts++;
            layer.Play();
            float elapsed = Time.unscaledTime - heardAt;
            Seek(layer, place + (long)(elapsed * layer.clip.frequency), placeSeconds + elapsed);
            // What stopped the music has stopped the wind and the birds, too.
            if (village)
                foreach (var source in village.GetComponentsInChildren<AudioSource>())
                    if (source.loop && !source.isPlaying)
                        source.Play();
        }

        /// <summary>Opens the sound output again, with the settings it had. Every source stops, and the rescue starts them again.</summary>
        internal void Reconnect()
        {
            bool isOpen = AudioSettings.Reset(AudioSettings.GetConfiguration());
            Debug.Log($"[Thoth AI] The sound output was opened again: {isOpen}");
            AudioListener.volume = isMuted ? 0 : 1;
        }

        private const int TriesBeforeReset = 3;
        private int place, tries;
        private float placeSeconds, heardAt, retryAt;
        /// <summary>How often the music had to be started again.</summary>
        public int Restarts { get; private set; }

        /// <summary>Upright it stands under the page's button at the top, between the day and the dictionary.</summary>
        private void LateUpdate()
        {
            bool up = Portrait.IsOn;
            noteBox.anchorMin = noteBox.anchorMax = noteBox.pivot = up ? new Vector2(0.5f, 1) : new Vector2(1, 0);
            noteBox.anchoredPosition = up ? new Vector2(74, -88) : new Vector2(-14, 14);
            // The goal takes this place while the pad is open.
            if (isMuted)
                note.SetActive(!(up && world.Pad && world.Pad.IsOpen));
        }

        private void Update()
        {
            if (Keyboard.current is { } keys && keys.mKey.wasPressedThisFrame && !IsTyping())
                Mute(!isMuted);
            float passed = Time.unscaledDeltaTime;
            Calm = Mathf.MoveTowards(Calm, Rests ? 0 : 1, passed);
            hushed = Mathf.MoveTowards(hushed, Hush, 0.7f * passed);
            if (!IsOn)
            {
                if (village)
                    village.SetBalance(Calm, Calm);
                return;
            }
            var story = world.Story;
            var society = world.Village.Society;
            if (society == null)
                return;
            bool free = !story.IsRunning && !story.CoversGame, strike = society.IsStrike;
            Play(free ? StoryScore.FreePlay : Instead ?? StoryScore.LoopFor(Ahead ?? story.Now, strike));

            KeepPlaying();
            fade.Step(passed / tuning.FadeSeconds);
            bool talking = world.Pad.IsOpen || story.Screen && story.Screen.IsCardVisible;
            float goal = (free || Instead != null ? tuning.Quiet : 1) * (talking ? tuning.Ducked : 1);
            level = Mathf.MoveTowards(level, goal, passed * 1.2f);
            // The same trouble that darkens the sun, a little smoother.
            trouble = Mathf.MoveTowards(trouble, free ? 0 : story.Trouble, passed * 0.2f);
            voice = Mathf.MoveTowards(voice, !free && StoryScore.IsMuffled(story.Now, strike) ? 0 : 1, passed / tuning.VoiceSeconds);
            float cutoff = (float)StoryScore.Cutoff(trouble * (1 - voice), tuning.OpenHertz, tuning.DullHertz);
            for (int i = 0; i < 2; i++)
            {
                layers[i].volume = tuning.Music * level * Calm * hushed * (float)fade.Gain(i);
                if (filters[i])
                    filters[i].cutoffFrequency = cutoff;
                if (layers[i].isPlaying && i != fade.Now && fade.Gain(i) < 0.001)
                    layers[i].Stop();
            }
            // The story's own way from a loud market to a quiet village. It moves slowly, so that no day jumps.
            float lively = !free && story.Rising ? (float)story.Rising.Mood.Life : 1, windy = !free && story.Rising ? (float)story.Rising.Mood.Wind : 1;
            life = Mathf.MoveTowards(life, lively, passed * 0.5f);
            wind = Mathf.MoveTowards(wind, windy, passed * 0.5f);
            if (village)
                village.SetBalance(Calm * life * Mathf.Lerp(1, tuning.Birds, trouble), Calm * wind * Mathf.Lerp(1, tuning.Wind, trouble));
        }

        private static bool IsTyping() => EventSystem.current && EventSystem.current.currentSelectedGameObject is { } chosen
            && chosen && chosen.TryGetComponent<TMP_InputField>(out var field) && field.isFocused;
    }
}
