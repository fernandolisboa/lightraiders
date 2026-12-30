using FishNet.Editing;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LightRaiders.Editor
{
    /// <summary>
    /// Builds the graybox Choir Remnant (#64): a small violet orb on the floor. No collider (the server collects
    /// it by distance) and no NetworkTransform (it never moves).
    /// </summary>
    public static class ChoirRemnantPrefabGenerator
    {
        public static void Generate()
        {
            SessionAssetPaths.EnsureAllFolders();

            // Violet: distinct from the loot bag's amber, the bolts' yellow and the Raider's teal.
            Material material = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.ChoirRemnantMaterial, new Color(0.72f, 0.52f, 0.95f));

            GameObject root = new GameObject("ChoirRemnant");
            // NetworkObject FIRST on the root - never rely on FishNet's add-on-demand fallback.
            root.AddComponent<NetworkObject>();
            root.AddComponent<ChoirRemnant>();
            // Layer-scoped (ADR-0008): seen and collected only in the Layer it dropped in.
            LayerScopingGenerator.AddLayerScoping(root);

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform);
            visual.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            visual.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
            Object.DestroyImmediate(visual.GetComponent<SphereCollider>());
            visual.GetComponent<Renderer>().sharedMaterial = material;

            PrefabUtility.SaveAsPrefabAsset(root, SessionAssetPaths.ChoirRemnantPrefab);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();

            RefreshDefaultPrefabsMenu.RebuildDefaultPrefabs();
        }
    }
}
