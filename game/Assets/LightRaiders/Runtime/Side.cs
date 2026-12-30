namespace LightRaiders
{
    /// <summary>
    /// Which side a combatant fights on. Damage only ever crosses sides
    /// (friendly fire off, ADR-0003 deferral): a projectile harms Health of the
    /// OPPOSITE side only. Raider fire is Side.Raider and damages Side.Hostile
    /// targets, never the shooter or other Raiders; the Choir is Side.Hostile and
    /// its shots damage Raiders only.
    /// </summary>
    public enum Side
    {
        Raider,
        Hostile,
    }
}
