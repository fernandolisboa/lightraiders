using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders.Editor
{
    /// <summary>
    /// Builds the graybox Throne prefab (#63): a white core that hovers inside a broad golden ring, the largest and
    /// brightest shape of the Choir from above. It looks airborne, but the body that takes the shots is an unseen
    /// column down to the floor.
    /// </summary>
    public static class ThronePrefabGenerator
    {
        private const float DiscHeightScale = 0.01f;

        public static void Generate()
        {
            GameObject root = ChoirPrefabParts.CreateRoot("Throne", ChoirRank.Throne, ThroneTuning.MaxHealth);

            // The glow colors of the Throne's art brief.
            Material coreMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(SessionAssetPaths.ThroneMaterial, Color.white);
            Material ringMaterial = RaiderPrefabGenerator.CreateOrUpdateMaterial(
                SessionAssetPaths.ThroneRingMaterial, new Color(1f, 0.84f, 0.48f));

            GameObject body = ChoirPrefabParts.CreatePart(root, PrimitiveType.Cube, "Body", coreMaterial);
            body.GetComponent<Renderer>().enabled = false;
            // Spans y 0..2 from the floor, so a flat shot at y=1 strikes its middle.
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            body.transform.localScale = new Vector3(2.6f, 2f, 2.6f);

            ChoirPrefabParts.CreateMark(root, PrimitiveType.Cylinder, "Ring", ringMaterial,
                new Vector3(0f, 1.3f, 0f), new Vector3(3.4f, 0.1f, 3.4f));
            ChoirPrefabParts.CreateMark(root, PrimitiveType.Sphere, "Core", coreMaterial,
                new Vector3(0f, 1.5f, 0f), new Vector3(1.8f, 1.3f, 1.8f));

            // Copied, placed and sized for each circle of a cast.
            Vector3 disc = new Vector3(1f, DiscHeightScale, 1f);
            Transform edge = ChoirPrefabParts.CreateEffect(root, PrimitiveType.Cylinder, "CircleEdge", ringMaterial, disc);
            Transform fill = ChoirPrefabParts.CreateEffect(root, PrimitiveType.Cylinder, "CircleFill", coreMaterial, disc);
            ChoirPrefabParts.AddManifestGlow(root, coreMaterial);

            Throne throne = root.AddComponent<Throne>();
            ChoirPrefabParts.SetField(throne, "_circleEdge", field => field.objectReferenceValue = edge);
            ChoirPrefabParts.SetField(throne, "_circleFill", field => field.objectReferenceValue = fill);

            ChoirPrefabParts.Save(root, SessionAssetPaths.ThronePrefab);
        }
    }
}
