using LightRaiders.Core;
using LightRaiders.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LightRaiders.Tests
{
    /// <summary>Checks the committed prefabs for facts that no other test states as plain numbers.</summary>
    public sealed class GeneratedPrefabTests
    {
        [TestCase(SessionAssetPaths.RaiderPrefab, 50, 100)]
        [TestCase(SessionAssetPaths.PowerPrefab, 0, 100)]
        public void Prefab_HasItsOwnMaximumShieldAndHealth(string path, int shield, int health)
        {
            Health prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<Health>();

            Assert.That(prefab.MaxShield, Is.EqualTo(shield));
            Assert.That(prefab.MaxHealth, Is.EqualTo(health));
        }

        [Test]
        public void Power_IsMarkedAsAChoirUnitOfItsRank()
        {
            GameObject power = AssetDatabase.LoadAssetAtPath<GameObject>(SessionAssetPaths.PowerPrefab);
            Assert.That(power.GetComponent<ChoirUnit>().Rank, Is.EqualTo(ChoirRank.Power));
        }

        [Test]
        public void Raider_ExcludesTheChoirPhysicsLayer_AndThePowerIsOnIt()
        {
            Assert.That(LayerMask.LayerToName(PhysicsLayers.Choir), Is.EqualTo("Choir"));

            GameObject raider = AssetDatabase.LoadAssetAtPath<GameObject>(SessionAssetPaths.RaiderPrefab);
            Assert.That(raider.GetComponent<CharacterController>().excludeLayers.value, Is.EqualTo(PhysicsLayers.ChoirMask));

            GameObject power = AssetDatabase.LoadAssetAtPath<GameObject>(SessionAssetPaths.PowerPrefab);
            Assert.That(power.GetComponentInChildren<Collider>().gameObject.layer, Is.EqualTo(PhysicsLayers.Choir));
        }
    }
}
