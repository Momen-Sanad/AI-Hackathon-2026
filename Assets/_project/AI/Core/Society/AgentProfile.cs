using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>How sure we can be of a detail about the past.</summary>
    public enum Evidence
    {
        /// <summary>An ancient source says so.</summary>
        Attested,
        /// <summary>A reasonable conclusion from the sources.</summary>
        Inferred,
        /// <summary>Made up for the game.</summary>
        Imagined
    }

    /// <summary>Where a field of villagers.json comes from.</summary>
    public readonly struct Provenance
    {
        public readonly Evidence Tag;
        public readonly string Source;

        internal Provenance(string field, JsonValue json)
        {
            if (!Enum.TryParse(json["tag"].AsString(), out Tag))
                throw new AIDataException($"villagers has the unknown tag \"{json["tag"].AsString()}\" for {field}.");
            Source = json["source"].AsString();
            if (string.IsNullOrWhiteSpace(Source))
                throw new AIDataException($"villagers has no source for {field}.");
        }
    }

    /// <summary>One villager's life in the village: what they own, what they fear and whom they trust.</summary>
    public sealed class AgentProfile
    {
        public string Job { get; }
        /// <summary>At the start, from 0 (well fed) to 1 (starving).</summary>
        public double Hunger { get; }
        /// <summary>Days of grain in the house at the start.</summary>
        public double Food { get; }
        /// <summary>Fear of the authorities, 0 to 1.</summary>
        public double Fear { get; }
        /// <summary>Loyalty to the work, 0 to 1.</summary>
        public double Loyalty { get; }
        /// <summary>Granovetter's threshold: the share of the others who must have joined before this villager does.</summary>
        public double Threshold { get; }
        /// <summary>Trust in each neighbour by ID, 0 to 1. Somebody who is not listed is hardly known.</summary>
        public IReadOnlyDictionary<string, double> Trust { get; }

        internal AgentProfile(string id, JsonValue json)
        {
            Job = json["job"].AsString();
            Hunger = json["hunger"].AsDouble();
            Food = json["food"].AsDouble();
            Fear = json["fear"].AsDouble();
            Loyalty = json["loyalty"].AsDouble();
            Threshold = json["threshold"].AsDouble();
            Trust = json["trust"].Members.ToDictionary(neighbour => neighbour.Key, neighbour => neighbour.Value.AsDouble());
            if (new[] { Hunger, Fear, Loyalty, Threshold }.Concat(Trust.Values).Any(value => value < 0 || value > 1) || Food < 0)
                throw new AIDataException($"villagers has a society value out of range for \"{id}\".");
        }
    }
}
