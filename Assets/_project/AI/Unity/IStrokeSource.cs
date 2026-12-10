using System;
using System.Collections.Generic;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Anything the player can draw on. The AI only sees this interface, so a different drawing pad needs one
    /// small adapter and no change anywhere else.
    /// </summary>
    public interface IStrokeSource
    {
        /// <summary>Strokes in the paper's own units, with Y up and no stretching.</summary>
        IReadOnlyList<IReadOnlyList<Point>> Strokes { get; }

        /// <summary>A stroke was finished, or the paper was cleared.</summary>
        event Action Changed;

        /// <summary>While true the player cannot draw. The drawing stays visible.</summary>
        bool Locked { get; set; }

        void Clear();
    }
}
