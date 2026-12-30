namespace LightRaiders.Core
{
    public enum RaiderPlace : byte
    {
        /// <summary>In the unit's Layer.</summary>
        Here,
        /// <summary>Gone through a door the unit may take.</summary>
        BeyondDoor,
        /// <summary>Gone through a door the unit may not take.</summary>
        InRefuge
    }

    /// <summary>
    /// A Raider as a unit knows them, at an offset in metres from the unit (X right, Z up-screen). The offset is the
    /// Raider's own while they are <see cref="RaiderPlace.Here"/>, and otherwise that of the door they left by.
    /// </summary>
    public readonly struct PerceivedRaider
    {
        public readonly int Id;
        public readonly float X;
        public readonly float Z;
        public readonly RaiderPlace Place;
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
            Place = RaiderPlace.Here;
        }

        private PerceivedRaider(int id, float doorX, float doorZ, RaiderPlace place)
        {
            Id = id;
            X = doorX;
            Z = doorZ;
            Place = place;
            InLineOfSight = false;
            HasFired = false;
            HasHurtUnit = false;
        }

        /// <summary>A Raider who left the unit's Layer by the door at this offset.</summary>
        public static PerceivedRaider Gone(int id, float doorX, float doorZ, bool canFollow) =>
            new PerceivedRaider(id, doorX, doorZ, canFollow ? RaiderPlace.BeyondDoor : RaiderPlace.InRefuge);

        public float SqrDistance => X * X + Z * Z;

        public bool IsWithin(float meters) => SqrDistance <= meters * meters;

        /// <summary>Whether the unit is within this Raider's <see cref="ViewRectangle"/>, walls aside.</summary>
        public bool HasUnitOnScreen => ViewRectangle.Contains(-X, -Z);
    }
}
