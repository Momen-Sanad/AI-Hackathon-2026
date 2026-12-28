using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Lets our own small language model write the record of the game while the story goes on. All of it runs on other threads,
    /// so no frame waits for it. A browser has no other threads, so there it writes one line in each frame. Without a model the
    /// templates write the record.
    /// </summary>
    internal sealed class ScribeDesk
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        private const bool HasThreads = false;
#else
        private const bool HasThreads = true;
#endif
        private readonly ScribeWriter writer = new(AIData.LoadScribe(), HasThreads);
        private readonly CancellationTokenSource stop = new();
        private ScribeRequest request;
        private Task<ScribeRecord> writing;

        /// <summary>True from the end of the strike, unless the presenter skipped a part of it.</summary>
        public bool HasRecord => request != null;
        /// <summary>True when the scribe has finished.</summary>
        public bool IsReady => writing is { IsCompleted: true };
        /// <summary>True when there is a model, but its record came too late.</summary>
        public bool WasLate => !IsReady || writing.Status == TaskStatus.RanToCompletion && writing.Result.Problem?.Contains("Timeout") == true;
        /// <summary>True when the model answered the warm-up. Null until it is over.</summary>
        public bool? HasModel { get; private set; }
        public double WarmSeconds { get; private set; }

        /// <summary>Says early whether there is a model.</summary>
        public async void WarmUp()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            bool answered = await (HasThreads ? Task.Run(() => writer.WarmUp(stop.Token)) : writer.WarmUp(stop.Token));
            if (stop.IsCancellationRequested)
                return;
            HasModel = answered;
            WarmSeconds = clock.Elapsed.TotalSeconds;
            Debug.Log(answered ? $"[Thoth AI] The scribe's model is ready after {clock.Elapsed.TotalSeconds:0.0} s."
                : "[Thoth AI] There is no scribe's model on this computer, so the templates will write the record.");
        }

        /// <summary>The strike is complete, so the scribe can begin.</summary>
        public void Write(StoryLog log, VillageSociety village)
        {
            request = StoryScribe.Ask(log, village.Agents.ToDictionary(agent => agent.Id, agent => agent.Name));
            if (request != null)
                writing = HasThreads ? Task.Run(() => writer.Write(request, stop.Token)) : writer.Write(request, stop.Token);
        }

        /// <summary>The scribe's record, or the templates when it isn't ready. Never waits.</summary>
        public ScribeRecord Record()
        {
            if (IsReady && writing.Status == TaskStatus.RanToCompletion)
                return writing.Result;
            if (IsReady)
                Debug.LogWarning("[Thoth AI] The scribe failed: " + writing.Exception?.GetBaseException().Message);
            return new ScribeRecord(ScribeFallback.Write(request).Lines, null, 0, IsReady ? "the scribe failed" : "the model was not ready yet");
        }

        public void Close()
        {
            stop.Cancel();
        }
    }
}
