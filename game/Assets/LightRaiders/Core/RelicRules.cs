namespace LightRaiders.Core
{
    /// <summary>What a use of a Waygate does.</summary>
    public enum GateUse
    {
        Refused,
        /// <summary>The pair was ready: the Raider goes through and its cooldown starts.</summary>
        StartsCooldown,
        /// <summary>The pair was cooling down: the Raider goes through and the cooldown runs on untouched.</summary>
        LeavesCooldown
    }

    /// <summary>What the worn Relic changes (#95). <see cref="ItemId.None"/> is an empty Relic slot.</summary>
    public static class RelicRules
    {
        public static GateUse UseWaygate(bool isReady, ItemId worn)
        {
            if (isReady)
                return GateUse.StartsCooldown;

            return worn == ItemId.WaygateRelic ? GateUse.LeavesCooldown : GateUse.Refused;
        }

        /// <summary>Whether the Choir cannot hear the wearer's shots. A shot that hits a unit still gives them away.</summary>
        public static bool SilencesShots(ItemId worn) => worn == ItemId.SilenceRelic;
    }
}
