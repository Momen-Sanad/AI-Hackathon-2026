using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using static Thoth.AI.Game.Editor.PlayModeCheck;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Every loop goes over its end and on. Unity -batchmode -executeMethod Thoth.AI.Game.Editor.SoundCheck.Run
    /// </summary>
    internal static class SoundCheck
    {
        public static void Run() => Begin("sound", VillageMenu.ScenePath);

        public static IEnumerator Check()
        {
            yield return Wait(1);
            var clips = Resources.LoadAll<AudioClip>("ThothAudio/music").OrderBy(clip => clip.name).ToList();
            Log($"{clips.Count} loops, {clips[0].loadType}, {clips[0].samples} samples, {clips[0].frequency} Hz, output {AudioSettings.outputSampleRate} Hz");
            var sources = new List<AudioSource>();
            AudioSource Source(AudioClip clip, bool filter)
            {
                var source = new GameObject(clip.name + (filter ? " filtered" : "")).AddComponent<AudioSource>();
                source.clip = clip;
                source.loop = true;
                source.volume = 0.01f;
                if (filter)
                    source.gameObject.AddComponent<AudioLowPassFilter>();
                sources.Add(source);
                return source;
            }
            for (int i = 0; i < clips.Count; i++)
            {
                var source = Source(clips[i], i % 2 == 1);
                source.Play();
                source.timeSamples = 44100 * (44 + i % 3);
            }
            var before = Source(clips[2], false);
            before.name = "place set before Play";
            before.timeSamples = 44100 * 45;
            before.Play();
            var plain = Source(clips[3], true);
            plain.name = "volume 0";
            plain.volume = 0;
            plain.Play();
            plain.timeSamples = 44100 * 45;
            for (int second = 0; second <= 16; second += 2)
            {
                Log($"{second,2} s: " + string.Join("  ", sources.Select(source => $"{(source.isPlaying ? "" : "STOPPED ")}{source.time:0.0}")));
                yield return Wait(2);
            }
            Require(sources.All(source => source.isPlaying), "every loop went on: " + string.Join(", ", sources.Where(source => !source.isPlaying).Select(source => source.name)));
            yield return NewOutput();
        }

        /// <summary>A projector or headphones are plugged in: every source stops, and the music and the village go on.</summary>
        private static IEnumerator NewOutput()
        {
            var music = AIWorld.Instance.Sound;
            var village = Object.FindFirstObjectByType<EgyptianVillage.VillageAtmosphere>().GetComponentsInChildren<AudioSource>().Where(source => source.loop).ToList();
            yield return Until(() => music.Power > 0.9f, 10, "the music plays");
            Require(village.Count > 0 && village.All(source => source.isPlaying), $"and {village.Count} sounds of the village");
            float place = music.Position, length = Resources.Load<AudioClip>("ThothAudio/music/" + music.Loop).length;
            float since = Time.unscaledTime;
            int before = music.Restarts;
            music.Reconnect();
            yield return Until(() => music.Restarts > before && music.Power > 0.9f, 5, "after a new output the music goes on");
            yield return Wait(0.5f);
            float expected = Mathf.Repeat(place + Time.unscaledTime - since, length), off = Mathf.Abs(expected - music.Position);
            Require(Mathf.Min(off, length - off) < 0.6f, $"at the place where it would be, {Mathf.Min(off, length - off):0.00} s off");
            Require(village.All(source => source.isPlaying), "and the wind and the birds go on, too");
            Require(music.Restarts == before + 1, "it was started again once");
        }
    }
}
