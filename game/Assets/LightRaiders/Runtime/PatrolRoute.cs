using UnityEngine;

namespace LightRaiders
{
    /// <summary>A loop the Choir patrols: its children are the waypoints, in order. Generated into map scenes.</summary>
    public sealed class PatrolRoute : MonoBehaviour
    {
        public int WaypointCount => transform.childCount;

        public Vector3 WaypointAt(int index) => transform.GetChild(index % WaypointCount).position;
    }
}
