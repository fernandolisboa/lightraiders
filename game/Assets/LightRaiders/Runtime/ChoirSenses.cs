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
        private static readonly List<NetworkObject> _inLayer = new List<NetworkObject>();

        /// <summary>Fills <paramref name="found"/> with the server's Raiders in the Layer of <paramref name="of"/>.</summary>
        public static void RaidersInLayerOf(NetworkBehaviour of, List<NetworkObject> found)
        {
            found.Clear();
            int layer = LayerMember.ServerLayerOf(of);
            foreach (NetworkConnection connection in of.ServerManager.Clients.Values)
            {
                foreach (NetworkObject owned in connection.Objects)
                {
                    if (owned != null && owned.GetComponent<Raider>() != null && LayerMember.ServerLayerOf(owned) == layer)
                        found.Add(owned);
                }
            }
        }

        /// <summary>Fills <paramref name="raiders"/> with every Raider in the unit's Layer.</summary>
        public static void PerceiveRaiders(NetworkBehaviour unit, List<PerceivedRaider> raiders)
        {
            raiders.Clear();
            Vector3 position = unit.transform.position;
            RaidersInLayerOf(unit, _inLayer);
            Health health = unit.GetComponent<Health>();
            uint tick = unit.TimeManager.Tick;

            foreach (NetworkObject owned in _inLayer)
            {
                Vector3 raider = owned.transform.position;
                raiders.Add(new PerceivedRaider(
                    owned.ObjectId, raider.x - position.x, raider.z - position.z,
                    inLineOfSight: HasLineOfSight(position, raider),
                    hasFired: IsSinceLastLook(owned.GetComponent<RaiderWeapon>().LastShotTick, tick),
                    hasHurtUnit: health.LastAttacker == owned && IsSinceLastLook(health.LastDamageTick, tick)));
            }
        }

        /// <summary>A unit looks once per tick, before or after that tick's shots. Tick 0 means never.</summary>
        private static bool IsSinceLastLook(uint eventTick, uint tick) => eventTick != 0 && tick - eventTick <= 1;

        /// <summary>Whether nothing hides one point of the floor from another at eye height.</summary>
        public static bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            Vector3 toTarget = to - from;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            return CoverDistance(from, toTarget.normalized, distance) >= distance;
        }

        /// <summary>
        /// How far along a flat direction the nearest cover stands, at eye height, or <paramref name="maxMeters"/>
        /// when there is none that close.
        /// </summary>
        public static float CoverDistance(Vector3 from, Vector3 direction, float maxMeters)
        {
            int count = Physics.RaycastNonAlloc(from + Vector3.up * EyeHeight, direction, _hits, maxMeters,
                Physics.DefaultRaycastLayers & ~PhysicsLayers.ChoirMask, QueryTriggerInteraction.Ignore);
            float nearest = maxMeters;
            for (int i = 0; i < count; i++)
            {
                /* Only world geometry is cover, as in Projectile. This also skips the bodies that other
                 * in-process peers keep in the same physics scene (PlayMode harness). */
                if (_hits[i].distance < nearest && _hits[i].collider.GetComponentInParent<NetworkObject>() == null)
                    nearest = _hits[i].distance;
            }

            return nearest;
        }
    }
}
