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
        public PlaceTuning Places { get; }
        public BrainTuning Brain { get; }
        public TransmissionTuning Transmission { get; }
        public TeachingTuning Teaching { get; }
        public SpeechTuning Speech { get; }
        public GuideTuning Guide { get; }
        public PresentationTuning Presentation { get; }
        public HandNoiseTuning HandNoise { get; }
        public SimulationTuning Simulation { get; }
        public SocietyTuning Society { get; }
        public PapyrusTuning Papyrus { get; }
        public SharedLanguageTuning SharedLanguage { get; }
        public SoundTuning Sound { get; }
        public FeatureTuning Features { get; }
        public DifficultyTuning Difficulty { get; }

        private Tuning(JsonValue json)
        {
            Recognizer = new RecognizerTuning(json["recognizer"]);
            Recorder = new RecorderTuning(json["recorder"]);
            Lexicon = new LexiconTuning(json["lexicon"]);
            Pragmatics = new PragmaticsTuning(json["pragmatics"]);
            Places = new PlaceTuning(json["places"]);
            Brain = new BrainTuning(json["brain"]);
            Transmission = new TransmissionTuning(json["transmission"]);
            Teaching = new TeachingTuning(json["teaching"]);
            Speech = new SpeechTuning(json["speech"]);
            Guide = new GuideTuning(json["guide"]);
            Presentation = new PresentationTuning(json["presentation"]);
            HandNoise = new HandNoiseTuning(json["handNoise"]);
            Simulation = new SimulationTuning(json["simulation"]);
            Society = new SocietyTuning(json["society"]);
            Papyrus = new PapyrusTuning(json["papyrus"]);
            SharedLanguage = new SharedLanguageTuning(json["sharedLanguage"]);
            Sound = new SoundTuning(json["sound"]);
            Features = new FeatureTuning(json["features"]);
            Difficulty = new DifficultyTuning(json.Find("difficulty"), this);
        }

        public static Tuning Parse(string json) => new Tuning(JsonValue.Parse(json, "tuning"));

        /// <summary>
        /// Puts the numbers of a difficulty in place. Everybody who holds this tuning follows from their next decision on;
        /// what already happened stays as it is. Normal and Adaptive are the numbers of the file.
        /// </summary>
        public void Apply(Difficulty difficulty)
        {
            var preset = Difficulty[difficulty];
            Brain.ActThreshold = preset.ActThreshold;
            Transmission.MutationProbability = preset.MutationProbability;
            Society.HungerPerDay = preset.HungerPerDay;
        }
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

    public sealed class PlaceTuning
    {
        /// <summary>The Dirichlet prior of the place model. The higher, the more lessons a habit of a place takes.</summary>
        public double Prior { get; }

        internal PlaceTuning(JsonValue json)
        {
            Prior = json["prior"].AsDouble();
            if (Prior <= 0)
                throw new AIDataException("tuning.places.prior must be above 0.");
        }
    }

    public sealed class BrainTuning
    {
        public double ActThreshold { get; internal set; }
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
        public double MutationProbability { get; internal set; }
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

    /// <summary>How villagers teach the player.</summary>
    public sealed class TeachingTuning
    {
        /// <summary>A villager only teaches words they know at least this well.</summary>
        public double KnowThreshold { get; }
        /// <summary>The player has learned a word when a villager believes it this strongly.</summary>
        public double LearnedThreshold { get; }
        /// <summary>How much things in view matter next to what the player still has to learn.</summary>
        public double ContextWeight { get; }
        /// <summary>What every stroke of a sign costs, in units of ln P.</summary>
        public double StrokeCost { get; }
        /// <summary>What a line as long as the sign is wide costs.</summary>
        public double InkCost { get; }
        /// <summary>Answers the player may give before they are told.</summary>
        public int MaxTries { get; }
        public double Exploration { get; }
        public int Seed { get; }

        internal TeachingTuning(JsonValue json)
        {
            KnowThreshold = json["knowThreshold"].AsDouble();
            LearnedThreshold = json["learnedThreshold"].AsDouble();
            ContextWeight = json["contextWeight"].AsDouble();
            StrokeCost = json["strokeCost"].AsDouble();
            InkCost = json["inkCost"].AsDouble();
            MaxTries = json["maxTries"].AsInt();
            Exploration = json["exploration"].AsDouble();
            Seed = json["seed"].AsInt();
            if (KnowThreshold <= 0 || KnowThreshold > 1 || LearnedThreshold <= 0 || LearnedThreshold > 1
                || ContextWeight < 0 || StrokeCost < 0 || InkCost < 0 || MaxTries < 1 || Exploration < 0)
                throw new AIDataException("tuning.teaching has a value out of range.");
        }
    }

    public sealed class SpeechTuning
    {
        /// <summary>Chooses between lines. The same seed always tells the same conversation.</summary>
        public int Seed { get; }
        public float BubbleSeconds { get; }
        /// <summary>How long a message in hieroglyphs stays. Reading signs takes more time.</summary>
        public float GlyphSeconds { get; }

        internal SpeechTuning(JsonValue json)
        {
            Seed = json["seed"].AsInt();
            BubbleSeconds = (float)json["bubbleSeconds"].AsDouble();
            GlyphSeconds = (float)json["glyphSeconds"].AsDouble();
        }
    }

    /// <summary>Who and what is lit at the start. Distances are in metres.</summary>
    public sealed class GuideTuning
    {
        /// <summary>An ID from villagers.json.</summary>
        public string Villager { get; }
        public float VillagerRadius { get; }
        /// <summary>The ID of a thing that a sign can mean, such as "well".</summary>
        public string Thing { get; }
        public float ThingRadius { get; }

        internal GuideTuning(JsonValue json)
        {
            Villager = json["villager"].AsString();
            VillagerRadius = (float)json["villagerRadius"].AsDouble();
            Thing = json["thing"].AsString();
            ThingRadius = (float)json["thingRadius"].AsDouble();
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
        /// <summary>How long a villager takes to draw a sign for the player, and how much of the card it fills.</summary>
        public float SignSeconds { get; }
        public float SignSize { get; }
        /// <summary>The same for a sign that is drawn again, bigger and slower.</summary>
        public float RedrawSeconds { get; }
        public float RedrawSize { get; }
        /// <summary>How long a villager points or acts before the player may answer. They go on until the answer.</summary>
        public float GestureSeconds { get; }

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
            SignSeconds = (float)json["signSeconds"].AsDouble();
            SignSize = (float)json["signSize"].AsDouble();
            RedrawSeconds = (float)json["redrawSeconds"].AsDouble();
            RedrawSize = (float)json["redrawSize"].AsDouble();
            GestureSeconds = (float)json["gestureSeconds"].AsDouble();
            if (BarSeconds <= 0 || TopBeliefs < 1 || TurnDegreesPerSecond <= 0 || WalkSpeed <= 0
                || WalkAcceleration <= 0 || SignSize <= 0 || SignSize > 1 || RedrawSize <= 0 || RedrawSize > 1)
                throw new AIDataException("tuning.presentation has a value out of range.");
        }
    }

    /// <summary>The daily life of the village, and when it stops working.</summary>
    public sealed class SocietyTuning
    {
        public int Seed { get; }
        /// <summary>Days of grain that arrive when the rations are on time.</summary>
        public double Ration { get; }
        /// <summary>Days of grain that make a full store.</summary>
        public double FullStore { get; }
        /// <summary>Somebody with this many days of grain can give one away.</summary>
        public double CanSpare { get; }
        public double HungerPerDay { get; internal set; }
        public double RecoveryPerDay { get; }
        /// <summary>How much of the need is hunger. The rest is an empty store.</summary>
        public double HungerWeight { get; }
        /// <summary>After this many days without wages, half of the patience is gone.</summary>
        public double PatienceDays { get; }
        /// <summary>Nobody strikes with a need below this.</summary>
        public double StrikeNeed { get; }
        /// <summary>The share of the village that has to join before it is called a strike.</summary>
        public double StrikeShare { get; }
        /// <summary>People listen to somebody they trust at least this much.</summary>
        public double TalkTrust { get; }
        public double StrangerTrust { get; }
        /// <summary>Days until a striker is noticed by those nobody has told.</summary>
        public int NoticedAfterDays { get; }
        /// <summary>The most that luck adds to or takes from a utility.</summary>
        public double Noise { get; }
        /// <summary>How much late wages, hunger and strikers take from the Ma'at meter. Together at most 1.</summary>
        public double MaatLateness { get; }
        public double MaatHunger { get; }
        public double MaatStrike { get; }

        internal SocietyTuning(JsonValue json)
        {
            MaatLateness = json["maatLateness"].AsDouble();
            MaatHunger = json["maatHunger"].AsDouble();
            MaatStrike = json["maatStrike"].AsDouble();
            Seed = json["seed"].AsInt();
            Ration = json["ration"].AsDouble();
            FullStore = json["fullStore"].AsDouble();
            CanSpare = json["canSpare"].AsDouble();
            HungerPerDay = json["hungerPerDay"].AsDouble();
            RecoveryPerDay = json["recoveryPerDay"].AsDouble();
            HungerWeight = json["hungerWeight"].AsDouble();
            PatienceDays = json["patienceDays"].AsDouble();
            StrikeNeed = json["strikeNeed"].AsDouble();
            StrikeShare = json["strikeShare"].AsDouble();
            TalkTrust = json["talkTrust"].AsDouble();
            StrangerTrust = json["strangerTrust"].AsDouble();
            NoticedAfterDays = json["noticedAfterDays"].AsInt();
            Noise = json["noise"].AsDouble();
            if (FullStore <= 0 || PatienceDays <= 0 || HungerWeight < 0 || HungerWeight > 1 || Noise < 0 || CanSpare < 1
                || MaatLateness < 0 || MaatHunger < 0 || MaatStrike < 0 || MaatLateness + MaatHunger + MaatStrike > 1)
                throw new AIDataException("tuning.society has a value out of range.");
        }
    }

    /// <summary>When a word belongs to the shared language.</summary>
    public sealed class SharedLanguageTuning
    {
        public int Villagers { get; }
        public double Belief { get; }

        internal SharedLanguageTuning(JsonValue json)
        {
            Villagers = json["villagers"].AsInt();
            Belief = json["belief"].AsDouble();
            if (Villagers < 1 || Belief <= 0 || Belief > 1)
                throw new AIDataException("tuning.sharedLanguage has a value out of range.");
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
        public StudentTuning Student { get; }

        internal SimulationTuning(JsonValue json)
        {
            Games = json["games"].AsInt();
            Interactions = json["interactions"].AsInt();
            RightObjectChance = json["rightObjectChance"].AsDouble();
            Signs = json["signs"].Members.ToDictionary(sign => sign.Key, sign => sign.Value.AsString());
            Student = new StudentTuning(json["student"]);
        }
    }

    /// <summary>The simulated player who is taught by a villager.</summary>
    public sealed class StudentTuning
    {
        public int Games { get; }
        public int Lessons { get; }
        /// <summary>How strictly the player follows what they remember. 1 guesses in proportion to it.</summary>
        public double Rationality { get; }
        /// <summary>How likely each way of helping makes the meaning clear. Villagers never see this.</summary>
        public IReadOnlyDictionary<TeachingStrategy, double> Understands { get; }

        internal StudentTuning(JsonValue json)
        {
            Games = json["games"].AsInt();
            Lessons = json["lessons"].AsInt();
            Rationality = json["rationality"].AsDouble();
            Understands = TeachingStrategyBandit.All.ToDictionary(strategy => strategy,
                strategy => json["understands"][strategy.ToString().ToLowerInvariant()].AsDouble());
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
