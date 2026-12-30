using System;

namespace LightRaiders.Core
{
    /// <summary>Where the members of a group stand around its middle: in rows of three, so that it reads as several bodies.</summary>
    public static class GroupFormation
    {
        public const float SpacingMeters = 1.5f;
        /// <summary>How far from its middle the largest group reaches, with the glow of its manifestation.</summary>
        public const float RadiusMeters = 3f;

        private const int RowSize = 3;

        public static (float X, float Z) Offset(int member, int count)
        {
            int rows = (count + RowSize - 1) / RowSize;
            int row = member / RowSize;
            int inRow = Math.Min(RowSize, count - row * RowSize);
            return ((member % RowSize - (inRow - 1) * 0.5f) * SpacingMeters, ((rows - 1) * 0.5f - row) * SpacingMeters);
        }
    }
}
