namespace LightRaiders.Core
{
    /// <summary>A Raider in the unit's Layer, at an offset in metres from the unit (X right, Z up-screen).</summary>
    public readonly struct PerceivedRaider
    {
        public readonly int Id;
        public readonly float X;
        public readonly float Z;
        public readonly bool InLineOfSight;
        /// <summary>Whether they fired since the unit last looked.</summary>
        public readonly bool HasFired;
        /// <summary>Whether they damaged this unit since it last looked.</summary>
        public readonly bool HasHurtUnit;

        public PerceivedRaider(int id, float x, float z, bool inLineOfSight, bool hasFired = false, bool hasHurtUnit = false)
        {
            Id = id;
            X = x;
            Z = z;
            InLineOfSight = inLineOfSight;
            HasFired = hasFired;
            HasHurtUnit = hasHurtUnit;
        }

        public float SqrDistance => X * X + Z * Z;

        public bool IsWithin(float meters) => SqrDistance <= meters * meters;

        /// <summary>Whether the unit is within this Raider's <see cref="ViewRectangle"/>, walls aside.</summary>
        public bool HasUnitOnScreen => ViewRectangle.Contains(-X, -Z);
    }
}
