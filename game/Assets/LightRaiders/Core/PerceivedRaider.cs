namespace LightRaiders.Core
{
    /// <summary>A Raider in the unit's Layer, at an offset in metres from the unit (X right, Z up-screen).</summary>
    public readonly struct PerceivedRaider
    {
        public readonly float X;
        public readonly float Z;
        public readonly bool InLineOfSight;

        public PerceivedRaider(float x, float z, bool inLineOfSight)
        {
            X = x;
            Z = z;
            InLineOfSight = inLineOfSight;
        }

        public float SqrDistance => X * X + Z * Z;

        /// <summary>Whether the unit is within this Raider's <see cref="ViewRectangle"/>, walls aside.</summary>
        public bool HasUnitOnScreen => ViewRectangle.Contains(-X, -Z);
    }
}
