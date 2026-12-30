using System;
using FishNet.Editing;
using FishNet.Object;
using LightRaiders.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LightRaiders.Editor
{
    /// <summary>
    /// Builds the graybox Power prefab (#54): a warm-gold upright slab, wider than deep so its facing reads from
    /// above, with a pale light over its hands that grows during the wind-up. The body keeps its collider, on
    /// the Choir physics layer, so shots hit it and Raiders walk through it.
    /// </summary>
    public static class PowerPrefabGenerator
    {
        /// <summary>Over the hands, high enough that the body never hides it from the camera.</summary>
        public static readonly Vector3 GlowPosition = new Vector3(0f, 2f, 0.6f);

        public static void Generate()
        {
            SessionAssetPaths.EnsureAllFolders();
            if (LayerMask.LayerToName(PhysicsLayers.Choir) != "Choir")
                throw new InvalidOperationException("Physics layer " + PhysicsLayers.Choir + " must be named 'Choir' in the TagManager.");

            // The glow colors of the Power's art brief: warm gold, and the pale light of its hands.
            Material bodyMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.PowerMaterial, new Color(0.94f, 0.66f, 0.29f));
            Material glowMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.PowerGlowMaterial, new Color(0.91f, 0.93f, 0.96f));

            GameObject root = new GameObject("Power");
            // NetworkObject FIRST on the root - never rely on FishNet's add-on-demand fallback.
            root.AddComponent<NetworkObject>();
            LayerScopingGenerator.AddLayerScoping(root);

            Health health = root.AddComponent<Health>();
            SetField(health, "_side", side => side.enumValueIndex = (int)Side.Hostile);
            // The Shield is the player's bar (CONTEXT.md).
            SetField(health, "_maxShield", max => max.intValue = 0);
            SetField(health, "_maxHealth", max => max.intValue = PowerTuning.MaxHealth);

            ChoirUnit unit = root.AddComponent<ChoirUnit>();
            unit.SetRank(ChoirRank.Power);
            NetworkObject remnantPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(SessionAssetPaths.ChoirRemnantPrefab);
            if (remnantPrefab == null)
                throw new InvalidOperationException(
                    "Choir Remnant prefab missing at '" + SessionAssetPaths.ChoirRemnantPrefab + "' - ChoirRemnantPrefabGenerator.Generate() must run first.");
            SetField(unit, "_remnantPrefab", prefab => prefab.objectReferenceValue = remnantPrefab);

            // The Power turns to face its target.
            ProjectilePrefabGenerator.AddNetworkTransform(root);

            GameObject visual = CreatePart(root, PrimitiveType.Cube, "Visual", bodyMaterial);
            // Spans y 0..2 from the floor, so a flat shot at y=1 strikes its middle.
            visual.transform.localPosition = new Vector3(0f, 1f, 0f);
            visual.transform.localScale = new Vector3(1f, 2f, 0.6f);

            GameObject glow = CreatePart(root, PrimitiveType.Sphere, "WindUpGlow", glowMaterial);
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.transform.localPosition = GlowPosition;
            glow.SetActive(false);

            NetworkObject projectilePrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(SessionAssetPaths.ProjectilePrefab);
            if (projectilePrefab == null)
                throw new InvalidOperationException(
                    "Projectile prefab missing at '" + SessionAssetPaths.ProjectilePrefab + "' - ProjectilePrefabGenerator.Generate() must run first.");
            Power power = root.AddComponent<Power>();
            SetField(power, "_projectilePrefab", prefab => prefab.objectReferenceValue = projectilePrefab);
            SetField(power, "_windUpGlow", transform => transform.objectReferenceValue = glow.transform);

            PrefabUtility.SaveAsPrefabAsset(root, SessionAssetPaths.PowerPrefab);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();

            RefreshDefaultPrefabsMenu.RebuildDefaultPrefabs();
        }

        private static GameObject CreatePart(GameObject root, PrimitiveType shape, string name, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.layer = PhysicsLayers.Choir;
            part.transform.SetParent(root.transform);
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }

        /* Fails loudly on a renamed field: -executeMethod exits 0 on silent partial success. */
        private static void SetField(Object target, string field, Action<SerializedProperty> write)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
                throw new InvalidOperationException(
                    target.GetType().Name + " has no serialized field '" + field + "' - update PowerPrefabGenerator.");
            write(property);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
