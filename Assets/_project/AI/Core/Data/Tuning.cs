using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>tuning.json: every number a designer may want to change.</summary>
    public sealed class Tuning
    {
        public RecognizerTuning Recognizer { get; }
        public RecorderTuning Recorder { get; }
        public HandNoiseTuning HandNoise { get; }

        private Tuning(JsonValue json)
        {
            Recognizer = new RecognizerTuning(json["recognizer"]);
            Recorder = new RecorderTuning(json["recorder"]);
            HandNoise = new HandNoiseTuning(json["handNoise"]);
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

        internal RecognizerTuning(JsonValue json)
        {
            SampleCount = json["sampleCount"].AsInt();
            Epsilon = json["epsilon"].AsDouble();
            DistanceScale = json["distanceScale"].AsDouble();
            RotationSearchDegrees = json["rotationSearchDegrees"].Items.Select(item => item.AsDouble()).ToList();
            NewGlyphThreshold = json["newGlyphThreshold"].AsDouble();
            ConfidentThreshold = json["confidentThreshold"].AsDouble();

            if (SampleCount < 2 || Epsilon < 0 || Epsilon > 1 || DistanceScale <= 0
                || RotationSearchDegrees.Count == 0 || NewGlyphThreshold > ConfidentThreshold)
                throw new AIDataException("tuning.recognizer has a value out of range.");
        }
    }

    public sealed class RecorderTuning
    {
        /// <summary>Points closer than this, as a share of the paper's longer side, are skipped.</summary>
        public double MinPointDistance { get; }

        internal RecorderTuning(JsonValue json) => MinPointDistance = json["minPointDistance"].AsDouble();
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
