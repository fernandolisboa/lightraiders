using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>Marks a unit of the Choir and names its rank.</summary>
    public sealed class ChoirUnit : MonoBehaviour
    {
        [SerializeField]
        private ChoirRank _rank;

        public ChoirRank Rank => _rank;

        public void SetRank(ChoirRank rank) => _rank = rank;
    }
}
