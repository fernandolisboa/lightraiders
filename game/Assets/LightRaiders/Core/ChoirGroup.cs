using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>What a few Choir units know together: the Raiders any of them noticed, and who hunts whom.</summary>
    public sealed class ChoirGroup
    {
        private readonly Dictionary<int, uint> _lastNoticedTicks = new Dictionary<int, uint>();
        private readonly Dictionary<Hunter, int> _targets = new Dictionary<Hunter, int>();

        internal void Notice(int raiderId, uint tick) => _lastNoticedTicks[raiderId] = tick;

        internal bool Remembers(int raiderId, uint tick, uint memoryTicks) =>
            _lastNoticedTicks.TryGetValue(raiderId, out uint noticed) && tick - noticed <= memoryTicks;

        internal void SetTarget(Hunter hunter, int raiderId) => _targets[hunter] = raiderId;

        internal void ClearTarget(Hunter hunter) => _targets.Remove(hunter);

        internal int CountOthersHunting(int raiderId, Hunter hunter)
        {
            int count = 0;
            foreach (KeyValuePair<Hunter, int> target in _targets)
            {
                if (target.Value == raiderId && target.Key != hunter)
                    count++;
            }

            return count;
        }
    }
}
