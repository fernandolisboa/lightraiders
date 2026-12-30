using System;
using FishNet.Editing;
using FishNet.Object;
using LightRaiders.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LightRaiders.Editor
{
    /// <summary>What the graybox prefabs of every Choir rank share.</summary>
    internal static class ChoirPrefabParts
    {
        /// <summary>A networked, hostile, damageable Choir unit that drops Remnants and replicates its movement.</summary>
        public static GameObject CreateRoot(string name, ChoirRank rank, int maxHealth)
        {
            SessionAssetPaths.EnsureAllFolders();
            if (LayerMask.LayerToName(PhysicsLayers.Choir) != "Choir")
                throw new InvalidOperationException("Physics layer " + PhysicsLayers.Choir + " must be named 'Choir' in the TagManager.");

            GameObject root = new GameObject(name);
            // NetworkObject FIRST on the root - never rely on FishNet's add-on-demand fallback.
            root.AddComponent<NetworkObject>();
            LayerScopingGenerator.AddLayerScoping(root);

            Health health = root.AddComponent<Health>();
            SetField(health, "_side", side => side.enumValueIndex = (int)Side.Hostile);
            // The Shield is the player's bar (CONTEXT.md).
            SetField(health, "_maxShield", max => max.intValue = 0);
            SetField(health, "_maxHealth", max => max.intValue = maxHealth);

            ChoirUnit unit = root.AddComponent<ChoirUnit>();
            unit.SetRank(rank);
            NetworkObject remnantPrefab = LoadPrefab(SessionAssetPaths.ChoirRemnantPrefab, "ChoirRemnantPrefabGenerator");
            SetField(unit, "_remnantPrefab", prefab => prefab.objectReferenceValue = remnantPrefab);

            // Units move, and turn to face their targets.
            ProjectilePrefabGenerator.AddNetworkTransform(root);
            return root;
        }

        /// <summary>A visible piece on the Choir physics layer, with its collider.</summary>
        public static GameObject CreatePart(GameObject root, PrimitiveType shape, string name, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.layer = PhysicsLayers.Choir;
            part.transform.SetParent(root.transform);
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }

        /// <summary>A piece that is only seen: shots pass through it.</summary>
        public static Transform CreateMark(
            GameObject root, PrimitiveType shape, string name, Material material, Vector3 position, Vector3 scale)
        {
            GameObject mark = CreatePart(root, shape, name, material);
            Object.DestroyImmediate(mark.GetComponent<Collider>());
            mark.transform.localPosition = position;
            mark.transform.localScale = scale;
            return mark.transform;
        }

        /// <summary>A mark that stays hidden until the unit shows it.</summary>
        public static Transform CreateEffect(GameObject root, PrimitiveType shape, string name, Material material, Vector3 scale)
        {
            Transform effect = CreateMark(root, shape, name, material, Vector3.zero, scale);
            effect.gameObject.SetActive(false);
            return effect;
        }

        /// <summary>The light that shows a wind-up.</summary>
        public static Transform CreateWindUpGlow(GameObject root, Material material, Vector3 position)
            => CreateGlow(root, "WindUpGlow", material, position);

        /// <summary>The light a unit appears in.</summary>
        public static void AddManifestGlow(GameObject root, Material material)
        {
            Transform glow = CreateGlow(root, "ManifestGlow", material, Vector3.up);
            SetField(root.GetComponent<ChoirUnit>(), "_manifestGlow", field => field.objectReferenceValue = glow);
        }

        /// <summary>No collider, and hidden until the unit shows it.</summary>
        private static Transform CreateGlow(GameObject root, string name, Material material, Vector3 position)
        {
            Transform glow = CreateEffect(root, PrimitiveType.Sphere, name, material, Vector3.one);
            glow.localPosition = position;
            return glow;
        }

        public static NetworkObject LoadPrefab(string path, string generator)
        {
            NetworkObject prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
            if (prefab == null)
                throw new InvalidOperationException("Prefab missing at '" + path + "' - " + generator + ".Generate() must run first.");
            return prefab;
        }

        public static void Save(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();

            RefreshDefaultPrefabsMenu.RebuildDefaultPrefabs();
        }

        /* Fails loudly on a renamed field: -executeMethod exits 0 on silent partial success. */
        public static void SetField(Object target, string field, Action<SerializedProperty> write)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
                throw new InvalidOperationException(
                    target.GetType().Name + " has no serialized field '" + field + "' - update its prefab generator.");
            write(property);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
