using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public class RelicRulesTests
    {
        [TestCase(ItemId.None)]
        [TestCase(ItemId.WaygateRelic)]
        [TestCase(ItemId.SilenceRelic)]
        public void AReadyWaygate_StartsItsCooldown_WhateverIsWorn(ItemId worn) =>
            Assert.That(RelicRules.UseWaygate(true, worn), Is.EqualTo(GateUse.StartsCooldown));

        [TestCase(ItemId.None)]
        [TestCase(ItemId.SilenceRelic)]
        public void ACoolingWaygate_RefusesWithoutItsRelic(ItemId worn) =>
            Assert.That(RelicRules.UseWaygate(false, worn), Is.EqualTo(GateUse.Refused));

        [Test]
        public void TheWaygateRelic_PassesACoolingWaygate_LeavingTheCooldown() =>
            Assert.That(RelicRules.UseWaygate(false, ItemId.WaygateRelic), Is.EqualTo(GateUse.LeavesCooldown));

        [TestCase(ItemId.SilenceRelic, true)]
        [TestCase(ItemId.WaygateRelic, false)]
        [TestCase(ItemId.None, false)]
        public void OnlyTheSilenceRelic_SilencesShots(ItemId worn, bool silences) =>
            Assert.That(RelicRules.SilencesShots(worn), Is.EqualTo(silences));
    }
}
