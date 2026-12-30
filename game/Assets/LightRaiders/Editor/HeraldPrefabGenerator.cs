using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders.Editor
{
    /// <summary>
    /// Builds the graybox Herald prefab (#60): a small pale-gold body hovering on a thin trail, with a cyan light
    /// above it that swells while it sings. What a shot hits is an unseen volume that reaches the floor, so that it
    /// can always be shot at chest height.
    /// </summary>
    public static class HeraldPrefabGenerator
    {
        private static readonly Vector3 GlowPosition = new Vector3(0f, 2.7f, 0f);

        public static void Generate()
        {
            GameObject root = ChoirPrefabParts.CreateRoot("Herald", ChoirRank.Herald, HeraldTuning.MaxHealth);

            // The glow colors of the Herald's art brief: warm-gold cracks, and a cyan-white resonator.
            Material bodyMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.HeraldMaterial, new Color(1f, 0.84f, 0.48f));
            Material glowMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.HeraldGlowMaterial, new Color(0.56f, 0.9f, 1f));

            GameObject hitVolume = ChoirPrefabParts.CreatePart(root, PrimitiveType.Capsule, "HitVolume", bodyMaterial);
            UnityEngine.Object.DestroyImmediate(hitVolume.GetComponent<MeshRenderer>());
            UnityEngine.Object.DestroyImmediate(hitVolume.GetComponent<MeshFilter>());
            hitVolume.transform.localPosition = new Vector3(0f, 1f, 0f);
            hitVolume.transform.localScale = new Vector3(0.9f, 1f, 0.9f);

            CreateLook(root, PrimitiveType.Sphere, "Visual", bodyMaterial, new Vector3(0f, 1.8f, 0f), new Vector3(0.8f, 1.1f, 0.8f));
            CreateLook(root, PrimitiveType.Cylinder, "Trail", bodyMaterial, new Vector3(0f, 0.8f, 0f), new Vector3(0.15f, 0.5f, 0.15f));

            Transform glow = ChoirPrefabParts.CreateWindUpGlow(root, glowMaterial, GlowPosition);
            ChoirPrefabParts.AddManifestGlow(root, glowMaterial);
            Herald herald = root.AddComponent<Herald>();
            ChoirPrefabParts.SetField(herald, "_songGlow", field => field.objectReferenceValue = glow);

            ChoirPrefabParts.Save(root, SessionAssetPaths.HeraldPrefab);
        }

        /// <summary>A visible piece that no shot hits.</summary>
        private static void CreateLook(GameObject root, PrimitiveType shape, string name, Material material, Vector3 position, Vector3 scale)
        {
            GameObject part = ChoirPrefabParts.CreatePart(root, shape, name, material);
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.localPosition = position;
            part.transform.localScale = scale;
        }
    }
}
