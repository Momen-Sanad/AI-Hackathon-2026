using System;

namespace Thoth.AI
{
    /// <summary>
    /// Which music belongs to which moment, and how the trouble of the village sounds. It reads the simulation and never
    /// changes it. The light of the story uses the same trouble.
    /// </summary>
    public static class StoryScore
    {
        public const string FreePlay = "2_first_words", Lament = "5_hunger";

        public static string LoopFor(Chapter chapter, bool isStrike) => chapter switch
        {
            Chapter.Title => "0_title",
            Chapter.Arrival => "1_arrival",
            Chapter.FirstWord or Chapter.WordTravels => "2_first_words",
            Chapter.Scribe => "3_the_scribe",
            Chapter.EmptyBowl => "4_empty_bowl",
            Chapter.WeAreHungry => isStrike ? "6_we_are_hungry" : Lament,
            _ => "7_the_stone"
        };

        /// <summary>0 while the village is in balance, 1 at the worst.</summary>
        public static double Trouble(Chapter chapter, double maat) =>
            chapter < Chapter.EmptyBowl ? 0 : Math.Max(0, Math.Min(1, 0.25 + 0.9 * (1 - maat)));

        /// <summary>True in the chapters in which the music grows dull. With the strike the village has found its voice.</summary>
        public static bool IsMuffled(Chapter chapter, bool isStrike) =>
            !isStrike && chapter is Chapter.EmptyBowl or Chapter.WeAreHungry;

        /// <summary>The ear hears octaves, so the way from open to dull goes in octaves, too.</summary>
        public static double Cutoff(double trouble, double open, double dull) => open * Math.Pow(dull / open, trouble);
    }

    /// <summary>
    /// Two layers of music that change places with equal power, sin and cos. A change in the middle of a change starts
    /// from what is heard at that moment, so no layer ever jumps.
    /// </summary>
    public sealed class CrossFade
    {
        private double share;

        /// <summary>The layer that comes in, 0 or 1.</summary>
        public int Now { get; private set; }

        /// <summary>How loud a layer is, from 0 to 1. The squares of both are always 1 together.</summary>
        public double Gain(int layer) => layer == Now ? Math.Sin(share * Math.PI / 2) : Math.Cos(share * Math.PI / 2);

        /// <summary>Returns the layer for the new music: the quieter of the two.</summary>
        public int Change()
        {
            if (share >= 0.5)
            {
                Now = 1 - Now;
                share = 1 - share;
            }
            return Now;
        }

        public void Step(double part) => share = Math.Max(0, Math.Min(1, share + part));
    }

    /// <summary>How loud the story is.</summary>
    public sealed class SoundTuning
    {
        /// <summary>Off, the game sounds as it did before: only the clicks and the village.</summary>
        public bool Enabled { get; }
        public float Music { get; }
        public float Effects { get; }
        /// <summary>The sound of the intro film.</summary>
        public float Film { get; }
        public float FadeSeconds { get; }
        /// <summary>What is left of the music while the pad or a card is open.</summary>
        public float Ducked { get; }
        /// <summary>What is left of the music in the free game.</summary>
        public float Quiet { get; }
        public float OpenHertz { get; }
        public float DullHertz { get; }
        public float VoiceSeconds { get; }
        /// <summary>What is left of the birds and the market at the worst, and how much stronger the wind is.</summary>
        public float Birds { get; }
        public float Wind { get; }
        /// <summary>The same effect waits at least this long.</summary>
        public float RepeatSeconds { get; }

        internal SoundTuning(JsonValue json)
        {
            float Read(string name) => (float)json[name].AsDouble();
            Enabled = json["enabled"].AsBool();
            Music = Read("music");
            Effects = Read("effects");
            Film = Read("film");
            FadeSeconds = Read("fadeSeconds");
            Ducked = Read("ducked");
            Quiet = Read("quiet");
            OpenHertz = Read("openHertz");
            DullHertz = Read("dullHertz");
            VoiceSeconds = Read("voiceSeconds");
            Birds = Read("birds");
            Wind = Read("wind");
            RepeatSeconds = Read("repeatSeconds");
            if (Music < 0 || Music > 1 || Effects < 0 || Effects > 1 || Film < 0 || Film > 1 || FadeSeconds <= 0 || VoiceSeconds <= 0
                || DullHertz < 10 || OpenHertz > 22000 || DullHertz > OpenHertz)
                throw new AIDataException("tuning.sound has a value out of range.");
        }
    }
}
