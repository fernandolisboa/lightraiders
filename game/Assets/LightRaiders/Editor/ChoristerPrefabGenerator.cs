using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders.Editor
{
    /// <summary>
    /// Builds the graybox Chorister prefab (#56): a small cold-blue block, low enough to read as weak and still
    /// tall enough for a flat shot at y=1, with a pale light in front that grows during the wind-up.
    /// </summary>
    public static class ChoristerPrefabGenerator
    {
        private static readonly Vector3 GlowPosition = new Vector3(0f, 1.4f, 0.35f);

        public static void Generate()
        {
            GameObject root = ChoirPrefabParts.CreateRoot("Chorister", ChoirRank.Chorister, ChoristerTuning.MaxHealth);

            // The glow colors of the Chorister's art brief: unstable cold white.
            Material bodyMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.ChoristerMaterial, new Color(0.5f, 0.66f, 0.79f));
            Material glowMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.ChoristerGlowMaterial, new Color(0.81f, 0.91f, 1f));

            GameObject visual = ChoirPrefabParts.CreatePart(root, PrimitiveType.Cube, "Visual", bodyMaterial);
            visual.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            visual.transform.localScale = new Vector3(0.7f, 1.2f, 0.7f);

            Transform glow = ChoirPrefabParts.CreateWindUpGlow(root, glowMaterial, GlowPosition);
            ChoirPrefabParts.AddManifestGlow(root, glowMaterial);
            Chorister chorister = root.AddComponent<Chorister>();
            ChoirPrefabParts.SetField(chorister, "_windUpGlow", field => field.objectReferenceValue = glow);

            ChoirPrefabParts.Save(root, SessionAssetPaths.ChoristerPrefab);
        }
    }
}
