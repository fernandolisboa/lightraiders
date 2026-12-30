using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders.Editor
{
    /// <summary>
    /// Builds the graybox Dominion prefab (#61): the broadest body of the Choir, deep-amber plate with its two weak
    /// points in white-hot and proud of the plate, so that they read from above: the core on its chest and the spine
    /// down its back.
    /// </summary>
    public static class DominionPrefabGenerator
    {
        public static void Generate()
        {
            GameObject root = ChoirPrefabParts.CreateRoot("Dominion", ChoirRank.Dominion, DominionTuning.MaxHealth);

            // The glow colors of the Dominion's art brief.
            Material plateMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.DominionMaterial, new Color(0.79f, 0.47f, 0.12f));
            Material weakPointMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.DominionWeakPointMaterial, new Color(1f, 0.95f, 0.82f));
            Material beamMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.DominionBeamMaterial, new Color(1f, 0.62f, 0.24f));
            Material plateSparkMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.DominionPlateSparkMaterial, new Color(0.55f, 0.57f, 0.62f));

            GameObject visual = ChoirPrefabParts.CreatePart(root, PrimitiveType.Cube, "Visual", plateMaterial);
            // Spans y 0..2 from the floor, so a flat shot at y=1 strikes its middle.
            visual.transform.localPosition = new Vector3(0f, 1f, 0f);
            visual.transform.localScale = new Vector3(2f, 2f, 1.4f);

            ChoirPrefabParts.CreateMark(root, PrimitiveType.Sphere, "ChestCore", weakPointMaterial,
                new Vector3(0f, 1.8f, 0.65f), new Vector3(0.7f, 0.7f, 0.7f));
            ChoirPrefabParts.CreateMark(root, PrimitiveType.Cube, "Spine", weakPointMaterial,
                new Vector3(0f, 1.3f, -0.7f), new Vector3(0.35f, 1.6f, 0.2f));

            Transform chargeGlow = ChoirPrefabParts.CreateEffect(root, PrimitiveType.Sphere, "ChargeGlow", beamMaterial, Vector3.one);
            // Over the chest core, high enough that the body never hides it from the camera.
            chargeGlow.localPosition = new Vector3(0f, 2.3f, 0.9f);
            // Placed and sized while it fires.
            Transform beam = ChoirPrefabParts.CreateEffect(root, PrimitiveType.Cube, "Beam", beamMaterial, Vector3.one);
            Transform plateSpark = ChoirPrefabParts.CreateEffect(root, PrimitiveType.Cube, "PlateSpark", plateSparkMaterial, Vector3.one * 0.35f);
            Transform weakPointSpark = ChoirPrefabParts.CreateEffect(root, PrimitiveType.Sphere, "WeakPointSpark", weakPointMaterial, Vector3.one * 0.9f);
            ChoirPrefabParts.AddManifestGlow(root, weakPointMaterial);

            Dominion dominion = root.AddComponent<Dominion>();
            ChoirPrefabParts.SetField(dominion, "_chargeGlow", field => field.objectReferenceValue = chargeGlow);
            ChoirPrefabParts.SetField(dominion, "_beam", field => field.objectReferenceValue = beam);
            ChoirPrefabParts.SetField(dominion, "_plateSpark", field => field.objectReferenceValue = plateSpark);
            ChoirPrefabParts.SetField(dominion, "_weakPointSpark", field => field.objectReferenceValue = weakPointSpark);

            ChoirPrefabParts.Save(root, SessionAssetPaths.DominionPrefab);
        }
    }
}
