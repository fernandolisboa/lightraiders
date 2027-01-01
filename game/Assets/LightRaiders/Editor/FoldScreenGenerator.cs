using FishNet.Managing;
using LightRaiders.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LightRaiders.Editor
{
    /// <summary>
    /// Authors the Fold (#92) into the open scene: the Stash on the left, the Raider's loadout on the right, and how
    /// the last raid went below it. It covers the whole screen, because there is no raid to see behind it.
    /// </summary>
    public static class FoldScreenGenerator
    {
        /// <summary>Scene root, swept by name before every rebuild like the HUD's.</summary>
        public const string RootName = "FoldScreen";

        /// <summary>A full Stash, and everything one Raider can bring home on top of it.</summary>
        public const int StashTileCount = Stash.Capacity + InventorySlots.Count;

        private const int StashColumns = 10;
        private const int LastRaidLines = 7;

        private static readonly Color BackgroundColor = new Color(0.03f, 0.03f, 0.05f, 1f);

        public static GameObject Build(NetworkManager networkManager)
        {
            Font font = ScreenBuilder.LoadFont();
            CanvasScaler scaler = ScreenBuilder.CreateCanvas(RootName, sortingOrder: 120, out RectTransform view); // over the inventory
            // Unlike the inventory, it has no empty middle to give up on a narrower screen.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            GameObject root = scaler.gameObject;
            view.gameObject.AddComponent<Image>().color = BackgroundColor;

            RectTransform stash = ScreenBuilder.CreatePanel(
                "Stash", view, StashColumns, new Vector2(0f, 0.5f), new Vector2(ScreenBuilder.Margin, 0f));
            Text owned = ScreenBuilder.CreateHeading("Owned", stash, ScreenBuilder.Margin, font);
            ItemTile[] stashTiles = new ItemTile[StashTileCount];
            float y = ScreenBuilder.AddTiles(
                stash, "Click to take", ScreenBuilder.Margin + ScreenBuilder.HeadingHeight, stashTiles, 0, StashTileCount, StashColumns, font);
            ScreenBuilder.SetHeight(stash, y + ScreenBuilder.Margin);

            RectTransform loadout = ScreenBuilder.CreatePanel(
                "Loadout", view, ScreenBuilder.InventoryColumns, new Vector2(1f, 0.5f), new Vector2(-ScreenBuilder.Margin, 0f));
            y = ScreenBuilder.AddInventoryTiles(loadout, ScreenBuilder.Margin, out ItemTile[] slotTiles, font);
            Button putBack = ScreenBuilder.CreateButton("Put back", loadout, 0, y, font);
            Button putBackOne = ScreenBuilder.CreateButton("Put back one", loadout, 1, y, font);
            Button raid = ScreenBuilder.CreateButton("Raid", loadout, 2, y, font);
            y += ScreenBuilder.ButtonHeight + ScreenBuilder.Gap;
            Text message = ScreenBuilder.CreateHeading("Message", loadout, y, font, lines: 2);
            y += 2 * ScreenBuilder.HeadingHeight;
            ScreenBuilder.CreateHeading("Hint", loadout, y, font, lines: 2).text =
                "Click an item here, then a slot or a button.\nNo gun, Shield or Shield Cell? You get a free one. Bring ammo for your own gun.";
            y += 2 * ScreenBuilder.HeadingHeight;
            Text lastRaid = ScreenBuilder.CreateHeading("LastRaid", loadout, y, font, LastRaidLines);
            ScreenBuilder.SetHeight(loadout, y + LastRaidLines * ScreenBuilder.HeadingHeight + ScreenBuilder.Margin);

            FoldClient client = root.AddComponent<FoldClient>();
            client.SetNetworkManager(networkManager);
            EditorUtility.SetDirty(client);
            FoldScreen screen = root.AddComponent<FoldScreen>();
            screen.SetView(view.gameObject, stashTiles, slotTiles, putBack, putBackOne, raid, owned, lastRaid, message);
            EditorUtility.SetDirty(screen);
            return root;
        }
    }
}
