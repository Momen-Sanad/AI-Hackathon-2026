using System.Collections.Generic;

namespace Thoth.AI
{
    /// <summary>
    /// Keeps only the ink inside the paper. A pad that records every click on screen also stores clicks on its
    /// own buttons, and those must never reach the recognizer.
    /// </summary>
    public static class StrokeClip
    {
        public static List<IReadOnlyList<Point>> Inside(IReadOnlyList<IReadOnlyList<Point>> strokes,
            double minX, double minY, double maxX, double maxY)
        {
            var result = new List<IReadOnlyList<Point>>();
            foreach (var stroke in strokes)
            {
                List<Point> part = null;
                foreach (var point in stroke)
                {
                    if (point.X < minX || point.X > maxX || point.Y < minY || point.Y > maxY)
                    {
                        part = null;
                        continue;
                    }
                    if (part == null)
                        result.Add(part = new List<Point>());
                    part.Add(point);
                }
            }
            return result;
        }
    }
}
