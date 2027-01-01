using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing.Server;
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
        private static readonly List<NetworkObject> _all = new List<NetworkObject>();

        /// <summary>Fills <paramref name="found"/> with the server's Raiders in the Layer of <paramref name="of"/>.</summary>
        public static void RaidersInLayerOf(NetworkBehaviour of, List<NetworkObject> found)
        {
            AllRaiders(of.ServerManager, found);
            int layer = LayerMember.ServerLayerOf(of);
            for (int i = found.Count - 1; i >= 0; i--)
            {
                if (LayerMember.ServerLayerOf(found[i]) != layer)
                    found.RemoveAt(i);
            }
        }

        /// <summary>
        /// Fills <paramref name="raiders"/> with every Raider in the unit's Layer, and every one who left it through a
        /// door, at that door.
        /// </summary>
        public static void PerceiveRaiders(ChoirUnit unit, List<PerceivedRaider> raiders)
        {
            raiders.Clear();
            Vector3 position = unit.transform.position;
            int layer = LayerMember.ServerLayerOf(unit);
            AllRaiders(unit.ServerManager, _all);
            Health health = unit.GetComponent<Health>();
            uint tick = unit.TimeManager.Tick;
            RaidService raid = unit.NetworkManager.GetComponent<RaidService>();
            float escalation = raid != null ? raid.Escalation : 0f;

            foreach (NetworkObject owned in _all)
            {
                LayerMember member = owned.GetComponent<LayerMember>();
                if ((member != null ? member.ServerLayer : LayerMember.Surface) != layer)
                {
                    Door door = member != null ? member.ServerExitDoor(layer) : null;
                    if (door == null || door.Linked == null)
                        continue;

                    Vector3 at = door.transform.position - position;
                    bool canFollow = DoorRule.Admits(unit.Rank, LayerInfo.KindOf(door.Linked.LayerId), escalation);
                    raiders.Add(PerceivedRaider.Gone(owned.ObjectId, at.x, at.z, canFollow));
                    continue;
                }

                Vector3 raider = owned.transform.position;
                raiders.Add(new PerceivedRaider(
                    owned.ObjectId, raider.x - position.x, raider.z - position.z,
                    inLineOfSight: HasLineOfSight(position, raider),
                    hasFired: !RelicRules.SilencesShots(RaiderInventory.WornRelicOf(owned))
                        && IsSinceLastLook(owned.GetComponent<RaiderWeapon>().LastShotTick, tick),
                    hasHurtUnit: health.LastAttacker == owned && IsSinceLastLook(health.LastDamageTick, tick)));
            }
        }

        /// <summary>Fills <paramref name="found"/> with every Raider in play, in any Layer.</summary>
        public static void AllRaiders(ServerManager server, List<NetworkObject> found)
        {
            found.Clear();
            foreach (NetworkConnection connection in server.Clients.Values)
            {
                foreach (NetworkObject owned in connection.Objects)
                {
                    if (owned != null && owned.GetComponent<Raider>() != null)
                        found.Add(owned);
                }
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
