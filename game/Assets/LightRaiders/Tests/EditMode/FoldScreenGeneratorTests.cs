using System.Linq;
using LightRaiders.Core;
using LightRaiders.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LightRaiders.Tests
{
    /// <summary>Builds the Fold (#92) in memory and checks that it is complete and readable.</summary>
    public sealed class FoldScreenGeneratorTests
    {
        private GameObject _root;
        private SerializedObject _screen;

        [SetUp]
        public void SetUp()
        {
            _root = FoldScreenGenerator.Build(null);
            _screen = new SerializedObject(_root.GetComponent<FoldScreen>());
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        [Test]
        public void EverySlot_HasItsOwnTile()
        {
            Assert.That(ScreenChecks.Tiles(_screen, "_stashTiles").Distinct().Count(), Is.EqualTo(FoldScreenGenerator.StashTileCount));
            Assert.That(ScreenChecks.Tiles(_screen, "_slotTiles").Distinct().Count(), Is.EqualTo(InventorySlots.Count));
        }

        [TestCase("_view")]
        [TestCase("_putBackButton")]
        [TestCase("_putBackOneButton")]
        [TestCase("_raidButton")]
        [TestCase("_ownedLabel")]
        [TestCase("_lastRaidLabel")]
        [TestCase("_messageLabel")]
        public void EveryPart_IsWired(string field)
        {
            Assert.That(_screen.FindProperty(field).objectReferenceValue, Is.Not.Null);
        }

        [TestCase("Stash")]
        [TestCase("Loadout")]
        public void NothingOverlaps_AndEverythingIsInsideItsPanel(string panelName) => ScreenChecks.AssertReadable(_root, panelName);

        [Test]
        public void TheTwoPanels_FitSideBySide()
        {
            float width = ((RectTransform)_root.transform.Find("View/Stash")).sizeDelta.x + ((RectTransform)_root.transform.Find("View/Loadout")).sizeDelta.x;
            Assert.That(width, Is.LessThan(1920f - 3f * 20f));
        }
    }
}
