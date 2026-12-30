using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Gathers what a Choir unit perceives, for its core state machine to decide on. Server only.
    /// </summary>
    public static class ChoirSenses
    {
        /// <summary>Sight runs at the height shots fly at, so whatever hides a Raider also stops a bolt.</summary>
        public const float EyeHeight = 1f;

        private static readonly RaycastHit[] _hits = new RaycastHit[32];

        /// <summary>Fills <paramref name="raiders"/> with every Raider in the unit's Layer.</summary>
        public static void PerceiveRaiders(NetworkBehaviour unit, List<PerceivedRaider> raiders)
        {
            raiders.Clear();
            int layer = LayerMember.ServerLayerOf(unit);
            Vector3 position = unit.transform.position;
            Health health = unit.GetComponent<Health>();
            uint tick = unit.TimeManager.Tick;

            foreach (NetworkConnection connection in unit.ServerManager.Clients.Values)
            {
                foreach (NetworkObject owned in connection.Objects)
                {
                    if (owned == null || owned.GetComponent<Raider>() == null || LayerMember.ServerLayerOf(owned) != layer)
                        continue;

                    Vector3 raider = owned.transform.position;
                    raiders.Add(new PerceivedRaider(
                        owned.ObjectId, raider.x - position.x, raider.z - position.z,
                        inLineOfSight: HasLineOfSight(position, raider),
                        hasFired: IsSinceLastLook(owned.GetComponent<RaiderWeapon>().LastShotTick, tick),
                        hasHurtUnit: health.LastAttacker == owned && IsSinceLastLook(health.LastDamageTick, tick)));
                }
            }
        }

        /// <summary>A unit looks once per tick, before or after that tick's shots. Tick 0 means never.</summary>
        private static bool IsSinceLastLook(uint eventTick, uint tick) => eventTick != 0 && tick - eventTick <= 1;

        private static bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            Vector3 eye = from + Vector3.up * EyeHeight;
            Vector3 toTarget = to + Vector3.up * EyeHeight - eye;

            int count = Physics.RaycastNonAlloc(eye, toTarget.normalized, _hits, toTarget.magnitude,
                Physics.DefaultRaycastLayers & ~PhysicsLayers.ChoirMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                /* Only world geometry hides a Raider, as in Projectile. This also skips the bodies that other
                 * in-process peers keep in the same physics scene (PlayMode harness). */
                if (_hits[i].collider.GetComponentInParent<NetworkObject>() == null)
                    return false;
            }

            return true;
        }
    }
}
