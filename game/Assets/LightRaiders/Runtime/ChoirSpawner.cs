using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>Puts a group of one rank on the map: its members share what they know, their route and their formation.</summary>
    public static class ChoirSpawner
    {
        /// <param name="seeksRaiders">Whether it heads for the nearest Raider rather than along the route.</param>
        /// <param name="manifests">Whether it glows for a moment before it can act.</param>
        /// <param name="isReinforcement">Whether it stays outside the Director's budget.</param>
        /// <param name="guard">Where it waits before it seeks Raiders or takes up the route.</param>
        public static void SpawnGroup(NetworkManager networkManager, NetworkObject prefab, int count, Vector3 position,
            int layer, PatrolRoute route, bool seeksRaiders = false, bool manifests = false, bool isReinforcement = false,
            GuardPost? guard = null)
        {
            ChoirGroup group = new ChoirGroup();
            Patrol patrol = Patrol.From(route, position);

            for (int i = 0; i < count; i++)
            {
                (float x, float z) = GroupFormation.Offset(i, count);
                Vector3 offset = new Vector3(x, 0f, z);
                NetworkObject nob = networkManager.GetPooledInstantiated(prefab, position + offset, Quaternion.identity, true);
                ChoirUnit unit = nob.GetComponent<ChoirUnit>();
                unit.ServerAssign(group, patrol, offset, seeksRaiders, guard);
                if (manifests)
                    unit.ServerManifest();
                if (isReinforcement)
                    unit.ServerMarkReinforcement();
                LayerMember.StampBeforeSpawn(nob, layer);
                networkManager.ServerManager.Spawn(nob);
            }
        }
    }
}
