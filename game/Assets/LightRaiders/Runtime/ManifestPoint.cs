using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// A place where the Choir may manifest, with the route a group patrols from there. Generated into map scenes,
    /// under the Layer it stands in.
    /// </summary>
    public sealed class ManifestPoint : MonoBehaviour
    {
        [SerializeField]
        private PatrolRoute _route;

        public PatrolRoute Route => _route;

        public int LayerId => GetComponentInParent<LayerInfo>().LayerId;

        public void Configure(PatrolRoute route) => _route = route;
    }
}
