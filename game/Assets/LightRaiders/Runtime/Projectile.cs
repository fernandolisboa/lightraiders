using System.Collections.Generic;
using FishNet.Managing.Timing;
using FishNet.Object;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Server-simulated projectile: travels a flat straight line along its
    /// spawn facing at constant speed and despawns when either its per-tick
    /// segment sweep first hits a consuming surface - world geometry (arena
    /// floor, walls, obstacles) or an opposite-side damageable, which it damages
    /// on the way out, along with every other one around it if the shot bursts -
    /// or its lifetime expires, whichever comes first. Pure
    /// clients never simulate it - OnStartServer never runs there, so the tick
    /// handler is never subscribed; NetworkTransform replicates the server
    /// transform and FishNet's despawn message destroys it everywhere.
    /// </summary>
    public sealed class Projectile : NetworkBehaviour
    {
        // 2.4x Raider MoveSpeed (5): reads as a shot, yet 0.4 m/tick at 30Hz stays smooth under the default 2-tick interpolation.
        public const float Speed = 12f;
        // 1.5s at Speed ~ crosses half the 40x40 arena; 45 ticks - short enough for a fast despawn test.
        public const float DefaultRangeMeters = 18f;

        /// <summary>Server tick at spawn. Server-side value only (0 on client instances); tests read it from the server view.</summary>
        public uint SpawnTick { get; private set; }

        private uint _despawnAtTick;
        private float _rangeMeters = DefaultRangeMeters;

        /* Reused across every projectile's per-tick cast. The sweep runs only in
         * the server OnTick handler (single-threaded, one instance at a time
         * per invocation), so one shared buffer is safe and keeps the hot path
         * allocation-free. 16 is far above the collider count any 0.4 m segment
         * ever crosses in this arena, so the buffer never saturates - which is
         * what keeps the nearest-hit selection sound: RaycastNonAlloc gives no
         * nearest-first ordering, so a saturated buffer could drop the nearest
         * hit, not merely farther ones. */
        private static readonly RaycastHit[] _sweepHits = new RaycastHit[16];
        private static readonly Collider[] _overlaps = new Collider[16];
        private const float ShooterProbeMeters = 0.01f;
        /* A burst reaches over many more bodies than a segment of flight, and a saturated buffer would spare some. */
        private static readonly Collider[] _burstOverlaps = new Collider[64];
        private static readonly HashSet<Health> _burstTargets = new HashSet<Health>();
        /* Off the surface that was hit, so that it does not count as cover itself. */
        private const float BurstSetbackMeters = 0.05f;

        /* Server-only combat stamp, set by the firer via ServerInitCombat before
         * the object is spawned. Not networked: only the server runs hit
         * detection and damage (ADR-0005), so clients never need these. */
        private Side _side;
        private int _damage;
        private NetworkObject _shooter;
        private float _unsweptDistance;
        private float _burstMeters;

        /// <summary>Single source of truth for lifetime-in-ticks; tests use the same conversion.</summary>
        public static uint LifetimeTicks(TimeManager timeManager, float rangeMeters = DefaultRangeMeters)
            => (uint)Mathf.CeilToInt(rangeMeters / Speed * timeManager.TickRate);

        public override void OnStartServer()
        {
            /* Assign lifetime state BEFORE subscribing: the handler can then
             * never observe the default(uint) despawn tick (which would read
             * as "despawn immediately"). Unlike RaiderMovement's AimPoint
             * sentinel there is no window where a default is consumable. */
            SpawnTick = base.TimeManager.Tick;
            _despawnAtTick = SpawnTick + LifetimeTicks(base.TimeManager, _rangeMeters);
            base.TimeManager.OnTick += TimeManager_OnTick;
        }

        public override void OnStopServer()
        {
            if (base.TimeManager != null)
                base.TimeManager.OnTick -= TimeManager_OnTick;
        }

        /// <summary>
        /// Stamps which side fired this shot and how hard, server-side, before it
        /// is spawned. Side drives friendly fire (damage crosses sides only). Must
        /// be called on the server instance prior to ServerManager.Spawn.
        /// <paramref name="unsweptDistance"/> is how far behind the spawn point the first
        /// sweep starts, so that a target closer than the muzzle is hit too.
        /// <paramref name="shooter"/> is whom the target blames for the damage.
        /// <paramref name="rangeMeters"/> is how far it flies before it expires, to within a tick of travel.
        /// <paramref name="burstMeters"/> is how far around what it hits it damages every other target too. A shot that
        /// expires does not burst.
        /// </summary>
        public void ServerInitCombat(
            Side side, int damage, float unsweptDistance = 0f, NetworkObject shooter = null, float rangeMeters = DefaultRangeMeters,
            float burstMeters = 0f)
        {
            _burstMeters = burstMeters;
            _rangeMeters = rangeMeters;
            _shooter = shooter;
            _side = side;
            _damage = damage;
            _unsweptDistance = unsweptDistance;
        }

        private void TimeManager_OnTick()
        {
            if (!IsServerInitialized)
                return;

            if (base.TimeManager.Tick >= _despawnAtTick)
            {
                /* NetworkBehaviour.Despawn() despawns own NetworkObject with the
                 * default DespawnType.Destroy: destroyed on the server and every
                 * client. No pooling in issue #6 scope. */
                Despawn();
                return;
            }

            /* Flat straight line: RaiderMovement Y-locks facing, so forward.y
             * is 0 and y stays at muzzle height. No finite/magnitude guards are
             * introduced here on purpose - every input is server-authoritative
             * state already sanitized upstream (ADR-0005), never client data.
             * If a guard is ever added, use float.IsFinite (RaiderMovement
             * precedent: Infinity passes bare epsilon comparisons). */
            Vector3 previous = transform.position;
            Vector3 forward = transform.forward;
            float distance = Speed * (float)base.TimeManager.TickDelta;

            /* Segment sweep across the whole tick step (previous -> next), not a
             * sample of the endpoint: casting the segment is what stops the shot
             * tunneling through a collider thinner than 0.4 m of travel. Detection
             * is server-only (ADR-0005); a hit consumes the shot at the surface. */
            if (TryHitAroundShooter(out Vector3 hitPoint, out Health damageable)
                || TrySweepHit(previous - forward * _unsweptDistance, forward, _unsweptDistance + distance, out hitPoint, out damageable))
            {
                /* Damage the target (if any) before despawning, so it reaches
                 * zero on the same tick the shot lands; world-geometry hits carry
                 * no target. */
                if (damageable != null)
                    damageable.ApplyDamageOnServer(_damage, _shooter, -forward);
                if (_burstMeters > 0f)
                    Burst(hitPoint - forward * BurstSetbackMeters, damageable);

                /* Place the server object at the surface/target for its final
                 * tick so the server-truth stop pose is the hit point. Observers
                 * despawn within their interpolation delay of it rather than
                 * rendering this exact pose - the despawn message follows in the
                 * same tick, before NetworkTransform would send it. */
                transform.position = hitPoint;
                Despawn();
                return;
            }

            _unsweptDistance = 0f;
            transform.position = previous + forward * distance;
        }

        /// <summary>
        /// A body broad enough to hold the whole start of the first sweep is not seen by it, since a raycast passes
        /// out of a collider unnoticed. A Raider can walk that deep into a Choir unit, so the first tick also asks
        /// whose body the shooter stands in.
        /// </summary>
        private bool TryHitAroundShooter(out Vector3 hitPoint, out Health damageable)
        {
            hitPoint = default;
            damageable = null;
            if (_unsweptDistance <= 0f || _shooter == null)
                return false;

            hitPoint = new Vector3(_shooter.transform.position.x, transform.position.y, _shooter.transform.position.z);
            int count = Physics.OverlapSphereNonAlloc(
                hitPoint, ShooterProbeMeters, _overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Health health = _overlaps[i].GetComponentInParent<Health>();
                if (IsTarget(health))
                {
                    damageable = health;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Damages every target whose body is within the burst once, except the one the shot struck. World geometry
        /// shields from it, as it does from a shot.
        /// </summary>
        private void Burst(Vector3 center, Health struck)
        {
            int count = Physics.OverlapSphereNonAlloc(
                center, _burstMeters, _burstOverlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            _burstTargets.Clear();
            for (int i = 0; i < count; i++)
            {
                Health health = _burstOverlaps[i].GetComponentInParent<Health>();
                // A body can have several colliders.
                if (IsTarget(health) && health != struck)
                    _burstTargets.Add(health);
            }

            foreach (Health health in _burstTargets)
            {
                Vector3 position = health.transform.position;
                Vector3 from = center - position;
                from.y = 0f;
                if (ChoirSenses.HasLineOfSight(position, position + from))
                    health.ApplyDamageOnServer(_damage, _shooter, from);
            }
        }

        /// <summary>An opposite-side damageable of this server.</summary>
        private bool IsTarget(Health health) =>
            health != null && health.NetworkManager == base.NetworkManager && health.IsServerInitialized && health.Side != _side;

        /// <summary>
        /// Nearest CONSUMING hit along the segment - the first surface that stops
        /// the shot. World geometry (non-networked colliders: floor, walls,
        /// obstacles) stops it with no target. A Health of the OPPOSITE side (a
        /// hostile-side damageable) stops it AND is returned via <paramref
        /// name="damageable"/> for damage. Same-side Health and every other
        /// networked body (other projectiles) are skipped, so a shot passes through
        /// its own side - friendly fire off - and still sees a target standing
        /// behind a friendly Raider within the segment.
        /// Server-only. Non-static because it reads the instance's _side.
        /// </summary>
        private bool TrySweepHit(Vector3 origin, Vector3 direction, float distance, out Vector3 hitPoint, out Health damageable)
        {
            hitPoint = default;
            damageable = null;
            if (distance <= 0f)
                return false;

            int count = Physics.RaycastNonAlloc(
                origin, direction, _sweepHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float nearest = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _sweepHits[i];
                // RaycastNonAlloc fills the buffer unsorted; select the closest consuming hit ourselves.
                if (hit.distance >= nearest)
                    continue;

                Health health = hit.collider.GetComponentInParent<Health>();
                if (health != null)
                {
                    /* Only bodies of THIS server count. Every in-process peer
                     * (PlayMode harness: server + clients in one physics scene)
                     * has its own copy of each Raider at the same pose; a
                     * client copy cannot take server damage, so letting it
                     * consume the shot would swallow the hit. In a real build
                     * the server sees only its own copies, so this is a no-op. */
                    if (!IsTarget(health))
                        continue;   // another peer's copy, or the same side (friendly fire off)

                    // Opposite-side damageable: consumes the shot AND takes damage.
                    nearest = hit.distance;
                    hitPoint = hit.point;
                    damageable = health;
                    found = true;
                    continue;
                }

                if (hit.collider.GetComponentInParent<NetworkObject>() != null)
                    continue;   // networked but carries no Health (a stray projectile) - pass through

                // Non-networked collider: world geometry - consumes the shot, no damage.
                nearest = hit.distance;
                hitPoint = hit.point;
                damageable = null;
                found = true;
            }

            return found;
        }
    }
}
