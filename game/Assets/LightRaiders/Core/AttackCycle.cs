namespace LightRaiders.Core
{
    /// <summary>The timing every wind-up attack shares: it winds up, lands, and may not begin again too soon.</summary>
    internal sealed class AttackCycle
    {
        private readonly uint _windUpTicks;
        private readonly uint _periodTicks;
        private uint _nextBeginTick;

        /// <param name="periodSeconds">From the start of one wind-up to the start of the next.</param>
        public AttackCycle(int ticksPerSecond, double windUpSeconds, double periodSeconds)
        {
            _windUpTicks = Ticks.FromSeconds(windUpSeconds, ticksPerSecond);
            _periodTicks = Ticks.FromSeconds(periodSeconds, ticksPerSecond);
        }

        public bool IsWindingUp { get; private set; }
        /// <summary>The tick the latest wind-up began or ended, 0 before the first.</summary>
        public uint StateStartTick { get; private set; }

        public bool TryBegin(uint tick)
        {
            if (IsWindingUp || tick < _nextBeginTick)
                return false;

            _nextBeginTick = tick + _periodTicks;
            IsWindingUp = true;
            StateStartTick = tick;
            return true;
        }

        /// <summary>Ends a wind-up that has run its length. The attack lands when this returns true.</summary>
        public bool TryFinish(uint tick)
        {
            if (!IsWindingUp || tick - StateStartTick < _windUpTicks)
                return false;

            IsWindingUp = false;
            StateStartTick = tick;
            return true;
        }
    }
}
