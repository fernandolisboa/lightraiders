using System;
using FishNet.Component.Spawning;
using FishNet.Managing;
using LightRaiders.Editor;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LightRaiders.Tests
{
    /// <summary>Builds the session of every playable scene in memory. The PlayMode tests build one of their own.</summary>
    public sealed class NetworkSessionGeneratorTests
    {
        [Test]
        public void Players_StartInTheFold_AndConnectingSpawnsNobody()
        {
            NetworkManager session = ArenaSceneGenerator.BuildNetworkSession(Array.Empty<Transform>());
            try
            {
                Assert.That(session.GetComponent<FoldService>(), Is.Not.Null);
                Assert.That(session.GetComponent<RaiderRespawner>(), Is.Not.Null);
                Assert.That(session.GetComponent<PlayerSpawner>(), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(session.gameObject);
            }
        }
    }
}
