using UnityEngine;

namespace LightRaiders
{
    /// <summary>0..1 progress of a timed action between two network ticks, for HUD lines.</summary>
    public static class TickProgress
    {
        public static float Of(uint tick, uint start, uint end)
        {
            if (end <= start)
                return 1f;
            return tick <= start ? 0f : Mathf.Clamp01((float)(tick - start) / (end - start));
        }
    }
}
