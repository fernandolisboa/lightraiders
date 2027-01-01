namespace LightRaiders.Core
{
    /// <summary>Every item of the Phase 4 PRD (#82). The numbers go over the network and into saves: never renumber.</summary>
    public enum ItemId : byte
    {
        None = 0,

        Scrap = 1,
        Fabric = 2,
        Chemicals = 3,
        Electronics = 4,
        Alloy = 5,

        Wristwatch = 20,
        Camera = 21,
        MusicBox = 22,
        GoldRing = 23,

        Pistol = 40,
        Smg = 41,
        Shotgun = 42,
        AssaultRifle = 43,
        MarksmanRifle = 44,
        BoltCaster = 45,
        BeamProjector = 46,

        ShieldTier1 = 60,
        ShieldTier2 = 61,
        ShieldTier3 = 62,

        BackpackTier1 = 70,
        BackpackTier2 = 71,
        BackpackTier3 = 72,

        ShieldCell = 80,
        Bandage = 81,
        Medkit = 82,
        LightAmmo = 83,
        HeavyAmmo = 84,
        HatchKey = 85,

        ChoristerRemnant = 100,
        PowerRemnant = 101,
        HeraldRemnant = 102,
        DominionRemnant = 103,
        ThroneRemnant = 104,

        WaygateRelic = 120,
        SilenceRelic = 121
    }
}
