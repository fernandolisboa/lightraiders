using System;
using FishNet.Managing;
using LightRaiders.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LightRaiders.Editor
{
    /// <summary>
    /// Authors the Fold (#92) into the open scene: the tabs on top, the Stash on the left, and on the right the
    /// Raider's loadout with how the last raid went, or the station of the open tab (#93). It covers the whole screen,
    /// because there is no raid to see behind it.
    /// </summary>
    public static class FoldScreenGenerator
    {
        /// <summary>Scene root, swept by name before every rebuild like the HUD's.</summary>
        public const string RootName = "FoldScreen";

        /// <summary>A full Stash, and everything one Raider can bring home on top of it.</summary>
        public const int StashTileCount = Stash.Capacity + InventorySlots.Count;

        private const int StashColumns = 10;
        /// <summary>The longest recipe, with its name and why it can't be made.</summary>
        private const int DetailLines = 8;

        private const int LastRaidLines = 7;
        private const int TabColumns = 8;

        private static readonly Color BackgroundColor = new Color(0.03f, 0.03f, 0.05f, 1f);

        public static GameObject Build(NetworkManager networkManager)
        {
            Font font = ScreenBuilder.LoadFont();
            CanvasScaler scaler = ScreenBuilder.CreateCanvas(RootName, sortingOrder: 120, out RectTransform view); // over the inventory
            // Unlike the inventory, it has no empty middle to give up on a narrower screen.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            GameObject root = scaler.gameObject;
            view.gameObject.AddComponent<Image>().color = BackgroundColor;

            RectTransform tabs = ScreenBuilder.CreatePanel(
                "Tabs", view, TabColumns, new Vector2(0.5f, 1f), new Vector2(0f, -ScreenBuilder.Margin));
            var tabButtons = new Button[Enum.GetValues(typeof(FoldTab)).Length];
            for (int i = 0; i < tabButtons.Length; i++)
                tabButtons[i] = ScreenBuilder.CreateButton(((FoldTab)i).ToString(), tabs, i, ScreenBuilder.Margin, font);
            ScreenBuilder.SetHeight(tabs, 2f * ScreenBuilder.Margin + ScreenBuilder.ButtonHeight);

            RectTransform stash = ScreenBuilder.CreatePanel(
                "Stash", view, StashColumns, new Vector2(0f, 0.5f), new Vector2(ScreenBuilder.Margin, 0f));
            Text owned = ScreenBuilder.CreateHeading("Owned", stash, ScreenBuilder.Margin, font);
            ItemTile[] stashTiles = new ItemTile[StashTileCount];
            float y = ScreenBuilder.AddTiles(
                stash, "Click an item", ScreenBuilder.Margin + ScreenBuilder.HeadingHeight, stashTiles, 0, StashTileCount, StashColumns, font);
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
            screen.SetTabs(loadout.gameObject, tabButtons);
            EditorUtility.SetDirty(screen);
            BuildStations(view, root.GetComponent<StationScreen>(), font);
            return root;
        }

        /// <summary>One panel for all three stations, where the loadout is.</summary>
        private static void BuildStations(RectTransform view, StationScreen screen, Font font)
        {
            RectTransform panel = ScreenBuilder.CreatePanel(
                "Station", view, ScreenBuilder.InventoryColumns, new Vector2(1f, 0.5f), new Vector2(-ScreenBuilder.Margin, 0f));
            Text title = ScreenBuilder.CreateHeading("Title", panel, ScreenBuilder.Margin, font, lines: 2);
            var offerTiles = new ItemTile[Mathf.Max(EconomyTuning.Recipes.Count, EconomyTuning.Offers.Count)];
            float y = ScreenBuilder.AddTiles(
                panel, null, ScreenBuilder.Margin + 2 * ScreenBuilder.HeadingHeight, offerTiles, 0, offerTiles.Length,
                ScreenBuilder.InventoryColumns, font);
            Text details = ScreenBuilder.CreateHeading("Details", panel, y, font, DetailLines);
            y += DetailLines * ScreenBuilder.HeadingHeight;
            Button act = ScreenBuilder.CreateButton("Act", panel, 0, y, font);
            Button actOne = ScreenBuilder.CreateButton("Recycle one", panel, 1, y, font);
            y += ScreenBuilder.ButtonHeight + ScreenBuilder.Gap;
            Text message = ScreenBuilder.CreateHeading("Message", panel, y, font, lines: 2);
            ScreenBuilder.SetHeight(panel, y + 2 * ScreenBuilder.HeadingHeight + ScreenBuilder.Margin);
            panel.gameObject.SetActive(false);

            screen.SetView(panel.gameObject, title, offerTiles, details, act, actOne, message);
            EditorUtility.SetDirty(screen);
        }
    }
}
