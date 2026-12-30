using FishNet.Object;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// A component beside <see cref="Health"/> that decides how much of each hit gets through, such as armor.
    /// </summary>
    public interface IDamageFilter
    {
        /// <summary>Server: what is left of a hit of <paramref name="amount"/>.</summary>
        /// <param name="attacker">Who dealt it, or null.</param>
        /// <param name="from">The direction it came from, as seen from the target. Zero when unknown.</param>
        int Filter(int amount, NetworkObject attacker, Vector3 from);
    }
}
