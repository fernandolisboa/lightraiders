namespace LightRaiders.Core
{
    /// <summary>
    /// What a Raider's screen shows of the ground around them, so that nothing attacks from off-screen. The
    /// numbers follow from RaiderCameraRig at 16:9 with a 60 degree field of view; an EditMode test holds them
    /// to it. Up-screen and sideways they count from chest height, because a unit at the edge with only its feet
    /// on screen would hide its wind-up.
    /// </summary>
    public static class ViewRectangle
    {
        public const float Up = 15.8f;
        public const float Down = 6.6f;
        /// <summary>To each side, on the Raider's own row.</summary>
        public const float HalfWidth = 13.7f;
        /// <summary>The camera is tilted, so the rows farther up-screen show more ground.</summary>
        public const float WideningPerMeterUp = 0.58f;

        /// <summary>Whether a point is on the screen, given in metres right and up-screen of the Raider.</summary>
        public static bool Contains(float right, float up) =>
            up <= Up && up >= -Down && System.Math.Abs(right) <= HalfWidth + WideningPerMeterUp * up;
    }
}
