using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LightRaiders.Tests
{
    /// <summary>What holds for every generated item screen.</summary>
    internal static class ScreenChecks
    {
        /// <summary>The parts of a panel lie inside it and apart from each other, and it fits the screen's height.</summary>
        public static void AssertReadable(GameObject root, string panelName)
        {
            var panel = (RectTransform)root.transform.Find("View/" + panelName);
            Rect[] parts = panel.Cast<RectTransform>()
                .Select(part => new Rect(part.anchoredPosition.x, -part.anchoredPosition.y, part.sizeDelta.x, part.sizeDelta.y))
                .ToArray();

            Assert.That(panel.sizeDelta.y, Is.LessThan(1080f));
            for (int i = 0; i < parts.Length; i++)
            {
                Assert.That(parts[i].xMin >= 0f && parts[i].yMin >= 0f && parts[i].xMax <= panel.sizeDelta.x && parts[i].yMax <= panel.sizeDelta.y, parts[i].ToString());
                for (int j = i + 1; j < parts.Length; j++)
                    Assert.That(parts[i].Overlaps(parts[j]), Is.False, parts[i] + " and " + parts[j]);
            }
        }

        public static ItemTile[] Tiles(SerializedObject screen, string field)
        {
            SerializedProperty tiles = screen.FindProperty(field);
            return Enumerable.Range(0, tiles.arraySize)
                .Select(i => (ItemTile)tiles.GetArrayElementAtIndex(i).objectReferenceValue)
                .Where(tile => tile != null)
                .ToArray();
        }
    }
}
