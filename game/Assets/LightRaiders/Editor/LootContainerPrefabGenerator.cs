using FishNet.Editing;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LightRaiders.Editor
{
    /// <summary>
    /// Builds the graybox loot container prefab (#90): a networked, Layer-scoped crate whose lid goes away once it has
    /// been searched. Collider-free like the other fixtures, so it never blocks movement or a shot. Idempotent and
    /// GUID-stable.
    /// </summary>
    public static class LootContainerPrefabGenerator
    {
        public static void Generate()
        {
            SessionAssetPaths.EnsureAllFolders();

            // Olive, with a pale lid that reads from above: distinct from the amber bag and the orange Hatch.
            Material body = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.LootContainerMaterial, new Color(0.30f, 0.36f, 0.20f));
            Material lidMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.LootContainerLidMaterial, new Color(0.72f, 0.80f, 0.50f));

            GameObject root = new GameObject("LootContainer");
            // NetworkObject FIRST on the root - never rely on FishNet's add-on-demand fallback.
            root.AddComponent<NetworkObject>();
            LayerScopingGenerator.AddLayerScoping(root);
            root.AddComponent<LootHolder>();
            LootContainer container = root.AddComponent<LootContainer>();

            CreateBox(root.transform, "Body", new Vector3(0f, 0.35f, 0f), new Vector3(1.2f, 0.7f, 0.8f), body);
            container.SetLid(CreateBox(root.transform, "Lid", new Vector3(0f, 0.75f, 0f), new Vector3(1.3f, 0.1f, 0.9f), lidMaterial));

            PrefabUtility.SaveAsPrefabAsset(root, SessionAssetPaths.LootContainerPrefab);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            RefreshDefaultPrefabsMenu.RebuildDefaultPrefabs();
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }
    }
}
