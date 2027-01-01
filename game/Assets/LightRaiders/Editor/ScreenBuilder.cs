using System;
using LightRaiders.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LightRaiders.Editor
{
    /// <summary>
    /// The parts that every item screen is built from. Positions are in pixels of a 1920 x 1080 screen, from the top
    /// left corner of each panel.
    /// </summary>
    internal static class ScreenBuilder
    {
        public const float Margin = 20f;
        public const float Gap = 6f;
        public const float HeadingHeight = 24f;
        public const float ButtonHeight = 40f;
        /// <summary>For what a Raider carries: what is worn takes one row, and the biggest backpack three.</summary>
        public const int InventoryColumns = 6;
        private const int FontSize = 15;

        private static readonly Vector2 TileSize = new Vector2(100f, 60f);
        private static readonly Color PanelColor = new Color(0.06f, 0.06f, 0.08f, 0.85f);
        private static readonly Color ButtonColor = new Color(0.30f, 0.30f, 0.34f, 1f);

        public static Font LoadFont()
        {
            /* Fail fast: -executeMethod exits 0 on silent partial success. */
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                throw new InvalidOperationException("Unity renamed its builtin font - update ScreenBuilder.");
            return font;
        }

        /// <summary>A scene root that draws over what has a lower order, and its view, which fills the screen.</summary>
        public static CanvasScaler CreateCanvas(string name, int sortingOrder, out RectTransform view)
        {
            GameObject root = new GameObject(name);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            root.AddComponent<GraphicRaycaster>();

            view = CreateRect("View", root.transform);
            view.anchorMin = Vector2.zero;
            view.anchorMax = Vector2.one;
            view.offsetMin = Vector2.zero;
            view.offsetMax = Vector2.zero;
            return scaler;
        }

        /// <summary>A panel as wide as its columns of tiles. Set its height once its parts are in.</summary>
        /// <param name="anchor">The point of the view, and of the panel, that <paramref name="offset"/> is between.</param>
        public static RectTransform CreatePanel(string name, RectTransform view, int columns, Vector2 anchor, Vector2 offset)
        {
            RectTransform panel = CreateRect(name, view);
            panel.anchorMin = anchor;
            panel.anchorMax = anchor;
            panel.pivot = anchor;
            panel.anchoredPosition = offset;
            panel.sizeDelta = new Vector2(2f * Margin + columns * TileSize.x + (columns - 1) * Gap, 0f);
            panel.gameObject.AddComponent<Image>().color = PanelColor;
            return panel;
        }

        public static void SetHeight(RectTransform panel, float height) => panel.sizeDelta = new Vector2(panel.sizeDelta.x, height);

        /// <summary>A grid of tiles, for consecutive slots, under a heading if given one. Returns where the next row starts.</summary>
        public static float AddTiles(RectTransform panel, string heading, float y, ItemTile[] tiles, int first, int count, int columns, Font font)
        {
            if (heading != null)
            {
                CreateHeading(heading, panel, y, font).text = heading;
                y += HeadingHeight;
            }

            for (int i = 0; i < count; i++)
            {
                Vector2 position = new Vector2(ColumnX(i % columns), y + i / columns * (TileSize.y + Gap));
                tiles[first + i] = CreateTile("Slot" + (first + i), panel, position, font);
            }

            int rows = (count + columns - 1) / columns;
            return y + rows * (TileSize.y + Gap);
        }

        /// <summary>A tile for every slot of an inventory. Returns where the next row starts.</summary>
        public static float AddInventoryTiles(RectTransform panel, float y, out ItemTile[] tiles, Font font)
        {
            tiles = new ItemTile[InventorySlots.Count];
            y = AddTiles(panel, "Worn", y, tiles, 0, InventorySlots.FirstSafePocket, InventoryColumns, font);
            y = AddTiles(panel, "Safe Pocket: kept when you die", y, tiles, InventorySlots.FirstSafePocket, InventorySlots.SafePocketSize, InventoryColumns, font);
            return AddTiles(panel, "Carried", y, tiles, InventorySlots.FirstCarried, InventorySlots.MaxCarried, InventoryColumns, font);
        }

        /// <summary>A button as wide as two tiles.</summary>
        public static Button CreateButton(string text, RectTransform panel, int index, float y, Font font)
        {
            Vector2 size = new Vector2(TileSize.x * 2f + Gap, ButtonHeight);
            Vector2 position = new Vector2(ColumnX(index * 2), y);
            Button button = CreateLabelledButton(text, panel, position, size, font, out Image background, out Text label);
            background.color = ButtonColor;
            label.text = text;
            return button;
        }

        public static Text CreateHeading(string name, RectTransform panel, float y, Font font, int lines = 1)
        {
            Text text = CreateText(name, panel, font, lines == 1 ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft);
            Place(text.rectTransform, new Vector2(Margin, y), new Vector2(panel.sizeDelta.x - 2f * Margin, lines * HeadingHeight));
            return text;
        }

        private static ItemTile CreateTile(string name, RectTransform panel, Vector2 position, Font font)
        {
            Button button = CreateLabelledButton(name, panel, position, TileSize, font, out Image background, out Text label);
            ItemTile tile = button.gameObject.AddComponent<ItemTile>();
            tile.SetParts(button, background, label);
            return tile;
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
