using UnityEngine;

namespace LightRaiders
{
    /// <summary>The wind-up telegraph of the graybox units: a light that grows until the attack lands.</summary>
    public static class WindUpGlow
    {
        public static void Draw(Transform glow, bool windingUp, uint now, uint start, uint windUpTicks, float minScale, float maxScale)
        {
            glow.gameObject.SetActive(windingUp);
            if (windingUp)
                glow.localScale = Vector3.one * Mathf.Lerp(minScale, maxScale, TickProgress.Of(now, start, start + windUpTicks));
        }
    }
}
