using System;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Qiefei.Rules.Tests")]

namespace Qiefei
{
    // A round's horizontal high-water mark, relative to its launch position.
    // Call only for accepted path endpoints; a rejected prediction never awards distance.
    internal sealed class RunDistance
    {
        float origin, farthest;

        internal void Reset(float launchX)
        {
            origin = launchX;
            farthest = 0;
        }

        internal float Record(float actualX)
        {
            farthest = Math.Max(farthest, actualX - origin);
            return farthest;
        }
    }
}
