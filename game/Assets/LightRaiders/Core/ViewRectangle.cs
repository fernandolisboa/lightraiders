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

        /* Everything the camera can show, down to the last strip of bare ground. */
        private const float ShownUp = 18.1f;
        private const float ShownDown = 6.9f;
        private const float ShownHalfWidth = 14.7f;
        private const float ShownWideningPerMeterUp = 0.59f;
        /// <summary>Turns a margin across the slanted side edges into one along a row.</summary>
        private const float SideMarginFactor = 1.17f;

        /// <summary>Whether a unit is in view, given in metres right and up-screen of the Raider.</summary>
        public static bool Contains(float right, float up) =>
            up <= Up && up >= -Down && System.Math.Abs(right) <= HalfWidth + WideningPerMeterUp * up;

        /// <summary>
        /// Whether any part of something that reaches <paramref name="radiusMeters"/> around a point may be on screen,
        /// given the point in metres right and up-screen of the Raider.
        /// </summary>
        public static bool MayShow(float right, float up, float radiusMeters) =>
            up <= ShownUp + radiusMeters && up >= -ShownDown - radiusMeters
            && System.Math.Abs(right) <= ShownHalfWidth + ShownWideningPerMeterUp * up + SideMarginFactor * radiusMeters;
    }
}
