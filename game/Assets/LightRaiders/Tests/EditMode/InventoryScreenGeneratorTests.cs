using System.Linq;
using LightRaiders.Core;
using LightRaiders.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LightRaiders.Tests
{
    /// <summary>Builds the in-raid inventory screen (#89) in memory and checks that it is complete and readable.</summary>
    public sealed class InventoryScreenGeneratorTests
    {
        private GameObject _root;
        private SerializedObject _screen;

        [SetUp]
        public void SetUp()
        {
            _root = InventoryScreenGenerator.Build(null);
            _screen = new SerializedObject(_root.GetComponent<InventoryScreen>());
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        [Test]
        public void EverySlot_HasItsOwnTile()
        {
            Assert.That(Tiles("_slotTiles").Distinct().Count(), Is.EqualTo(InventorySlots.Count));
            Assert.That(Tiles("_lootTiles").Distinct().Count(), Is.EqualTo(InventoryScreenGenerator.LootTileCount));
        }

        [TestCase("_actions")]
        [TestCase("_view")]
        [TestCase("_lootView")]
        [TestCase("_equipButton")]
        [TestCase("_dropButton")]
        [TestCase("_dropOneButton")]
        [TestCase("_messageLabel")]
        public void EveryPart_IsWired(string field)
        {
            Assert.That(_screen.FindProperty(field).objectReferenceValue, Is.Not.Null);
        }

        [Test]
        public void TheView_StartsHidden()
        {
            Assert.That(((GameObject)_screen.FindProperty("_view").objectReferenceValue).activeSelf, Is.False);
        }

        [TestCase("Inventory")]
        [TestCase("Loot")]
        public void NothingOverlaps_AndEverythingIsInsideItsPanel(string panelName) => ScreenChecks.AssertReadable(_root, panelName);

        private ItemTile[] Tiles(string field) => ScreenChecks.Tiles(_screen, field);
    }
}
