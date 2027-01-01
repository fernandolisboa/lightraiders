using UnityEditor;

namespace LightRaiders.Editor
{
    /// <summary>
    /// Central asset-path constants for generated session assets, plus folder helpers.
    /// </summary>
    public static class SessionAssetPaths
    {
        public const string RootFolder = "Assets/LightRaiders";
        public const string PrefabsFolder = RootFolder + "/Prefabs";
        public const string ScenesFolder = RootFolder + "/Scenes";
        public const string MaterialsFolder = RootFolder + "/Materials";
        public const string ObserversFolder = RootFolder + "/Observers";

        public const string RaiderPrefab = PrefabsFolder + "/Raider.prefab";
        public const string ProjectilePrefab = PrefabsFolder + "/Projectile.prefab";
        public const string DummyTargetPrefab = PrefabsFolder + "/DummyTarget.prefab";
        public const string PowerPrefab = PrefabsFolder + "/Power.prefab";
        public const string ChoristerPrefab = PrefabsFolder + "/Chorister.prefab";
        public const string DominionPrefab = PrefabsFolder + "/Dominion.prefab";
        public const string HeraldPrefab = PrefabsFolder + "/Herald.prefab";
        public const string ThronePrefab = PrefabsFolder + "/Throne.prefab";
        public const string LootBagPrefab = PrefabsFolder + "/LootBag.prefab";
        public const string LootContainerPrefab = PrefabsFolder + "/LootContainer.prefab";
        public const string ChoirRemnantPrefab = PrefabsFolder + "/ChoirRemnant.prefab";
        public const string WaygatePrefab = PrefabsFolder + "/Waygate.prefab";
        public const string ExfilSitePrefab = PrefabsFolder + "/ExfilSite.prefab";
        public const string HatchPrefab = PrefabsFolder + "/Hatch.prefab";
        public const string LayerConditionAsset = ObserversFolder + "/LayerCondition.asset";
        public const string BootstrapArenaScene = ScenesFolder + "/BootstrapArena.unity";
        public const string MatinsScene = ScenesFolder + "/Matins.unity";
        public const string RaiderMaterial = MaterialsFolder + "/Raider.mat";
        public const string AimIndicatorMaterial = MaterialsFolder + "/AimIndicator.mat";
        public const string ProjectileMaterial = MaterialsFolder + "/Projectile.mat";
        public const string DummyTargetMaterial = MaterialsFolder + "/DummyTarget.mat";
        public const string PowerMaterial = MaterialsFolder + "/Power.mat";
        public const string PowerGlowMaterial = MaterialsFolder + "/PowerGlow.mat";
        public const string ChoristerMaterial = MaterialsFolder + "/Chorister.mat";
        public const string ChoristerGlowMaterial = MaterialsFolder + "/ChoristerGlow.mat";
        public const string DominionMaterial = MaterialsFolder + "/Dominion.mat";
        public const string DominionWeakPointMaterial = MaterialsFolder + "/DominionWeakPoint.mat";
        public const string DominionBeamMaterial = MaterialsFolder + "/DominionBeam.mat";
        public const string DominionPlateSparkMaterial = MaterialsFolder + "/DominionPlateSpark.mat";
        public const string HeraldMaterial = MaterialsFolder + "/Herald.mat";
        public const string HeraldGlowMaterial = MaterialsFolder + "/HeraldGlow.mat";
        public const string ThroneMaterial = MaterialsFolder + "/Throne.mat";
        public const string ThroneRingMaterial = MaterialsFolder + "/ThroneRing.mat";
        public const string LootBagMaterial = MaterialsFolder + "/LootBag.mat";
        public const string LootContainerMaterial = MaterialsFolder + "/LootContainer.mat";
        public const string LootContainerLidMaterial = MaterialsFolder + "/LootContainerLid.mat";
        public const string ChoirRemnantMaterial = MaterialsFolder + "/ChoirRemnant.mat";
        public const string ArenaFloorMaterial = MaterialsFolder + "/ArenaFloor.mat";
        public const string ArenaObstacleMaterial = MaterialsFolder + "/ArenaObstacle.mat";
        public const string MatinsBuildingMaterial = MaterialsFolder + "/MatinsBuilding.mat";
        public const string MatinsInteriorMaterial = MaterialsFolder + "/MatinsInterior.mat";
        public const string MatinsUndercroftMaterial = MaterialsFolder + "/MatinsUndercroft.mat";
        public const string WaygateMaterial = MaterialsFolder + "/Waygate.mat";
        public const string ExfilZoneMaterial = MaterialsFolder + "/ExfilZone.mat";
        public const string HatchMaterial = MaterialsFolder + "/Hatch.mat";
        public const string MatinsDoorMaterial = MaterialsFolder + "/MatinsDoor.mat";
        public const string HealthBarBackgroundMaterial = MaterialsFolder + "/HealthBarBackground.mat";
        public const string HealthBarFillMaterial = MaterialsFolder + "/HealthBarFill.mat";

        /// <summary>
        /// FishNet's generated prefab collection; its default location is project-wide.
        /// </summary>
        public const string DefaultPrefabObjects = "Assets/DefaultPrefabObjects.asset";

        /// <summary>
        /// Project-wide Input System action asset created by the Unity template.
        /// </summary>
        public const string InputActions = "Assets/InputSystem_Actions.inputactions";

        /// <summary>
        /// Creates the folder under parent if it does not already exist.
        /// </summary>
        public static void EnsureFolder(string parent, string name)
        {
            string path = parent + "/" + name;
            if (!AssetDatabase.IsValidFolder(path))
                AssetDatabase.CreateFolder(parent, name);
        }

        /// <summary>
        /// Ensures every folder used by the session asset generators exists.
        /// </summary>
        public static void EnsureAllFolders()
        {
            EnsureFolder("Assets", "LightRaiders");
            EnsureFolder(RootFolder, "Prefabs");
            EnsureFolder(RootFolder, "Scenes");
            EnsureFolder(RootFolder, "Materials");
            EnsureFolder(RootFolder, "Observers");
        }
    }
}
