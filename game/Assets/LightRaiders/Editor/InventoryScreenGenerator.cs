using System;
using FishNet.Managing;
using LightRaiders.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LightRaiders.Editor
{
    /// <summary>
    /// Authors the in-raid inventory (#89) into the open scene: what the Raider has on the right, what lies in reach
    /// on the left, and the middle left clear to see the raid.
    /// </summary>
    public static class InventoryScreenGenerator
    {
        /// <summary>Scene root, swept by name before every rebuild like the HUD's.</summary>
        public const string RootName = "InventoryScreen";

        /// <summary>What a bag shows at once. The next items move up as these are taken.</summary>
        public const int LootTileCount = 24;

        private const int LootColumns = 4;

        public static GameObject Build(NetworkManager networkManager)
        {
            /* Fail fast: -executeMethod exits 0 on silent partial success. */
            InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(SessionAssetPaths.InputActions);
            if (actions == null)
                throw new InvalidOperationException("Input action asset missing at '" + SessionAssetPaths.InputActions + "'.");
            Font font = ScreenBuilder.LoadFont();

            CanvasScaler scaler = ScreenBuilder.CreateCanvas(RootName, sortingOrder: 110, out RectTransform view); // over the HUD
            scaler.matchWidthOrHeight = 1f;
            GameObject root = scaler.gameObject;
            BuildEventSystem(root.transform);

            RectTransform own = ScreenBuilder.CreatePanel(
                "Inventory", view, ScreenBuilder.InventoryColumns, new Vector2(1f, 0.5f), new Vector2(-ScreenBuilder.Margin, 0f));
            float y = ScreenBuilder.AddInventoryTiles(own, ScreenBuilder.Margin, out ItemTile[] slotTiles, font);

            Button equip = ScreenBuilder.CreateButton("Wear", own, 0, y, font);
            Button drop = ScreenBuilder.CreateButton("Drop", own, 1, y, font);
            Button dropOne = ScreenBuilder.CreateButton("Drop one", own, 2, y, font);
            y += ScreenBuilder.ButtonHeight + ScreenBuilder.Gap;
            Text message = ScreenBuilder.CreateHeading("Message", own, y, font);
            y += ScreenBuilder.HeadingHeight;
            ScreenBuilder.CreateHeading("Hint", own, y, font).text = "Click an item, then a slot or a button. Tab closes.";
            ScreenBuilder.SetHeight(own, y + ScreenBuilder.HeadingHeight + ScreenBuilder.Margin);

            RectTransform loot = ScreenBuilder.CreatePanel(
                "Loot", view, LootColumns, new Vector2(0f, 0.5f), new Vector2(ScreenBuilder.Margin, 0f));
            ItemTile[] lootTiles = new ItemTile[LootTileCount];
            ScreenBuilder.SetHeight(loot, ScreenBuilder.AddTiles(
                loot, "In reach: click to take", ScreenBuilder.Margin, lootTiles, 0, LootTileCount, LootColumns, font) + ScreenBuilder.Margin);

            InventoryScreen screen = root.AddComponent<InventoryScreen>();
            screen.SetNetworkManager(networkManager);
            screen.SetView(actions, view.gameObject, slotTiles, loot.gameObject, lootTiles, equip, drop, dropOne, message);
            EditorUtility.SetDirty(screen);
            view.gameObject.SetActive(false);
            return root;
        }

        /// <summary>The only one of the scene, which <see cref="FoldScreen"/> uses too.</summary>
        private static void BuildEventSystem(Transform parent)
        {
            GameObject go = new GameObject("EventSystem");
            go.transform.SetParent(parent, false);
            /* Mouse only: the keys that would move through the buttons and press them walk the Raider. */
            go.AddComponent<EventSystem>().sendNavigationEvents = false;
            go.AddComponent<InputSystemUIInputModule>(); // assigns its own default actions
        }
    }
}
