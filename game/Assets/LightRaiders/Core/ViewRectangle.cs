namespace LightRaiders.Core
{
    /// <summary>
    /// Where a unit must stand around a Raider to start an attack: on their screen, with its wind-up in view.
    /// The numbers follow from RaiderCameraRig at 16:9 with a 60 degree field of view, and an EditMode test holds
    /// them to it. The screen shows more bare ground than this (18 m up-screen), so being outside does not mean
    /// being out of sight.
    /// </summary>
    public static class ViewRectangle
    {
        public const float Up = 14.2f;
        public const float Down = 6.6f;
        /// <summary>To each side, on the Raider's own row.</summary>
        public const float HalfWidth = 13.4f;
        /// <summary>The camera is tilted, so the rows farther up-screen show more ground.</summary>
        public const float WideningPerMeterUp = 0.58f;

        /// <summary>Whether a unit is in view, given in metres right and up-screen of the Raider.</summary>
        public static bool Contains(float right, float up) =>
            up <= Up && up >= -Down && System.Math.Abs(right) <= HalfWidth + WideningPerMeterUp * up;
    }
}
