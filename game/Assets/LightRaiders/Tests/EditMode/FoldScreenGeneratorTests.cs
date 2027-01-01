using System.Linq;
using LightRaiders.Core;
using LightRaiders.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LightRaiders.Tests
{
    /// <summary>Builds the Fold (#92) and its stations (#93) in memory and checks that they are complete and readable.</summary>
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
        [TestCase("_loadoutPanel")]
        public void EveryPart_IsWired(string field)
        {
            Assert.That(_screen.FindProperty(field).objectReferenceValue, Is.Not.Null);
        }

        [TestCase("_panel")]
        [TestCase("_titleLabel")]
        [TestCase("_detailsLabel")]
        [TestCase("_actButton")]
        [TestCase("_actOneButton")]
        [TestCase("_messageLabel")]
        public void EveryPartOfTheStations_IsWired(string field)
        {
            var stations = new SerializedObject(_root.GetComponent<StationScreen>());

            Assert.That(stations.FindProperty(field).objectReferenceValue, Is.Not.Null);
        }

        [Test]
        public void EveryTab_HasAButton_AndEveryRecipeATile()
        {
            SerializedProperty tabs = _screen.FindProperty("_tabButtons");
            Assert.That(tabs.arraySize, Is.EqualTo(System.Enum.GetValues(typeof(FoldTab)).Length));

            var stations = new SerializedObject(_root.GetComponent<StationScreen>());
            Assert.That(
                ScreenChecks.Tiles(stations, "_offerTiles").Distinct().Count(),
                Is.GreaterThanOrEqualTo(Mathf.Max(EconomyTuning.Recipes.Count, EconomyTuning.Offers.Count)));
        }

        [TestCase("Stash")]
        [TestCase("Loadout")]
        [TestCase("Station")]
        public void NoPanel_ReachesUnderTheTabs(string panelName)
        {
            float tabs = ((RectTransform)_root.transform.Find("View/Tabs")).sizeDelta.y;
            float height = ((RectTransform)_root.transform.Find("View/" + panelName)).sizeDelta.y;

            // The panels are centered, and the tabs hang a margin below the top.
            Assert.That(height, Is.LessThanOrEqualTo(1080f - 2f * (20f + tabs)));
        }

        [TestCase("Tabs")]
        [TestCase("Stash")]
        [TestCase("Loadout")]
        [TestCase("Station")]
        public void NothingOverlaps_AndEverythingIsInsideItsPanel(string panelName) => ScreenChecks.AssertReadable(_root, panelName);

        [Test]
        public void TheTwoPanels_FitSideBySide()
        {
            float width = ((RectTransform)_root.transform.Find("View/Stash")).sizeDelta.x + ((RectTransform)_root.transform.Find("View/Loadout")).sizeDelta.x;
            Assert.That(width, Is.LessThan(1920f - 3f * 20f));
        }
    }
}
