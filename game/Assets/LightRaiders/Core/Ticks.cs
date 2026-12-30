using System;

namespace LightRaiders.Core
{
    internal static class Ticks
    {
        public static uint FromSeconds(double seconds, int ticksPerSecond) => (uint)Math.Ceiling(seconds * ticksPerSecond);
    }
}
