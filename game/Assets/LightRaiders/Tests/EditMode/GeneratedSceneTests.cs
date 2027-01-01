using System.Linq;
using LightRaiders.Editor;
using NUnit.Framework;
using UnityEditor;

namespace LightRaiders.Tests
{
    /// <summary>Checks the committed scenes, which are what a build contains. They need a GenerateAll after every change.</summary>
    public sealed class GeneratedSceneTests
    {
        [TestCase(SessionAssetPaths.BootstrapArenaScene)]
        [TestCase(SessionAssetPaths.MatinsScene)]
        public void Scene_StartsInTheFold_AndSpawnsNobodyOnConnect(string path)
        {
            string[] uses = AssetDatabase.GetDependencies(path, recursive: false).Select(System.IO.Path.GetFileName).ToArray();

            Assert.That(uses, Does.Contain("FoldService.cs"));
            Assert.That(uses, Does.Contain("FoldClient.cs"));
            Assert.That(uses, Does.Contain("FoldScreen.cs"));
            Assert.That(uses, Does.Contain("RaiderRespawner.cs"));
            Assert.That(uses, Does.Not.Contain("PlayerSpawner.cs"));
        }
    }
}
