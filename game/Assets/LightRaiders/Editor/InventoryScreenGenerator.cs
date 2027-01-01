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
    /// on the left, and the middle left clear to see the raid. Positions are in pixels of a 1080-high screen, from
    /// the top left corner of each panel.
    /// </summary>
    public static class InventoryScreenGenerator
    {
        /// <summary>Scene root, swept by name before every rebuild like the HUD's.</summary>
        public const string RootName = "InventoryScreen";

        /// <summary>What a bag shows at once. The next items move up as these are taken.</summary>
        public const int LootTileCount = 24;

        private const float Margin = 20f;
        private const float Gap = 6f;
        private const float HeadingHeight = 24f;
        private const float ButtonHeight = 40f;
        private const int CarriedColumns = 6;
        private const int LootColumns = 4;
        private const int FontSize = 15;

        private static readonly Vector2 TileSize = new Vector2(100f, 60f);
        private static readonly Color PanelColor = new Color(0.06f, 0.06f, 0.08f, 0.85f);
        private static readonly Color ButtonColor = new Color(0.30f, 0.30f, 0.34f, 1f);

        public static GameObject Build(NetworkManager networkManager)
        {
            /* Fail fast: -executeMethod exits 0 on silent partial success. */
            InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(SessionAssetPaths.InputActions);
            if (actions == null)
                throw new InvalidOperationException("Input action asset missing at '" + SessionAssetPaths.InputActions + "'.");
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                throw new InvalidOperationException("Unity renamed its builtin font - update InventoryScreenGenerator.");

            GameObject root = new GameObject(RootName);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110; // over the HUD
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();
            BuildEventSystem(root.transform);

            RectTransform view = CreateRect("View", root.transform);
            view.anchorMin = Vector2.zero;
            view.anchorMax = Vector2.one;
            view.offsetMin = Vector2.zero;
            view.offsetMax = Vector2.zero;

            RectTransform own = CreatePanel("Inventory", view, CarriedColumns, rightSide: true);
            ItemTile[] slotTiles = new ItemTile[InventorySlots.Count];
            float y = Margin;
            y = AddTiles(own, "Worn", y, slotTiles, 0, InventorySlots.FirstSafePocket, CarriedColumns, font);
            y = AddTiles(own, "Safe Pocket: kept when you die", y, slotTiles, InventorySlots.FirstSafePocket, InventorySlots.SafePocketSize, CarriedColumns, font);
            y = AddTiles(own, "Carried", y, slotTiles, InventorySlots.FirstCarried, InventorySlots.MaxCarried, CarriedColumns, font);

            Button equip = CreateButton("Wear", own, 0, y, font);
            Button drop = CreateButton("Drop", own, 1, y, font);
            Button dropOne = CreateButton("Drop one", own, 2, y, font);
            y += ButtonHeight + Gap;
            Text message = CreateHeading("Message", own, y, font);
            y += HeadingHeight;
            CreateHeading("Hint", own, y, font).text = "Click an item, then a slot or a button. Tab closes.";
            SetHeight(own, y + HeadingHeight + Margin);

            RectTransform loot = CreatePanel("Loot", view, LootColumns, rightSide: false);
            ItemTile[] lootTiles = new ItemTile[LootTileCount];
            SetHeight(loot, AddTiles(loot, "On the ground: click to take", Margin, lootTiles, 0, LootTileCount, LootColumns, font) + Margin);

            InventoryScreen screen = root.AddComponent<InventoryScreen>();
            screen.SetNetworkManager(networkManager);
            screen.SetView(actions, view.gameObject, slotTiles, loot.gameObject, lootTiles, equip, drop, dropOne, message);
            EditorUtility.SetDirty(screen);
            view.gameObject.SetActive(false);
            return root;
        }

        private static void BuildEventSystem(Transform parent)
        {
            GameObject go = new GameObject("EventSystem");
            go.transform.SetParent(parent, false);
            /* Mouse only: the keys that would move through the buttons and press them walk the Raider. */
            go.AddComponent<EventSystem>().sendNavigationEvents = false;
            go.AddComponent<InputSystemUIInputModule>(); // assigns its own default actions
        }

        /// <summary>A heading and a grid of tiles under it, for consecutive slots. Returns where the next row starts.</summary>
        private static float AddTiles(RectTransform panel, string heading, float y, ItemTile[] tiles, int first, int count, int columns, Font font)
        {
            CreateHeading(heading, panel, y, font).text = heading;
            y += HeadingHeight;
            for (int i = 0; i < count; i++)
            {
                Vector2 position = new Vector2(ColumnX(i % columns), y + i / columns * (TileSize.y + Gap));
                tiles[first + i] = CreateTile("Slot" + (first + i), panel, position, font);
            }

            int rows = (count + columns - 1) / columns;
            return y + rows * (TileSize.y + Gap);
        }

        private static ItemTile CreateTile(string name, RectTransform panel, Vector2 position, Font font)
        {
            Button button = CreateLabelledButton(name, panel, position, TileSize, font, out Image background, out Text label);
            ItemTile tile = button.gameObject.AddComponent<ItemTile>();
            tile.SetParts(button, background, label);
            return tile;
        }

        private static Button CreateButton(string text, RectTransform panel, int index, float y, Font font)
        {
            Vector2 size = new Vector2(TileSize.x * 2f + Gap, ButtonHeight);
            Vector2 position = new Vector2(ColumnX(index * 2), y);
            Button button = CreateLabelledButton(text, panel, position, size, font, out Image background, out Text label);
            background.color = ButtonColor;
            label.text = text;
            return button;
        }

        private static Button CreateLabelledButton(string name, RectTransform panel, Vector2 position, Vector2 size, Font font, out Image background, out Text label)
        {
            RectTransform rect = CreateRect(name, panel);
            Place(rect, position, size);
            background = rect.gameObject.AddComponent<Image>();
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            label = CreateText("Label", rect, font, TextAnchor.MiddleCenter);
            Place(label.rectTransform, Vector2.zero, size);
            return button;
        }

        private static Text CreateHeading(string name, RectTransform panel, float y, Font font)
        {
            Text text = CreateText(name, panel, font, TextAnchor.MiddleLeft);
            Place(text.rectTransform, new Vector2(Margin, y), new Vector2(panel.sizeDelta.x - 2f * Margin, HeadingHeight));
            return text;
        }

        private static Text CreateText(string name, Transform parent, Font font, TextAnchor alignment)
        {
            Text text = CreateRect(name, parent).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = FontSize;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Against one side of the screen, centered vertically.</summary>
        private static RectTransform CreatePanel(string name, RectTransform view, int columns, bool rightSide)
        {
            RectTransform panel = CreateRect(name, view);
            Vector2 side = new Vector2(rightSide ? 1f : 0f, 0.5f);
            panel.anchorMin = side;
            panel.anchorMax = side;
            panel.pivot = side;
            panel.anchoredPosition = new Vector2(rightSide ? -Margin : Margin, 0f);
            panel.sizeDelta = new Vector2(2f * Margin + columns * TileSize.x + (columns - 1) * Gap, 0f);
            panel.gameObject.AddComponent<Image>().color = PanelColor;
            return panel;
        }

        private static void SetHeight(RectTransform panel, float height) => panel.sizeDelta = new Vector2(panel.sizeDelta.x, height);

        private static float ColumnX(int column) => Margin + column * (TileSize.x + Gap);

        private static void Place(RectTransform rect, Vector2 fromTopLeft, Vector2 size)
        {
            rect.anchorMin = Vector2.up;
            rect.anchorMax = Vector2.up;
            rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(fromTopLeft.x, -fromTopLeft.y);
            rect.sizeDelta = size;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }
    }
}
