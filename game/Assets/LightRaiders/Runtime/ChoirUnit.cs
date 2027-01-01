using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// What every unit of the Choir shares: its rank, how it manifests, its orders (whom it hunts with, and where it
    /// goes until it notices someone), how it uses doors, and what happens when it dies. The server despawns it and,
    /// by rank, leaves a Choir Remnant and a Relic where it fell.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class ChoirUnit : NetworkBehaviour
    {
        /* With the rank's radius, the room a unit needs on the far side of a door, so that it never lands inside
         * a Raider. */
        private const float BodyHeight = 2f;
        private const float MinManifestGlowScale = 0.5f;
        private const float MaxManifestGlowScale = 2.5f;

        private static readonly List<NetworkObject> _inLayer = new List<NetworkObject>();

        [SerializeField]
        private ChoirRank _rank;
        [SerializeField]
        private NetworkObject _remnantPrefab;
        [SerializeField]
        private Transform _manifestGlow;

        /* 0 for a unit that did not manifest. */
        private readonly SyncVar<uint> _manifestStartTick = new();
        private bool _manifests;

        private Health _health;
        private System.Random _random;

        private Patrol _patrol;
        private Vector3 _patrolOffset;
        private bool _seeksRaiders;
        private GuardPost? _guard;
        private int _patrolLayer;
        private readonly WayBack<Door> _wayBack = new WayBack<Door>();
        private readonly List<Vector3> _refugeDoors = new List<Vector3>();

        public ChoirRank Rank => _rank;

        /// <summary>Server only: brought by a song or a wave, so it spends none of the live budget.</summary>
        public bool IsReinforcement { get; private set; }

        /// <summary>A unit that nobody assigned is a group of its own.</summary>
        public ChoirGroup Group { get; private set; } = new ChoirGroup();

        /// <summary>Whether the unit is still appearing: until that ends it neither moves nor attacks.</summary>
        public bool IsManifesting => _manifestStartTick.Value != 0
            && base.TimeManager.Tick < _manifestStartTick.Value + Director.ManifestTicks(base.TimeManager.TickRate);
        /// <summary>Whether this peer is drawing it appear.</summary>
        public bool IsGlowing => _manifestGlow.gameObject.activeSelf;

        /// <summary>
        /// Server only: where the unit is as the Surface sees it. From inside an interior, that is the outer side of
        /// the door it came in by: interiors lie far off the map.
        /// </summary>
        public Vector3 SurfacePosition =>
            LayerMember.ServerLayerOf(this) != LayerMember.Surface && _wayBack.TryPeek(out Door back)
                && back.Linked.LayerId == LayerMember.Surface
                ? back.Linked.transform.position
                : transform.position;

        public void SetRank(ChoirRank rank) => _rank = rank;

        /// <summary>
        /// Call before the unit is spawned. The members of a group share <paramref name="patrol"/>, and
        /// <paramref name="patrolOffset"/> is this one's place in it. Without a patrol the unit stands still until
        /// it notices someone. One that seeks Raiders heads for the nearest in its Layer instead, noticed or not, and
        /// patrols when there is none. With a <paramref name="guard"/> it does neither until that runs out: it walks
        /// there and waits.
        /// </summary>
        public void ServerAssign(ChoirGroup group, Patrol patrol = null, Vector3 patrolOffset = default,
            bool seeksRaiders = false, GuardPost? guard = null)
        {
            Group = group;
            _patrol = patrol;
            _patrolOffset = patrolOffset;
            _seeksRaiders = seeksRaiders;
            _guard = guard;
        }

        /// <summary>Call before the unit is spawned, for it to appear in a glow that everyone can see.</summary>
        public void ServerManifest() => _manifests = true;

        /// <summary>Call before the unit is spawned, for it to stay outside the Director's budget.</summary>
        public void ServerMarkReinforcement() => IsReinforcement = true;

        /// <summary>One tick of what the unit does while it hunts nobody. A unit that a hunt led out of its route's Layer goes back the way it came.</summary>
        public void PatrolStep(NavMeshWalker walker)
        {
            // In another Layer it first has to find its way back, as below.
            if (_guard is GuardPost post && base.TimeManager.Tick < post.UntilTick && LayerMember.ServerLayerOf(this) == _patrolLayer)
            {
                walker.StepToward(new Vector3(post.X, transform.position.y, post.Z) + _patrolOffset);
                return;
            }

            if (_seeksRaiders && TryFindNearestRaider(out Vector3 raider))
            {
                walker.StepToward(raider + _patrolOffset);
                return;
            }

            if (_patrol == null)
                return;

            if (LayerMember.ServerLayerOf(this) == _patrolLayer)
                _patrol.Step(walker, _patrolOffset);
            else if (_wayBack.TryPeek(out Door back))
                Follow(walker, back.transform.position);
        }

        private bool TryFindNearestRaider(out Vector3 nearest)
        {
            nearest = default;
            float nearestSqr = float.PositiveInfinity;
            ChoirSenses.RaidersInLayerOf(this, _inLayer);
            foreach (NetworkObject raider in _inLayer)
            {
                float sqr = (raider.transform.position - transform.position).sqrMagnitude;
                if (sqr >= nearestSqr)
                    continue;
                nearestSqr = sqr;
                nearest = raider.transform.position;
            }

            return nearestSqr < float.PositiveInfinity;
        }

        /// <summary>One tick toward the door at <paramref name="doorPosition"/>, and through it once within reach.</summary>
        public void Follow(NavMeshWalker walker, Vector3 doorPosition)
        {
            Vector3 toDoor = doorPosition - transform.position;
            toDoor.y = 0f;
            Door door = toDoor.sqrMagnitude <= Door.UseRadius * Door.UseRadius ? Door.FindUsable(doorPosition) : null;
            if (door != null)
                TakeDoor(walker, door);
            else
                walker.StepToward(doorPosition);
        }

        /// <summary>One tick away from the doors of Raiders the unit may not follow.</summary>
        public void Retreat(NavMeshWalker walker, IReadOnlyList<PerceivedRaider> doors)
        {
            _refugeDoors.Clear();
            for (int i = 0; i < doors.Count; i++)
                _refugeDoors.Add(transform.position + new Vector3(doors[i].X, 0f, doors[i].Z));
            walker.StepAway(_refugeDoors, ChoirTuning.RefugeMeters);
        }

        private void TakeDoor(NavMeshWalker walker, Door door)
        {
            Door destination = door.Linked;
            // With every slot taken, the unit waits at the door. A Throne does not: a Raider who stands still must not
            // keep it out, and it blocks nobody.
            bool isFree = destination.TryFindArrivalPosition(ChoirTuning.BodyRadiusMeters(_rank), BodyHeight, base.NetworkObject, out Vector3 arrival);
            if (!isFree && _rank != ChoirRank.Throne)
                return;

            transform.SetPositionAndRotation(arrival, Quaternion.LookRotation(destination.transform.forward, Vector3.up));
            walker.Forget();

            _wayBack.Took(door, destination, destination.LayerId == _patrolLayer);

            // After the move, so that whoever starts seeing the unit sees it where it arrived.
            base.NetworkManager.GetComponent<LayerService>().ServerMove(base.NetworkObject, destination.LayerId);
        }

        public override void OnStartServer()
        {
            _random = new System.Random(unchecked(base.ObjectId * 397 ^ (int)base.TimeManager.Tick));
            _health = GetComponent<Health>();
            _health.Died += OnDied;
            _patrolLayer = LayerMember.ServerLayerOf(this);
            _manifestStartTick.Value = _manifests ? base.TimeManager.Tick : 0;
        }

        public override void OnStopServer()
        {
            if (_health != null)
                _health.Died -= OnDied;
            // Pooled instances are reused.
            _wayBack.Clear();
            _manifests = false;
            _guard = null;
            IsReinforcement = false;
        }

        private void Update()
        {
            // Tests mark other objects as units, without a glow.
            if (_manifestGlow == null)
                return;

            bool manifesting = IsSpawned && IsManifesting;
            WindUpGlow.Draw(_manifestGlow, manifesting, manifesting ? base.TimeManager.Tick : 0, _manifestStartTick.Value,
                manifesting ? Director.ManifestTicks(base.TimeManager.TickRate) : 0, MinManifestGlowScale, MaxManifestGlowScale);
        }

        private void OnDied()
        {
            // A reinforcement's points were never spent, so there are none to hold back.
            if (!IsReinforcement && base.NetworkManager.TryGetComponent(out EscalationDirector director))
                director.ServerUnitDied(_rank);
            foreach (ItemStack item in LootRules.Corpse(_rank, _random))
                Drop(item.Id);
            Despawn();
        }

        private void Drop(ItemId item)
        {
            NetworkObject remnant = base.NetworkManager.GetPooledInstantiated(_remnantPrefab, transform.position, Quaternion.identity, true);
            remnant.GetComponent<ChoirRemnant>().ServerInit(item);
            LayerMember.StampBeforeSpawn(remnant, LayerMember.ServerLayerOf(this));
            base.ServerManager.Spawn(remnant);
        }
    }
}
