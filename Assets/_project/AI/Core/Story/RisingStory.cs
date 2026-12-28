using System;

namespace Thoth.AI
{
    /// <summary>How the village looks and sounds at one moment of the story.</summary>
    public readonly struct VillageMood
    {
        /// <summary>What the colour of the sunlight is multiplied with.</summary>
        public (double r, double g, double b) Light { get; }
        /// <summary>How full the baskets in the market are, from 0 to 1.</summary>
        public double Baskets { get; }
        /// <summary>How loud the birds and the market are, and the wind. 1 is the usual village.</summary>
        public double Life { get; }
        public double Wind { get; }
        /// <summary>How long somebody stands at a stall.</summary>
        public double TradeSeconds { get; }
        /// <summary>How much sooner the need for a prayer grows. Everybody still decides for themselves whether to go.</summary>
        public double Worry { get; }

        internal VillageMood((double, double, double) light, double baskets, double life, double wind, double tradeSeconds, double worry)
        {
            Light = light;
            Baskets = baskets;
            Life = life;
            Wind = wind;
            TradeSeconds = tradeSeconds;
            Worry = worry;
        }
    }

    /// <summary>
    /// The story rises towards its end: three warm chapters, the first sign in the fourth, and then every step a little
    /// further out of balance. It changes the light, the sounds and the daily life of the nine. It never touches the five of
    /// the story, so the strike stays their own decision.
    /// </summary>
    public static class RisingStory
    {
        public const double UsualTrade = 6;

        // Chapter 6, day by day: haze, heat, a grey sky, wind, a red morning, dust in the light, a dull day, and a clear one.
        private static readonly ((double, double, double) light, double life, double wind)[] Days =
        {
            ((1.00, 0.97, 0.90), 0.70, 1.20), ((1.04, 0.95, 0.80), 0.60, 1.00), ((0.88, 0.90, 0.94), 0.50, 1.35), ((0.98, 0.88, 0.70), 0.42, 1.90),
            ((1.10, 0.80, 0.62), 0.30, 1.30), ((1.04, 0.90, 0.66), 0.24, 1.70), ((0.82, 0.85, 0.92), 0.16, 1.10), ((1.12, 1.02, 0.84), 0.10, 0.80)
        };

        /// <param name="day">The day of the strike's calendar, 1 for the first.</param>
        public static VillageMood Of(Chapter chapter, int day)
        {
            switch (chapter)
            {
                case Chapter.Title:
                case Chapter.Arrival:
                case Chapter.FirstWord:
                case Chapter.WordTravels:
                    return new VillageMood((1.06, 1.00, 0.90), 1, 1.15, 1, UsualTrade, 0);
                case Chapter.Scribe:
                    return new VillageMood((1.02, 0.99, 0.94), 0.75, 1, 1.15, UsualTrade, 0);
                case Chapter.EmptyBowl:
                    return new VillageMood((1.00, 0.96, 0.90), 0.40, 0.80, 1.30, 3.5, 0.8);
                case Chapter.WeAreHungry:
                    int i = Math.Max(0, Math.Min(Days.Length - 1, day - 1));
                    var (light, life, wind) = Days[i];
                    return new VillageMood(light, 0.30 * (1 - i / (Days.Length - 1.0)), life, wind, 3.5, 1.2);
                default:
                    return new VillageMood((1.00, 0.98, 0.96), 0.10, 0.35, 0.70, UsualTrade, 0);
            }
        }
    }
}
