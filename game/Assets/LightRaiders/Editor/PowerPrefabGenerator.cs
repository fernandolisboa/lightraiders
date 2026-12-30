using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;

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
            GameObject root = ChoirPrefabParts.CreateRoot("Power", ChoirRank.Power, PowerTuning.MaxHealth);

            // The glow colors of the Power's art brief: warm gold, and the pale light of its hands.
            Material bodyMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.PowerMaterial, new Color(0.94f, 0.66f, 0.29f));
            Material glowMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.PowerGlowMaterial, new Color(0.91f, 0.93f, 0.96f));

            GameObject visual = ChoirPrefabParts.CreatePart(root, PrimitiveType.Cube, "Visual", bodyMaterial);
            // Spans y 0..2 from the floor, so a flat shot at y=1 strikes its middle.
            visual.transform.localPosition = new Vector3(0f, 1f, 0f);
            visual.transform.localScale = new Vector3(1f, 2f, 0.6f);

            Transform glow = ChoirPrefabParts.CreateWindUpGlow(root, glowMaterial, GlowPosition);
            ChoirPrefabParts.AddManifestGlow(root, glowMaterial);
            NetworkObject projectilePrefab = ChoirPrefabParts.LoadPrefab(SessionAssetPaths.ProjectilePrefab, "ProjectilePrefabGenerator");
            Power power = root.AddComponent<Power>();
            ChoirPrefabParts.SetField(power, "_projectilePrefab", prefab => prefab.objectReferenceValue = projectilePrefab);
            ChoirPrefabParts.SetField(power, "_windUpGlow", field => field.objectReferenceValue = glow);

            ChoirPrefabParts.Save(root, SessionAssetPaths.PowerPrefab);
        }
    }
}
