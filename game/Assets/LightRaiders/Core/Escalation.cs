using System;

namespace LightRaiders.Core
{
    /// <summary>The Escalation of one raid, from 0 to 100. Nothing lowers it.</summary>
    public sealed class Escalation
    {
        private double _elapsedSeconds;
        private int _steps;

        public float Value => (float)Math.Min(ChoirTuning.MaxEscalation,
            _elapsedSeconds * ChoirTuning.TimeRampEscalation / ChoirTuning.TimeRampSeconds + _steps);

        public void Advance(double seconds)
        {
            if (seconds < 0 || double.IsNaN(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, null);

            _elapsedSeconds += seconds;
        }

        public void CallExfil() => _steps += ChoirTuning.ExfilCallStep;

        public void FinishSong() => _steps += ChoirTuning.HeraldSongStep;

        public void DebugJump() => _steps += ChoirTuning.DebugJumpStep;
    }
}
