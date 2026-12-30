using System.Collections.Generic;

namespace LightRaiders.Core
{
    /// <summary>The doors that lead a unit back to the Layer of its route, the next one to take on top.</summary>
    public sealed class WayBack<TDoor> where TDoor : class
    {
        private readonly Stack<TDoor> _doors = new Stack<TDoor>();

        public bool TryPeek(out TDoor next)
        {
            next = _doors.Count > 0 ? _doors.Peek() : null;
            return next != null;
        }

        /// <summary>Call when the unit goes through a door.</summary>
        /// <param name="door">The door it took.</param>
        /// <param name="back">The door on the far side, which leads back.</param>
        /// <param name="isHome">Whether it arrived in the Layer of its route.</param>
        public void Took(TDoor door, TDoor back, bool isHome)
        {
            if (TryPeek(out TDoor next) && next == door)
                _doors.Pop();
            else
                _doors.Push(back);
            if (isHome)
                _doors.Clear();
        }

        public void Clear() => _doors.Clear();
    }
}
