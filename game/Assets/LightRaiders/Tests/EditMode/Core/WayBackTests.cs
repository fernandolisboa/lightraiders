using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class WayBackTests
    {
        /* Each pair is the two sides of one doorway. */
        private const string Out = "surface side of the room", Room = "room side of the room";
        private const string Down = "surface side of the tunnel", Tunnel = "tunnel side of the tunnel";

        private static string Next(WayBack<string> way) => way.TryPeek(out string door) ? door : null;

        [Test]
        public void GoingIn_TheWayBackIsTheDoorOnTheFarSide_AndComingHomeEmptiesIt()
        {
            var way = new WayBack<string>();
            Assert.That(Next(way), Is.Null);

            way.Took(Out, Room, isHome: false);
            Assert.That(Next(way), Is.EqualTo(Room));

            way.Took(Room, Out, isHome: true);
            Assert.That(Next(way), Is.Null);
        }

        [Test]
        public void SeveralDoors_AreRetracedLastFirst()
        {
            var way = new WayBack<string>();
            way.Took(Out, Room, isHome: false);
            way.Took(Down, Tunnel, isHome: false);
            Assert.That(Next(way), Is.EqualTo(Tunnel));

            way.Took(Tunnel, Down, isHome: false);
            Assert.That(Next(way), Is.EqualTo(Room));
        }

        [Test]
        public void ComingHomeByAnotherDoor_ForgetsTheRest()
        {
            var way = new WayBack<string>();
            way.Took(Out, Room, isHome: false);

            way.Took(Down, Tunnel, isHome: true);

            Assert.That(Next(way), Is.Null);
        }
    }
}
