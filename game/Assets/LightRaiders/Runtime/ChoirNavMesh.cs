using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace LightRaiders
{
    /// <summary>
    /// The ground the Choir can walk on, built from the colliders below this map root when the server starts, so
    /// there is no baked asset to regenerate. Only the map's own children count: spawned units and Raiders are
    /// scene roots, and would otherwise become obstacles that never move.
    /// </summary>
    [RequireComponent(typeof(NavMeshSurface))]
    public sealed class ChoirNavMesh : ServerStartBehaviour
    {
        protected override void OnServerStarted() => Build();

        public void Build()
        {
            NavMeshSurface surface = GetComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }
    }
}
