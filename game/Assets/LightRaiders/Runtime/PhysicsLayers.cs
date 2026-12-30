namespace LightRaiders
{
    /// <summary>Unity physics layers, as named in the project's TagManager. Unrelated to the game's Layers.</summary>
    public static class PhysicsLayers
    {
        /// <summary>
        /// Choir bodies. A Raider's CharacterController excludes them: Raiders are predicted and Choir units
        /// interpolated, so solid contact would cause constant corrections. Shots still hit them.
        /// </summary>
        public const int Choir = 6;
        public const int ChoirMask = 1 << Choir;
    }
}
