using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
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
            // As after a projector or headphones: the output starts anew, and the music has to come back by itself.
            var music = AIWorld.Instance.Sound;
            music.Revive();
            yield return Wait(3);
            float place = music.Position;
            yield return Wait(1);
            Require(music.Power > 0.9f && music.Position != place, "the music comes back after the output started anew: " + music.State);
        }
    }
}
