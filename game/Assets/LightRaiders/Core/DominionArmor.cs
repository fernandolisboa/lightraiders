using System;

namespace LightRaiders.Core
{
    public enum HitKind : byte
    {
        Plate,
        WeakPoint
    }

    /// <summary>
    /// The plate arcs of the Dominion (#61). What a shot strikes depends only on the direction it came from, because
    /// every shot flies at the same height: the spine from behind, the chest core from the front while it charges or
    /// fires, plate from everywhere else.
    /// </summary>
    public static class DominionArmor
    {
        private static readonly double SpineCosine = Cosine(DominionTuning.SpineHalfAngleDegrees);
        private static readonly double CoreCosine = Cosine(DominionTuning.CoreHalfAngleDegrees);

        /// <param name="facingX">Where the Dominion faces.</param>
        /// <param name="fromX">The direction the hit came from, as seen from the Dominion. Not zero.</param>
        public static HitKind Strike(float facingX, float facingZ, float fromX, float fromZ, bool isCoreExposed)
        {
            double lengths = Math.Sqrt((facingX * facingX + facingZ * facingZ) * (double)(fromX * fromX + fromZ * fromZ));
            double cosine = (facingX * fromX + facingZ * fromZ) / lengths;

            bool struckSpine = cosine <= -SpineCosine;
            bool struckCore = isCoreExposed && cosine >= CoreCosine;
            return struckSpine || struckCore ? HitKind.WeakPoint : HitKind.Plate;
        }

        /// <summary>How much of a hit gets through.</summary>
        public static int Damage(int amount, HitKind kind)
        {
            float factor = kind == HitKind.WeakPoint ? DominionTuning.WeakPointDamageFactor : DominionTuning.PlateDamageFactor;
            return (int)Math.Round(amount * factor);
        }

        private static double Cosine(float degrees) => Math.Cos(degrees * Math.PI / 180);
    }
}
