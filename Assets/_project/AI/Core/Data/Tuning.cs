using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>tuning.json: every number a designer may want to change.</summary>
    public sealed class Tuning
    {
        public RecognizerTuning Recognizer { get; }
        public RecorderTuning Recorder { get; }
        public LexiconTuning Lexicon { get; }
        public PragmaticsTuning Pragmatics { get; }
        public BrainTuning Brain { get; }
        public TransmissionTuning Transmission { get; }
        public SpeechTuning Speech { get; }
        public PresentationTuning Presentation { get; }
        public HandNoiseTuning HandNoise { get; }
        public SimulationTuning Simulation { get; }

        private Tuning(JsonValue json)
        {
            Recognizer = new RecognizerTuning(json["recognizer"]);
            Recorder = new RecorderTuning(json["recorder"]);
            Lexicon = new LexiconTuning(json["lexicon"]);
            Pragmatics = new PragmaticsTuning(json["pragmatics"]);
            Brain = new BrainTuning(json["brain"]);
            Transmission = new TransmissionTuning(json["transmission"]);
            Speech = new SpeechTuning(json["speech"]);
            Presentation = new PresentationTuning(json["presentation"]);
            HandNoise = new HandNoiseTuning(json["handNoise"]);
            Simulation = new SimulationTuning(json["simulation"]);
        }

        public static Tuning Parse(string json) => new Tuning(JsonValue.Parse(json, "tuning"));
    }

    public sealed class RecognizerTuning
    {
        public int SampleCount { get; }
        public double Epsilon { get; }
        public double DistanceScale { get; }
        public IReadOnlyList<double> RotationSearchDegrees { get; }
        public double NewGlyphThreshold { get; }
        public double ConfidentThreshold { get; }
        /// <summary>How many of the player's own drawings are kept for each sign. The oldest is dropped.</summary>
        public int MaxLearnedExamples { get; }

        internal RecognizerTuning(JsonValue json)
        {
            SampleCount = json["sampleCount"].AsInt();
            Epsilon = json["epsilon"].AsDouble();
            DistanceScale = json["distanceScale"].AsDouble();
            RotationSearchDegrees = json["rotationSearchDegrees"].Items.Select(item => item.AsDouble()).ToList();
            NewGlyphThreshold = json["newGlyphThreshold"].AsDouble();
            ConfidentThreshold = json["confidentThreshold"].AsDouble();
            MaxLearnedExamples = json["maxLearnedExamples"].AsInt();

            if (SampleCount < 2 || Epsilon < 0 || Epsilon > 1 || DistanceScale <= 0
                || RotationSearchDegrees.Count == 0 || MaxLearnedExamples < 0 || NewGlyphThreshold > ConfidentThreshold)
                throw new AIDataException("tuning.recognizer has a value out of range.");
        }
    }

    public sealed class RecorderTuning
    {
        /// <summary>Points closer than this, as a share of the paper's longer side, are skipped.</summary>
        public double MinPointDistance { get; }

        internal RecorderTuning(JsonValue json) => MinPointDistance = json["minPointDistance"].AsDouble();
    }

    public sealed class LexiconTuning
    {
        /// <summary>The Dirichlet prior α0: how open a villager stays to any meaning.</summary>
        public double Prior { get; }
        public double Teach { get; }
        public double Success { get; }
        public double Failure { get; }
        public double FailureSpread { get; }
        public double Social { get; }

        internal LexiconTuning(JsonValue json)
        {
            Prior = json["prior"].AsDouble();
            Teach = json["teach"].AsDouble();
            Success = json["success"].AsDouble();
            Failure = json["failure"].AsDouble();
            FailureSpread = json["failureSpread"].AsDouble();
            Social = json["social"].AsDouble();
            if (Prior <= 0 || Teach < 0 || Success < 0 || Failure < 0 || Failure > 1 || FailureSpread < 0 || Social < 0)
                throw new AIDataException("tuning.lexicon has a value out of range.");
        }
    }

    public sealed class PragmaticsTuning
    {
        /// <summary>How much likelier a meaning is when one of its objects is nearby.</summary>
        public double NearbyBoost { get; }
        /// <summary>The same, when the player points at the object.</summary>
        public double PointedBoost { get; }

        internal PragmaticsTuning(JsonValue json)
        {
            NearbyBoost = json["nearbyBoost"].AsDouble();
            PointedBoost = json["pointedBoost"].AsDouble();
            if (NearbyBoost < 1 || PointedBoost < 1)
                throw new AIDataException("tuning.pragmatics boosts must be at least 1.");
        }
    }

    public sealed class BrainTuning
    {
        public double ActThreshold { get; }
        public int MaxTries { get; }

        internal BrainTuning(JsonValue json)
        {
            ActThreshold = json["actThreshold"].AsDouble();
            MaxTries = json["maxTries"].AsInt();
            if (MaxTries < 1)
                throw new AIDataException("tuning.brain.maxTries must be at least 1.");
        }
    }

    /// <summary>How words spread between villagers.</summary>
    public sealed class TransmissionTuning
    {
        /// <summary>How sure a villager must be of a word before passing it on.</summary>
        public double KnowThreshold { get; }
        public double MutationProbability { get; }
        public int Seed { get; }
        public VariationTuning Variation { get; }

        internal TransmissionTuning(JsonValue json)
        {
            KnowThreshold = json["knowThreshold"].AsDouble();
            MutationProbability = json["mutationProbability"].AsDouble();
            Seed = json["seed"].AsInt();
            Variation = new VariationTuning(json["variation"]);
            if (MutationProbability < 0 || MutationProbability > 1)
                throw new AIDataException("tuning.transmission.mutationProbability must be from 0 to 1.");
        }
    }

    /// <summary>The largest changes a mutated sign can have. Stretch and bend are shares of the sign's size.</summary>
    public sealed class VariationTuning
    {
        public double MaxTurnDegrees { get; }
        public double MaxStretch { get; }
        public double MaxBend { get; }
        /// <summary>How finely the change grows from nothing to the largest.</summary>
        public int Steps { get; }

        internal VariationTuning(JsonValue json)
        {
            MaxTurnDegrees = json["maxTurnDegrees"].AsDouble();
            MaxStretch = json["maxStretch"].AsDouble();
            MaxBend = json["maxBend"].AsDouble();
            Steps = json["steps"].AsInt();
            if (Steps < 1)
                throw new AIDataException("tuning.transmission.variation.steps must be at least 1.");
        }
    }

    public sealed class SpeechTuning
    {
        /// <summary>Chooses between lines. The same seed always tells the same conversation.</summary>
        public int Seed { get; }
        public float BubbleSeconds { get; }

        internal SpeechTuning(JsonValue json)
        {
            Seed = json["seed"].AsInt();
            BubbleSeconds = (float)json["bubbleSeconds"].AsDouble();
        }
    }

    /// <summary>How the game shows what the core decided. Distances are in metres.</summary>
    public sealed class PresentationTuning
    {
        public float ThinkSeconds { get; }
        public float BarSeconds { get; }
        public int TopBeliefs { get; }
        public double AmberFrom { get; }
        public double GoldFrom { get; }
        public float NearbyRadius { get; }
        /// <summary>How close to a thing a click must pass to count as pointing at it.</summary>
        public float PointRadius { get; }
        public float TurnDegreesPerSecond { get; }
        public float WalkSpeed { get; }
        public float StopDistance { get; }
        /// <summary>How far apart two villagers stand when one teaches the other.</summary>
        public float MeetDistance { get; }
        /// <summary>How long a villager looks at a sign before learning it.</summary>
        public float LessonSeconds { get; }
        /// <summary>In metres per second, every second. Also used for slowing down.</summary>
        public float WalkAcceleration { get; }
        public float HeadTurnDegrees { get; }
        public float HeadTiltDegrees { get; }
        /// <summary>A villager looks at a player who comes this close.</summary>
        public float NoticeRadius { get; }

        internal PresentationTuning(JsonValue json)
        {
            ThinkSeconds = (float)json["thinkSeconds"].AsDouble();
            BarSeconds = (float)json["barSeconds"].AsDouble();
            TopBeliefs = json["topBeliefs"].AsInt();
            AmberFrom = json["amberFrom"].AsDouble();
            GoldFrom = json["goldFrom"].AsDouble();
            NearbyRadius = (float)json["nearbyRadius"].AsDouble();
            PointRadius = (float)json["pointRadius"].AsDouble();
            TurnDegreesPerSecond = (float)json["turnDegreesPerSecond"].AsDouble();
            WalkSpeed = (float)json["walkSpeed"].AsDouble();
            StopDistance = (float)json["stopDistance"].AsDouble();
            MeetDistance = (float)json["meetDistance"].AsDouble();
            LessonSeconds = (float)json["lessonSeconds"].AsDouble();
            WalkAcceleration = (float)json["walkAcceleration"].AsDouble();
            HeadTurnDegrees = (float)json["headTurnDegrees"].AsDouble();
            NoticeRadius = (float)json["noticeRadius"].AsDouble();
            HeadTiltDegrees = (float)json["headTiltDegrees"].AsDouble();
            if (BarSeconds <= 0 || TopBeliefs < 1 || TurnDegreesPerSecond <= 0 || WalkSpeed <= 0
                || WalkAcceleration <= 0)
                throw new AIDataException("tuning.presentation has a value out of range.");
        }
    }

    /// <summary>The simulated player behind the learning curve.</summary>
    public sealed class SimulationTuning
    {
        public int Games { get; }
        public int Interactions { get; }
        public double RightObjectChance { get; }
        /// <summary>The sign this player happens to use for each concept. Villagers never see this.</summary>
        public IReadOnlyDictionary<string, string> Signs { get; }

        internal SimulationTuning(JsonValue json)
        {
            Games = json["games"].AsInt();
            Interactions = json["interactions"].AsInt();
            RightObjectChance = json["rightObjectChance"].AsDouble();
            Signs = json["signs"].Members.ToDictionary(sign => sign.Key, sign => sign.Value.AsString());
        }
    }

    /// <summary>How sloppy the simulated hand is, for tests and the learning curve.</summary>
    public sealed class HandNoiseTuning
    {
        public double MaxRotationDegrees { get; }
        public double MinScale { get; }
        public double MaxScale { get; }
        public double MaxStretch { get; }
        public double Wobble { get; }

        internal HandNoiseTuning(JsonValue json)
        {
            MaxRotationDegrees = json["maxRotationDegrees"].AsDouble();
            MinScale = json["minScale"].AsDouble();
            MaxScale = json["maxScale"].AsDouble();
            MaxStretch = json["maxStretch"].AsDouble();
            Wobble = json["wobble"].AsDouble();
        }
    }
}
