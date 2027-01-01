using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using LightRaiders.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace LightRaiders.Tests
{
    /// <summary>
    /// Smoke test for the graybox Matins map (#36). Builds the map in memory with
    /// MatinsGenerator.BuildMap (no scene, no asset writes) and checks the shape
    /// the PRD asks for: counts, Small/Large tags, one Undercroft entrance per
    /// district, every door linked across a Layer boundary, LayerInfo coverage,
    /// and ADR-0008's physical separation between Layers.
    /// </summary>
    public sealed class MatinsLayoutTests
    {
        private MatinsGenerator.Layout _layout;

        [SetUp]
        public void SetUp() => _layout = MatinsGenerator.BuildMap(null);

        [TearDown]
        public void TearDown()
        {
            if (_layout?.Root != null)
                Object.DestroyImmediate(_layout.Root);
        }

        private LayerInfo[] Layers => _layout.Root.GetComponentsInChildren<LayerInfo>(true);
        private Door[] Doors => _layout.Root.GetComponentsInChildren<Door>(true);

        [Test]
        public void Map_HasThreeDistricts_EightTaggedInteriors_AndOneUndercroft()
        {
            District[] districts = _layout.Root.GetComponentsInChildren<District>(true);
            Assert.That(districts.Length, Is.EqualTo(MatinsGenerator.DistrictCount), "District count.");
            Assert.That(districts.Select(d => d.Index), Is.EquivalentTo(Enumerable.Range(0, MatinsGenerator.DistrictCount)), "District indices.");

            LayerInfo[] layers = Layers;
            Assert.That(layers.Select(l => l.LayerId).Distinct().Count(), Is.EqualTo(layers.Length), "Layer ids must be unique.");

            LayerInfo surface = layers.Single(l => l.LayerId == LayerMember.Surface);
            Assert.That(surface.Size, Is.EqualTo(LayerSize.Open));
            LayerInfo undercroft = layers.Single(l => l.LayerId == MatinsGenerator.UndercroftLayer);
            Assert.That(undercroft.Size, Is.EqualTo(LayerSize.Open));

            LayerInfo[] interiors = layers.Where(l => l.Size != LayerSize.Open).ToArray();
            Assert.That(interiors.Length, Is.EqualTo(8), "Phase 2 ships about 8 interiors (PRD #31 Q5).");
            Assert.That(interiors.Any(l => l.Size == LayerSize.Small), "No Small interior.");
            Assert.That(interiors.Any(l => l.Size == LayerSize.Large), "No Large interior.");
            Assert.That(layers.Length, Is.EqualTo(interiors.Length + 2), "Only Surface, Undercroft and interiors expected.");
        }

        [Test]
        public void EveryDoor_IsLinkedBothWays_AcrossALayerBoundary_AndEveryLayerIdHasInfo()
        {
            HashSet<int> infoIds = new HashSet<int>(Layers.Select(l => l.LayerId));
            Door[] doors = Doors;
            Assert.That(doors.Length, Is.GreaterThan(0));

            foreach (Door door in doors)
            {
                Assert.IsNotNull(door.Linked, door.name + " has no linked door.");
                Assert.AreSame(door, door.Linked.Linked, door.name + " is not linked back.");
                Assert.That(door.Linked.LayerId, Is.Not.EqualTo(door.LayerId), door.name + " links into its own Layer.");
                Assert.That(infoIds, Does.Contain(door.LayerId), "Layer " + door.LayerId + " has no LayerInfo.");

                // The door must sit inside the geometry of the Layer it claims.
                LayerInfo owner = door.GetComponentInParent<LayerInfo>();
                Assert.IsNotNull(owner, door.name + " is not under a Layer root.");
                Assert.That(owner.LayerId, Is.EqualTo(door.LayerId), door.name + " claims a Layer it is not built in.");
            }

            foreach (int id in infoIds.Where(id => id != LayerMember.Surface))
                Assert.That(doors.Any(d => d.LayerId == id), "Layer " + id + " is unreachable: it has no door.");
        }

        [Test]
        public void Undercroft_HasExactlyOneEntrancePerDistrict()
        {
            Door[] undercroftDoors = Doors.Where(d => d.LayerId == MatinsGenerator.UndercroftLayer).ToArray();
            Assert.That(undercroftDoors.Length, Is.EqualTo(MatinsGenerator.DistrictCount));

            int[] districtsServed = undercroftDoors
                .Select(d => d.Linked.GetComponentInParent<District>())
                .Select(district => { Assert.IsNotNull(district, "An Undercroft entrance is not in a district."); return district.Index; })
                .ToArray();
            Assert.That(districtsServed, Is.EquivalentTo(Enumerable.Range(0, MatinsGenerator.DistrictCount)),
                "Every district needs its own Undercroft entrance.");
            Assert.That(undercroftDoors.All(d => d.Linked.LayerId == LayerMember.Surface), "Undercroft entrances must open onto the Surface.");
        }

        [Test]
        public void ArrivingThroughADoor_NeverLandsInReachOfAnyDoor()
        {
            /* Anti-bounce: a held interact would otherwise re-trigger a door on
             * arrival. ExitPosition is where the LINKED door sends a Raider. */
            float minimum = Door.UseRadius + 0.25f;
            foreach (Door door in Doors)
            {
                foreach (Door other in Doors)
                {
                    Vector3 offset = other.transform.position - door.ExitPosition;
                    if (Mathf.Abs(offset.y) > Door.UseHeightTolerance)
                        continue;
                    offset.y = 0f;
                    Assert.That(offset.magnitude, Is.GreaterThan(minimum),
                        door.name + " (Layer " + door.LayerId + ") exits within reach of " + other.name + " (Layer " + other.LayerId + ").");
                }
            }
        }

        [Test]
        public void WaygatePair_StandsOnTheSurface_InTwoDifferentDistricts_ClearOfDoors()
        {
            Transform[] posts = _layout.WaygatePosts;
            Assert.That(posts.Length, Is.EqualTo(2));
            Assert.That(posts, Has.All.Not.Null);
            District a = posts[0].GetComponentInParent<District>();
            District b = posts[1].GetComponentInParent<District>();
            Assert.IsNotNull(a);
            Assert.IsNotNull(b);
            Assert.That(a.Index, Is.Not.EqualTo(b.Index), "Both gates in one district.");

            foreach (Transform post in posts)
            {
                Assert.That(post.GetComponentInParent<LayerInfo>().LayerId, Is.EqualTo(LayerMember.Surface));
                Vector3 arrival = post.position + post.forward * Waygate.ExitDistance;
                foreach (Door door in Doors)
                {
                    Vector3 toPost = door.transform.position - post.position;
                    Vector3 toArrival = door.transform.position - arrival;
                    toPost.y = 0f;
                    toArrival.y = 0f;
                    Assert.That(toPost.magnitude, Is.GreaterThan(Door.UseRadius + Waygate.UseRadius), post.name + " overlaps " + door.name + "'s reach.");
                    Assert.That(toArrival.magnitude, Is.GreaterThan(Door.UseRadius + 0.25f), post.name + "'s arrival is in " + door.name + "'s reach.");
                }
            }
        }

        [Test]
        public void TwoExfilSites_OnTheSurface_InDifferentDistricts_ZonesClearOfSpawns()
        {
            Transform[] posts = _layout.ExfilPosts;
            Assert.That(posts.Length, Is.EqualTo(2), "PRD #31: two Exfil sites.");
            Assert.That(posts[0].GetComponentInParent<District>().Index, Is.Not.EqualTo(posts[1].GetComponentInParent<District>().Index));
            foreach (Transform post in posts)
            {
                Assert.That(post.GetComponentInParent<LayerInfo>().LayerId, Is.EqualTo(LayerMember.Surface));
                foreach (Transform spawn in _layout.SpawnPoints)
                {
                    Vector3 offset = spawn.position - post.position;
                    offset.y = 0f;
                    Assert.That(offset.magnitude, Is.GreaterThan(ExfilSite.ZoneRadius), "A spawn point sits inside an Exfil zone.");
                }
            }
        }

        [Test]
        public void TwoToThreeHatches_ClearOfDoorsGatesAndExfilZones()
        {
            Transform[] hatches = _layout.HatchPosts;
            Assert.That(hatches.Length, Is.InRange(2, 3), "PRD #31: two to three Hatches.");
            foreach (Transform hatch in hatches)
            {
                foreach (Door door in Doors)
                {
                    Vector3 offset = door.transform.position - hatch.position;
                    offset.y = 0f;
                    Assert.That(offset.magnitude, Is.GreaterThan(Door.UseRadius + Hatch.ChannelRadius), hatch.name + " is in reach of " + door.name + ".");
                }

                foreach (Transform exfil in _layout.ExfilPosts)
                {
                    Vector3 offset = exfil.position - hatch.position;
                    offset.y = 0f;
                    Assert.That(offset.magnitude, Is.GreaterThan(ExfilSite.ZoneRadius), hatch.name + " sits inside an Exfil zone.");
                }

                foreach (Transform gate in _layout.WaygatePosts)
                {
                    Vector3 offset = gate.position - hatch.position;
                    offset.y = 0f;
                    Assert.That(offset.magnitude, Is.GreaterThan(Waygate.UseRadius + Hatch.ChannelRadius), hatch.name + " is in reach of a Waygate.");
                }
            }
        }

        [Test]
        public void EveryDistrictInteriorAndTheUndercroft_HasItsLootContainers()
        {
            foreach (District district in _layout.Root.GetComponentsInChildren<District>(true))
                Assert.That(_layout.ContainerPosts.Count(post => post.GetComponentInParent<District>() == district), Is.EqualTo(2), district.name);

            foreach (LayerInfo layer in Layers.Where(l => l.LayerId != LayerMember.Surface))
            {
                (int min, int max) = layer.Size == LayerSize.Small ? (1, 2) : layer.Size == LayerSize.Large ? (3, 4) : (3, 3);
                Assert.That(_layout.ContainerPosts.Count(post => LayerOf(post) == layer.LayerId), Is.InRange(min, max), layer.DisplayName);
            }
        }

        [Test]
        public void LootContainers_AreOutOfReachOfDoorsGatesHatchesExfilsAndEachOther()
        {
            const float reach = LootContainer.ChannelRadius;
            Transform[] containers = _layout.ContainerPosts;
            foreach (Transform container in containers)
            {
                AssertClear(container, Doors.Select(door => door.transform), Door.UseRadius + reach);
                AssertClear(container, _layout.WaygatePosts, Waygate.UseRadius + reach);
                AssertClear(container, _layout.HatchPosts, Hatch.ChannelRadius + reach);
                AssertClear(container, _layout.ExfilPosts, ExfilSite.ZoneRadius);
                AssertClear(container, containers.Where(other => other != container), LootHolder.Reach * 2f);
            }
        }

        private static void AssertClear(Transform container, IEnumerable<Transform> others, float distance)
        {
            foreach (Transform other in others)
            {
                Vector3 offset = other.position - container.position;
                offset.y = 0f;
                Assert.That(offset.magnitude, Is.GreaterThan(distance), container.position + " is in reach of " + other.name + ".");
            }
        }

        [Test]
        public void ARaiderCanWalkToEveryLootContainer_FromADoorOrASpawnOfItsLayer()
        {
            BuildNavMesh();
            foreach (Transform container in _layout.ContainerPosts)
            {
                int layer = LayerOf(container);
                Vector3 entry = layer == LayerMember.Surface ? _layout.SpawnPoints[0].position : Doors.First(door => door.LayerId == layer).ExitPosition;
                Assert.That(IsWalkable(container.position), Is.True, container.position + " is not walkable.");
                Assert.That(HasPath(entry, container.position), Is.True, "No way from " + entry + " to " + container.position + ".");
            }
        }

        [Test]
        public void PatrolRoutes_AreOnePerDistrictAndOneInTheUndercroft_AndWalkableAllTheWay()
        {
            PatrolRoute[] routes = _layout.PatrolRoutes;
            Assert.That(routes.Select(LayerOf).Count(layer => layer == MatinsGenerator.UndercroftLayer), Is.EqualTo(1));
            Assert.That(routes.Where(route => LayerOf(route) == LayerMember.Surface).Select(r => r.GetComponentInParent<District>().Index),
                Is.EquivalentTo(Enumerable.Range(0, MatinsGenerator.DistrictCount)));

            BuildNavMesh();
            foreach (PatrolRoute route in routes)
            {
                Assert.That(route.WaypointCount, Is.GreaterThan(1));
                for (int i = 0; i < route.WaypointCount; i++)
                {
                    AssertRoomForAnyGroup(route.WaypointAt(i));
                    Assert.That(HasPath(route.WaypointAt(i), route.WaypointAt(i + 1)), Is.True, "No way from " + route.WaypointAt(i) + " to " + route.WaypointAt(i + 1) + ".");
                }
            }
        }

        [Test]
        public void ManifestPoints_StandOnWalkableGround_WithAWayToTheirRoute_OnTheSurfaceAndInTheUndercroft()
        {
            ManifestPoint[] points = _layout.ManifestPoints;
            Assert.That(points.Select(point => point.LayerId).Distinct(), Is.EquivalentTo(new[] { LayerMember.Surface, MatinsGenerator.UndercroftLayer }));
            Assert.That(points.Where(point => point.LayerId == LayerMember.Surface).Select(point => point.GetComponentInParent<District>().Index).Distinct(),
                Is.EquivalentTo(Enumerable.Range(0, MatinsGenerator.DistrictCount)));

            BuildNavMesh();
            foreach (ManifestPoint point in points)
            {
                AssertRoomForAnyGroup(point.transform.position);
                foreach (Transform waypoint in point.Route.transform)
                {
                    if (waypoint.position != point.transform.position)
                        Assert.That(HasPath(point.transform.position, waypoint.position), Is.True, "No way from " + point.transform.position + " to " + waypoint.position + ".");
                }
            }
        }

        [Test]
        public void ManifestPoints_AlwaysLeaveOneFree_WhereverTheRaidersStand()
        {
            ManifestSite[] sites = _layout.ManifestPoints.Select(point => new ManifestSite(
                point.LayerId, point.LayerId == LayerMember.Surface ? LayerKind.Surface : LayerKind.Undercroft,
                point.transform.position.x, point.transform.position.z)).ToArray();
            ChoirRank[] powers = { ChoirRank.Power };

            List<RaiderPosition> ground = new List<RaiderPosition>();
            for (float x = -58f; x <= 58f; x += 11.6f)
            {
                for (float z = -18f; z <= 18f; z += 9f)
                    ground.Add(new RaiderPosition(LayerMember.Surface, x, z));
            }

            foreach (RaiderPosition alone in ground)
            {
                Assert.That(sites.Any(site => site.Layer == alone.Layer
                    && !ViewRectangle.MayShow(site.X - alone.X, site.Z - alone.Z, GroupFormation.RadiusMeters)), Is.True,
                    "A solo Raider at " + alone.X + ", " + alone.Z + " sees every point.");
            }

            for (int a = 0; a < ground.Count; a++)
            {
                for (int b = a; b < ground.Count; b++)
                {
                    for (int c = b; c < ground.Count; c++)
                    {
                        Director director = new Director(30, new System.Random(1), powers, sites);
                        Assert.That(director.TryManifest(0, 0f, 3, new ChoirRank[0], new[] { ground[a], ground[b], ground[c] }, out _), Is.True,
                            "Raiders at " + ground[a].X + ", " + ground[b].X + " and " + ground[c].X + " stop the Choir from manifesting.");
                    }
                }
            }
        }

        [Test]
        public void NavMesh_CoversTheMapAlone_AndNoPathCrossesLayers()
        {
            // Not part of the map, like a spawned unit.
            Vector3 besideTheRoute = new Vector3(0f, 0f, -3f);
            GameObject stranger = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stranger.transform.position = besideTheRoute;
            stranger.transform.localScale = new Vector3(3f, 4f, 3f);
            try
            {
                BuildNavMesh();
                Assert.That(IsWalkable(besideTheRoute), Is.True, "Something outside the map root became an obstacle.");
            }
            finally
            {
                Object.DestroyImmediate(stranger);
            }

            Vector3 surface = _layout.SpawnPoints[0].position;
            surface.y = 0f;
            Assert.That(HasPath(surface, _layout.SpawnPoints[_layout.SpawnPoints.Length - 1].position), Is.True, "The Surface is not one piece.");
            foreach (LayerInfo layer in Layers.Where(l => l.LayerId != LayerMember.Surface))
            {
                Vector3 inside = layer.transform.position;
                Assert.That(IsWalkable(inside), Is.True, layer.DisplayName + " is not walkable.");
                Assert.That(HasPath(surface, inside), Is.False, "A path leads from the Surface into " + layer.DisplayName + ".");
            }
        }

        private void BuildNavMesh() => _layout.Root.AddComponent<ChoirNavMesh>().Build();

        private static int LayerOf(Component component) => component.GetComponentInParent<LayerInfo>().LayerId;

        private static void AssertRoomForAnyGroup(Vector3 middle)
        {
            foreach (int count in new[] { 1, 2, ChoristerTuning.MinPackSize, ChoristerTuning.MinPackSize + 1, ChoristerTuning.MaxPackSize })
            {
                for (int member = 0; member < count; member++)
                {
                    (float x, float z) = GroupFormation.Offset(member, count);
                    Vector3 place = middle + new Vector3(x, 0f, z);
                    Assert.That(IsWalkable(place), Is.True, place + " is not walkable.");
                }
            }
        }

        private static bool IsWalkable(Vector3 point)
        {
            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 1f, NavMesh.AllAreas))
                return false;
            Vector3 offset = hit.position - point;
            return new Vector2(offset.x, offset.z).magnitude < 0.05f;
        }

        private static bool HasPath(Vector3 from, Vector3 to)
        {
            NavMeshPath path = new NavMeshPath();
            return NavMesh.SamplePosition(from, out NavMeshHit start, 2f, NavMesh.AllAreas)
                && NavMesh.SamplePosition(to, out NavMeshHit end, 2f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)
                && path.status == NavMeshPathStatus.PathComplete;
        }

        [Test]
        public void SpawnPoints_AreOnTheSurface_TwoPerDistrict()
        {
            Assert.That(_layout.SpawnPoints.Length, Is.EqualTo(MatinsGenerator.DistrictCount * 2));
            foreach (Transform spawn in _layout.SpawnPoints)
            {
                Assert.IsNotNull(spawn.GetComponentInParent<District>(), spawn.name + " is not in a district.");
                Assert.That(spawn.GetComponentInParent<LayerInfo>().LayerId, Is.EqualTo(LayerMember.Surface));
            }
        }

        [Test]
        public void LayerGeometry_NeverOverlaps_ByADR0008Margin()
        {
            /* ADR-0008: Layers share one physics scene, so separation is purely
             * spatial. Keep every Layer's footprint far apart, well beyond a shot's
             * reach, so nothing can be seen or hit across a boundary. */
            const float margin = 100f;
            LayerInfo[] layers = Layers;
            Bounds[] bounds = layers.Select(OwnGeometryBounds).ToArray();

            for (int i = 0; i < layers.Length; i++)
            {
                for (int j = i + 1; j < layers.Length; j++)
                {
                    Bounds grown = bounds[i];
                    grown.Expand(margin * 2f);
                    Assert.That(grown.Intersects(bounds[j]), Is.False,
                        layers[i].DisplayName + " and " + layers[j].DisplayName + " are closer than " + margin + " m.");
                }
            }
        }

        /// <summary>Renderer bounds of a Layer root's own geometry (nested Layer roots excluded).</summary>
        private static Bounds OwnGeometryBounds(LayerInfo layer)
        {
            Renderer[] renderers = layer.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.GetComponentInParent<LayerInfo>() == layer)
                .ToArray();
            Assert.That(renderers.Length, Is.GreaterThan(0), layer.DisplayName + " has no geometry.");
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
    }
}
