using System;
using NUnit.Framework;
using UnityEngine;

namespace LightRaiders.Tests
{
    public sealed class PlayerIdentityTests
    {
        private const string Key = "LightRaiders.Tests.PlayerId";

        [SetUp]
        [TearDown]
        public void Forget() => PlayerPrefs.DeleteKey(Key);

        /// <summary>A player with another id after a restart would find an empty Stash.</summary>
        [Test]
        public void Load_MakesAnIdOnce_AndKeepsIt()
        {
            Guid first = PlayerIdentity.Load(Key);

            Assert.That(first, Is.Not.EqualTo(Guid.Empty));
            Assert.That(PlayerPrefs.GetString(Key), Is.EqualTo(first.ToString("N")));
            Assert.That(PlayerIdentity.Load(Key), Is.EqualTo(first));
        }

        [TestCase("not an id")]
        [TestCase("00000000000000000000000000000000")]
        public void Load_ReplacesWhatIsNoId(string stored)
        {
            PlayerPrefs.SetString(Key, stored);

            Guid id = PlayerIdentity.Load(Key);

            Assert.That(id, Is.Not.EqualTo(Guid.Empty));
            Assert.That(PlayerIdentity.Load(Key), Is.EqualTo(id));
        }
    }
}
