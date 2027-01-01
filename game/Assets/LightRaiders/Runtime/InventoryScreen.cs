using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LightRaiders
{
    /// <summary>
    /// The owner's inventory over the running raid, and what lies in reach (#89). Client-local: it asks the server for
    /// every change and draws only what has replicated back, so a refused request leaves nothing to undo. It works
    /// without its view, which tests rely on.
    /// </summary>
    public sealed class InventoryScreen : MonoBehaviour
    {
        private const int Nothing = -1;
        private const float MessageSeconds = 3f;

        [SerializeField]
        private NetworkManager _networkManager;
        [SerializeField]
        private InputActionAsset _actions;
        [SerializeField]
        private GameObject _view;
        /// <summary>One per slot of <see cref="InventorySlots"/>, in that order.</summary>
        [SerializeField]
        private ItemTile[] _slotTiles = new ItemTile[0];
        [SerializeField]
        private GameObject _lootView;
        [SerializeField]
        private ItemTile[] _lootTiles = new ItemTile[0];
        [SerializeField]
        private Button _equipButton;
        [SerializeField]
        private Button _dropButton;
        [SerializeField]
        private Button _dropOneButton;
        [SerializeField]
        private Text _messageLabel;

        /* The holder's slots that hold something, in the order the tiles show them. */
        private readonly List<int> _lootSlots = new List<int>();
        private InputAction _toggle;
        private Text _dropLabel;
        private Text _dropOneLabel;
        private RaiderInventory _inventory;
        private int _openedInLayer;
        private ItemId _selectedItem;
        private float _messageUntil;

        public bool IsOpen => _inventory != null && _inventory.IsSpawned && _inventory.IsScreenOpen;

        /// <summary>The slot picked first, waiting for a place to go or a button; -1 for none.</summary>
        public int Selected { get; private set; } = Nothing;

        /// <summary>What the screen offers to take from, or null.</summary>
        public LootHolder Loot { get; private set; }

        /// <summary>Why the latest request changed nothing; empty after a moment.</summary>
        public string Message { get; private set; } = string.Empty;

        public void SetNetworkManager(NetworkManager networkManager) => _networkManager = networkManager;

        /// <summary>Authoring seam: the generator hands the view's parts here.</summary>
        public void SetView(
            InputActionAsset actions, GameObject view, ItemTile[] slotTiles, GameObject lootView, ItemTile[] lootTiles,
            Button equip, Button drop, Button dropOne, Text message)
        {
            _actions = actions;
            _view = view;
            _slotTiles = slotTiles;
            _lootView = lootView;
            _lootTiles = lootTiles;
            _equipButton = equip;
            _dropButton = drop;
            _dropOneButton = dropOne;
            _messageLabel = message;
        }

        public void Open()
        {
            NetworkObject raider = Raider.FindOwned(_networkManager);
            if (IsOpen || raider == null || raider.GetComponent<RaiderInventory>().Slots.Count == 0)
                return;

            _inventory = raider.GetComponent<RaiderInventory>();
            _inventory.IsScreenOpen = true;
            _inventory.Refused += OnRefused;
            _openedInLayer = LayerOfRaider();
            Refresh();
            ShowView(true);
        }

        public void Close()
        {
            if (_inventory != null)
            {
                _inventory.IsScreenOpen = false;
                _inventory.Refused -= OnRefused;
            }

            _inventory = null;
            Loot = null;
            Selected = Nothing;
            Message = string.Empty;
            ShowView(false);
        }

        /// <summary>Picks an item up with the first click, and puts it in the slot of the second.</summary>
        public void ClickSlot(int slot)
        {
            if (!IsOpen)
                return;

            if (Selected == Nothing)
                Select(slot);
            else
            {
                if (slot != Selected)
                    _inventory.RequestMove(Selected, slot);
                Selected = Nothing;
            }
        }

        /// <summary>Takes the item shown on one of the loot tiles.</summary>
        public void ClickLoot(int tile)
        {
            if (!IsOpen || Loot == null || !Loot.IsSpawned || tile >= _lootSlots.Count)
                return;

            int slot = _lootSlots[tile];
            _inventory.RequestTake(Loot.NetworkObject, slot, Loot.Slots[slot].Id);
        }

        public void EquipSelected()
        {
            if (!IsOpen || Selected == Nothing)
                return;
            _inventory.RequestEquip(Selected);
            Selected = Nothing;
        }

        /// <summary>Drops the whole stack.</summary>
        public void DropSelected()
        {
            if (!IsOpen || Selected == Nothing)
                return;
            _inventory.RequestDrop(Selected, onlyOne: false);
            Selected = Nothing;
        }

        /// <summary>Drops one of the stack, which stays selected.</summary>
        public void DropOneSelected()
        {
            if (IsOpen && Selected != Nothing)
                _inventory.RequestDrop(Selected, onlyOne: true);
        }

        private void Awake()
        {
            for (int i = 0; i < _slotTiles.Length; i++)
            {
                int slot = i;
                _slotTiles[i].Clicked += () => ClickSlot(slot);
            }

            for (int i = 0; i < _lootTiles.Length; i++)
            {
                int tile = i;
                _lootTiles[i].Clicked += () => ClickLoot(tile);
            }

            if (_view == null)
                return;
            _equipButton.onClick.AddListener(EquipSelected);
            _dropButton.onClick.AddListener(DropSelected);
            _dropOneButton.onClick.AddListener(DropOneSelected);
            _dropLabel = _dropButton.GetComponentInChildren<Text>(includeInactive: true);
            _dropOneLabel = _dropOneButton.GetComponentInChildren<Text>(includeInactive: true);
            _toggle = _actions.FindAction("Player/Inventory", throwIfNotFound: true);
            _toggle.Enable();
            ShowView(false);
        }

        private void OnDestroy()
        {
            Close();
            _toggle?.Disable();
        }

        private void Update()
        {
            // Dead, extracted, or through a door: what was on the screen is no longer here.
            if (!ReferenceEquals(_inventory, null) && (!IsOpen || LayerOfRaider() != _openedInLayer))
                Close();

            if (_toggle != null && _toggle.WasPressedThisFrame())
            {
                if (IsOpen)
                    Close();
                else
                    Open();
            }

            if (IsOpen)
                Refresh();
        }

        private void Select(int slot)
        {
            ItemStack stack = _inventory.Slots[slot];
            if (stack.IsEmpty)
                return;
            Selected = slot;
            _selectedItem = stack.Id;
        }

        private int LayerOfRaider() => _inventory.GetComponent<LayerMember>().LayerId;

        private void OnRefused(Refusal refusal)
        {
            Message = ItemText.Of(refusal);
            _messageUntil = Time.unscaledTime + MessageSeconds;
        }

        private void Refresh()
        {
            IReadOnlyList<ItemStack> slots = _inventory.Slots;
            // The item went away under the selection: used, or dropped to the last one.
            if (Selected != Nothing && slots[Selected].Id != _selectedItem)
                Selected = Nothing;
            if (Time.unscaledTime >= _messageUntil)
                Message = string.Empty;

            Loot = LootHolder.FindInReach(_inventory, holder => holder.HasItems);
            _lootSlots.Clear();
            for (int i = 0; Loot != null && i < Loot.Slots.Count; i++)
            {
                if (!Loot.Slots[i].IsEmpty)
                    _lootSlots.Add(i);
            }

            if (_view != null)
                Draw(slots);
        }

        private void Draw(IReadOnlyList<ItemStack> slots)
        {
            int existing = InventorySlots.FirstCarried + Inventory.CarriedSlotsWith(slots[InventorySlots.Backpack]);
            for (int i = 0; i < _slotTiles.Length; i++)
            {
                _slotTiles[i].gameObject.SetActive(i < existing);
                _slotTiles[i].Show(slots[i], i == Selected, InventorySlots.WornAt(i));
            }

            _lootView.SetActive(Loot != null);
            for (int i = 0; i < _lootTiles.Length; i++)
            {
                bool isUsed = i < _lootSlots.Count;
                _lootTiles[i].gameObject.SetActive(isUsed);
                if (isUsed)
                    _lootTiles[i].Show(Loot.Slots[_lootSlots[i]]);
            }

            _equipButton.interactable = Selected != Nothing;
            _dropButton.interactable = Selected != Nothing;
            _dropOneButton.interactable = Selected != Nothing;
            bool vanishes = Selected != Nothing && slots[Selected].IsFree;
            _dropLabel.text = vanishes ? "Discard" : "Drop";
            _dropOneLabel.text = vanishes ? "Discard one" : "Drop one";
            _messageLabel.text = Message;
        }

        private void ShowView(bool isShown)
        {
            if (_view != null)
                _view.SetActive(isShown);
        }
    }
}
