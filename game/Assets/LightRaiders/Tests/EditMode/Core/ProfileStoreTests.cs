using System;
using System.IO;
using System.Linq;
using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class ProfileStoreTests
    {
        private static readonly Guid Ana = new Guid("11111111-1111-1111-1111-111111111111");
        private static readonly Guid Bia = new Guid("22222222-2222-2222-2222-222222222222");
        private static readonly ItemStack Smg = new ItemStack(ItemId.Smg, rounds: 17);
        private static readonly ItemStack Scrap = new ItemStack(ItemId.Scrap, 23);

        private string _folder;
        private FileProfileStore _store;

        private string AnasFile => Path.Combine(_folder, Ana.ToString("N") + ".xml");

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "lightraiders-" + Guid.NewGuid().ToString("N"));
            _store = new FileProfileStore(_folder);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }

        private static Profile Owning(long lumens, params ItemStack[] stacks)
        {
            var profile = new Profile();
            profile.Lumens.Earn(lumens);
            foreach (ItemStack stack in stacks)
                profile.Stash.Add(stack);
            return profile;
        }

        private static void StartWith(Profile profile, ItemStack weapon)
        {
            Assert.That(Inventory.TryRestore(new[] { weapon }, out Inventory loadout), Is.True);
            Assert.That(profile.StartRaid(loadout, out _), Is.EqualTo(RaidRefusal.None));
        }

        private Profile LoadAna()
        {
            LoadedProfile loaded = _store.Load(Ana);
            Assert.That(loaded.Problem, Is.EqualTo(ProfileProblem.None));
            Assert.That(loaded.KeptAt, Is.Null);
            return loaded.Profile;
        }

        private static void AssertEqual(Profile actual, Profile expected)
        {
            Assert.That(actual.Stash.Slots, Is.EqualTo(expected.Stash.Slots));
            Assert.That(actual.Lumens.Amount, Is.EqualTo(expected.Lumens.Amount));
            Assert.That(actual.RaidsStarted, Is.EqualTo(expected.RaidsStarted));
            Assert.That(actual.Brought, Is.EqualTo(expected.Brought));
        }

        [Test]
        public void AnUnknownPlayer_GetsANewProfile()
        {
            AssertEqual(LoadAna(), new Profile());
        }

        [Test]
        public void SaveAndLoad_GiveBackAnEqualProfile()
        {
            Profile profile = Owning(120, ItemCatalog.All.Select(item => new ItemStack(item.Id, item.StackSize, item.Magazine)).ToArray());
            profile.Stash.Add(Scrap);
            StartWith(profile, new ItemStack(ItemId.Shotgun, rounds: 6));
            profile.FinishRaid(RaidResult.ConnectionLost(1));

            _store.Save(Ana, profile);

            AssertEqual(LoadAna(), profile);
        }

        [Test]
        public void ASecondSave_ReplacesTheFirst_AndLeavesOneFile()
        {
            _store.Save(Ana, Owning(1, Smg));
            _store.Save(Ana, Owning(2, Scrap));

            AssertEqual(LoadAna(), Owning(2, Scrap));
            Assert.That(Directory.GetFiles(_folder), Is.EqualTo(new[] { AnasFile }));
        }

        [Test]
        public void AProfileLoadedWithARaidInProgress_GetsBackWhatWasBrought()
        {
            Profile profile = Owning(0, Smg, Scrap);
            StartWith(profile, Smg);
            _store.Save(Ana, profile);

            Profile loaded = LoadAna();

            Assert.That(loaded.IsInRaid, Is.False);
            Assert.That(loaded.Stash.Slots, Is.EquivalentTo(Owning(0, Smg, Scrap).Stash.Slots));
            Assert.That(loaded.RaidsStarted, Is.EqualTo(1));
            AssertEqual(LoadAna(), loaded);
            Assert.That(loaded.FinishRaid(RaidResult.ConnectionLost(1)), Is.False, "a result from before the crash");
        }

        [Test]
        public void TwoPlayers_NeverSeeOrChangeEachOthersProfile()
        {
            _store.Save(Ana, Owning(1, Smg));
            _store.Save(Bia, Owning(2, Scrap));
            Profile anas = LoadAna();
            anas.Stash.TryTake(Smg);
            _store.Save(Ana, anas);

            AssertEqual(_store.Load(Bia).Profile, Owning(2, Scrap));
            AssertEqual(LoadAna(), Owning(1));
        }

        [Test]
        public void APlayerWithoutAnId_IsRefused()
        {
            Assert.That(() => _store.Load(Guid.Empty), Throws.ArgumentException);
            Assert.That(() => _store.Save(Guid.Empty, new Profile()), Throws.ArgumentException);
        }

        [TestCase("")]
        [TestCase("\0\0\0\0")]
        [TestCase("<profile version=\"1\" lumens=\"1\" raidsStarted=\"0\"><stash>")]
        [TestCase("<profile lumens=\"1\" raidsStarted=\"0\"><stash /></profile>")]
        [TestCase("<profile version=\"0\" lumens=\"1\" raidsStarted=\"0\"><stash /></profile>")]
        [TestCase("<other version=\"1\" lumens=\"1\" raidsStarted=\"0\"><stash /></other>")]
        [TestCase("<profile version=\"1\" raidsStarted=\"0\"><stash /></profile>")]
        [TestCase("<profile version=\"1\" lumens=\"-1\" raidsStarted=\"0\"><stash /></profile>")]
        [TestCase("<profile version=\"1\" lumens=\"x\" raidsStarted=\"0\"><stash /></profile>")]
        [TestCase("<profile version=\"1\" lumens=\"1\" raidsStarted=\"-1\"><stash /></profile>")]
        [TestCase("<profile version=\"1\" lumens=\"1\" raidsStarted=\"0\" />")]
        [TestCase("<profile version=\"1\" lumens=\"1\" raidsStarted=\"0\"><stash><item id=\"6\" count=\"1\" /></stash></profile>")]
        [TestCase("<profile version=\"1\" lumens=\"1\" raidsStarted=\"0\"><stash><item id=\"257\" count=\"1\" /></stash></profile>")]
        [TestCase("<profile version=\"1\" lumens=\"1\" raidsStarted=\"0\"><stash><item id=\"1\" count=\"0\" /></stash></profile>")]
        [TestCase("<profile version=\"1\" lumens=\"1\" raidsStarted=\"1\"><stash /><brought><item id=\"1\" /></brought></profile>")]
        [TestCase("<profile version=\"1\" lumens=\"1\" raidsStarted=\"0\"><stash><item id=\"23\" count=\"2147483647\" /></stash></profile>")]
        [TestCase("<profile version=\"1\" lumens=\"1\" raidsStarted=\"0\"><stash><itm id=\"1\" count=\"1\" /></stash></profile>")]
        [TestCase("<profile version=\"1\" lumens=\"1\" raidsStarted=\"0\"><stash>,item id=\"1\" count=\"1\" /></stash></profile>")]
        [TestCase("<profile version=\"1\" lumens=\"1\" raidsStarted=\"0\"><stash /><brougt><item id=\"1\" count=\"1\" /></brougt></profile>")]
        [TestCase("<profile version=\"1\" lumens=\"1\" raidsStarted=\"0\"><stash /><stash><item id=\"1\" count=\"1\" /></stash></profile>")]
        public void ADamagedFile_IsKeptAsideAndReported(string text)
        {
            AssertKeptAside(text, ProfileProblem.Damaged);
        }

        [Test]
        public void ANewerVersionFile_IsKeptAsideAndReported()
        {
            AssertKeptAside("<profile version=\"2\"><somethingNew /></profile>", ProfileProblem.NewerVersion);
        }

        private void AssertKeptAside(string text, ProfileProblem problem)
        {
            Directory.CreateDirectory(_folder);

            // Twice, so that the second one does not overwrite the first.
            string[] kept = new string[2];
            for (int i = 0; i < 2; i++)
            {
                File.WriteAllText(AnasFile, text);
                LoadedProfile loaded = _store.Load(Ana);
                Assert.That(loaded.Problem, Is.EqualTo(problem));
                AssertEqual(loaded.Profile, new Profile());
                kept[i] = loaded.KeptAt;
                _store.Save(Ana, loaded.Profile);
            }

            Assert.That(kept[0], Is.Not.EqualTo(kept[1]));
            foreach (string path in kept)
                Assert.That(File.ReadAllText(path), Is.EqualTo(text));
        }

        [Test]
        public void AFileThatCannotBeRead_IsNotTakenForANewPlayer()
        {
            Directory.CreateDirectory(AnasFile);

            Assert.That(() => _store.Load(Ana), Throws.InstanceOf<UnauthorizedAccessException>());
        }

        [Test]
        public void ACrashWhileWriting_KeepsTheLastSave()
        {
            _store.Save(Ana, Owning(1, Smg));
            File.WriteAllText(AnasFile + ".tmp", "<profile version=\"1\" lum");

            AssertEqual(LoadAna(), Owning(1, Smg));
            _store.Save(Ana, Owning(2, Scrap));
            AssertEqual(LoadAna(), Owning(2, Scrap));
        }

        [Test]
        public void ASaveThatCannotBeWritten_KeepsTheLastOne()
        {
            _store.Save(Ana, Owning(1, Smg));
            Directory.CreateDirectory(AnasFile + ".tmp");

            Assert.That(() => _store.Save(Ana, Owning(2, Scrap)), Throws.InstanceOf<UnauthorizedAccessException>());

            AssertEqual(LoadAna(), Owning(1, Smg));
        }

        [Test]
        public void ACrashBetweenRemovingTheOldFileAndNamingTheNew_LosesNothing()
        {
            _store.Save(Ana, Owning(1, Smg));
            File.Move(AnasFile, AnasFile + ".tmp");

            AssertEqual(LoadAna(), Owning(1, Smg));
            AssertEqual(LoadAna(), Owning(1, Smg));
        }

        [Test]
        public void ASaveFromBeforeATuningChange_KeepsItsItems()
        {
            const string text = "<profile version=\"1\" lumens=\"0\" raidsStarted=\"0\"><stash>"
                + "<item id=\"1\" count=\"25\" /><item id=\"41\" count=\"1\" rounds=\"99\" /></stash></profile>";

            Assert.That(ProfileFormat.Read(text, out Profile profile), Is.EqualTo(ProfileProblem.None));

            Assert.That(profile.Stash.CountOf(ItemId.Scrap), Is.EqualTo(25));
            Assert.That(profile.Stash.Slots.Count, Is.EqualTo(4));
            Assert.That(profile.Stash.Slots[3], Is.EqualTo(new ItemStack(ItemId.Smg, rounds: 30)));
        }

        [Test]
        public void TheFileFormat_NeverChangesWithinAVersion()
        {
            Profile profile = Owning(120, Smg, Scrap);
            StartWith(profile, Smg);

            string text = ProfileFormat.Write(profile).Replace("\r", "");

            Assert.That(ProfileFormat.Version, Is.EqualTo(1));
            Assert.That(text, Is.EqualTo(
                "<profile version=\"1\" lumens=\"120\" raidsStarted=\"1\">\n"
                + "  <stash>\n    <item id=\"1\" count=\"10\" />\n    <item id=\"1\" count=\"10\" />\n    <item id=\"1\" count=\"3\" />\n  </stash>\n"
                + "  <brought>\n    <item id=\"41\" count=\"1\" rounds=\"17\" />\n  </brought>\n</profile>"));
        }
    }
}
