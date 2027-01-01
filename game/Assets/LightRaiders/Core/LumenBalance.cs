using System;

namespace LightRaiders.Core
{
    /// <summary>The Lumens a player has. Never negative.</summary>
    public sealed class LumenBalance
    {
        public LumenBalance(long amount = 0) => Amount = NotNegative(amount);

        public long Amount { get; private set; }

        public void Earn(long lumens) => Amount = checked(Amount + NotNegative(lumens));

        /// <summary>All or nothing.</summary>
        public bool TrySpend(long lumens)
        {
            if (NotNegative(lumens) > Amount)
                return false;

            Amount -= lumens;
            return true;
        }

        private static long NotNegative(long lumens) =>
            lumens >= 0 ? lumens : throw new ArgumentOutOfRangeException(nameof(lumens), lumens, "Lumens are never negative.");
    }
}
