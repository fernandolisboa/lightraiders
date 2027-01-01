using FishNet.Object;
using FishNet.Observing;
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
        [TestCase(SessionAssetPaths.ChoristerPrefab, 0, 50)]
        [TestCase(SessionAssetPaths.DominionPrefab, 0, 600)]
        [TestCase(SessionAssetPaths.HeraldPrefab, 0, 75)]
        [TestCase(SessionAssetPaths.ThronePrefab, 0, 3000)]
        public void Prefab_HasItsOwnMaximumShieldAndHealth(string path, int shield, int health)
        {
            Health prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<Health>();

            Assert.That(prefab.MaxShield, Is.EqualTo(shield));
            Assert.That(prefab.MaxHealth, Is.EqualTo(health));
        }

        [TestCase(SessionAssetPaths.PowerPrefab, ChoirRank.Power)]
        [TestCase(SessionAssetPaths.ChoristerPrefab, ChoirRank.Chorister)]
        [TestCase(SessionAssetPaths.DominionPrefab, ChoirRank.Dominion)]
        [TestCase(SessionAssetPaths.HeraldPrefab, ChoirRank.Herald)]
        [TestCase(SessionAssetPaths.ThronePrefab, ChoirRank.Throne)]
        public void Unit_IsMarkedAsAChoirUnitOfItsRank(string path, ChoirRank rank)
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<ChoirUnit>().Rank, Is.EqualTo(rank));
        }

        [TestCase(SessionAssetPaths.PowerPrefab)]
        [TestCase(SessionAssetPaths.ChoristerPrefab)]
        [TestCase(SessionAssetPaths.DominionPrefab)]
        [TestCase(SessionAssetPaths.HeraldPrefab)]
        [TestCase(SessionAssetPaths.ThronePrefab)]
        public void Unit_HasItsOwnHiddenManifestGlow_ThatNoShotCanHit(string path)
        {
            GameObject unit = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Transform glow = (Transform)new SerializedObject(unit.GetComponent<ChoirUnit>()).FindProperty("_manifestGlow").objectReferenceValue;

            Assert.That(glow, Is.Not.Null);
            Assert.That(glow.parent, Is.EqualTo(unit.transform));
            Assert.That(glow.gameObject.activeSelf, Is.False);
            Assert.That(glow.GetComponent<Collider>(), Is.Null);
            Assert.That(glow.GetComponent<Renderer>().sharedMaterial, Is.Not.Null);
        }

        [TestCase(SessionAssetPaths.PowerPrefab)]
        [TestCase(SessionAssetPaths.ChoristerPrefab)]
        [TestCase(SessionAssetPaths.DominionPrefab)]
        [TestCase(SessionAssetPaths.HeraldPrefab)]
        [TestCase(SessionAssetPaths.ThronePrefab)]
        public void Unit_DropsTheChoirRemnantPrefab_AndARaiderCanCarryIt(string path)
        {
            GameObject unit = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Object dropped = new SerializedObject(unit.GetComponent<ChoirUnit>()).FindProperty("_remnantPrefab").objectReferenceValue;
            GameObject remnant = AssetDatabase.LoadAssetAtPath<GameObject>(SessionAssetPaths.ChoirRemnantPrefab);

            Assert.That(dropped, Is.Not.Null);
            Assert.That(dropped, Is.EqualTo(remnant.GetComponent<NetworkObject>()));
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(SessionAssetPaths.RaiderPrefab).GetComponent<RaiderInventory>(), Is.Not.Null);
        }

        [Test]
        public void Raider_StartsItsHealthBeforeTheInventoryThatSizesItsShield()
        {
            NetworkBehaviour[] startOrder = AssetDatabase.LoadAssetAtPath<GameObject>(SessionAssetPaths.RaiderPrefab).GetComponents<NetworkBehaviour>();

            Assert.That(
                System.Array.FindIndex(startOrder, behaviour => behaviour is Health),
                Is.LessThan(System.Array.FindIndex(startOrder, behaviour => behaviour is RaiderInventory)));
        }

        [TestCase(SessionAssetPaths.LootBagPrefab)]
        [TestCase(SessionAssetPaths.LootContainerPrefab)]
        public void Holder_HoldsItems_ForItsLayerAlone(string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            SerializedProperty conditions = new SerializedObject(prefab.GetComponent<NetworkObserver>()).FindProperty("_observerConditions");

            Assert.That(prefab.GetComponent<LootHolder>(), Is.Not.Null);
            Assert.That(conditions.arraySize, Is.EqualTo(1));
            Assert.That(conditions.GetArrayElementAtIndex(0).objectReferenceValue, Is.InstanceOf<LayerCondition>());
        }

        [Test]
        public void LootContainer_HasALidToOpen_AndBlocksNothing()
        {
            GameObject container = AssetDatabase.LoadAssetAtPath<GameObject>(SessionAssetPaths.LootContainerPrefab);
            Object lid = new SerializedObject(container.GetComponent<LootContainer>()).FindProperty("_lid").objectReferenceValue;

            Assert.That(lid, Is.EqualTo(container.transform.Find("Lid").gameObject));
            Assert.That(container.GetComponentInChildren<Collider>(), Is.Null);
        }

        [Test]
        public void Raider_ExcludesTheChoirPhysicsLayer_AndEveryUnitIsOnIt()
        {
            Assert.That(LayerMask.LayerToName(PhysicsLayers.Choir), Is.EqualTo("Choir"));

            GameObject raider = AssetDatabase.LoadAssetAtPath<GameObject>(SessionAssetPaths.RaiderPrefab);
            Assert.That(raider.GetComponent<CharacterController>().excludeLayers.value, Is.EqualTo(PhysicsLayers.ChoirMask));

            foreach (string path in new[] { SessionAssetPaths.PowerPrefab, SessionAssetPaths.ChoristerPrefab, SessionAssetPaths.DominionPrefab, SessionAssetPaths.HeraldPrefab, SessionAssetPaths.ThronePrefab })
            {
                Collider body = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<Collider>();
                Assert.That(body.gameObject.layer, Is.EqualTo(PhysicsLayers.Choir), path);
            }
        }
    }
}
