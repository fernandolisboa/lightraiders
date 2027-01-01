using System.Collections.Generic;
using LightRaiders.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LightRaiders
{
    /// <summary>
    /// The Fold as players see it (#92): full screen whenever they have no raid to be in. On its first tab they click
    /// what to take from their Stash, see what the Raider will have, and press Raid; the others are the stations of
    /// <see cref="StationScreen"/>. Client-local; it works without its view, which tests rely on.
    /// </summary>
    [RequireComponent(typeof(FoldClient), typeof(StationScreen))]
    public sealed class FoldScreen : MonoBehaviour
    {
        private const int Nothing = -1;

        [SerializeField]
        private GameObject _view;
        [SerializeField]
        private ItemTile[] _stashTiles = new ItemTile[0];
        /// <summary>One per slot of <see cref="InventorySlots"/>, in that order.</summary>
        [SerializeField]
        private ItemTile[] _slotTiles = new ItemTile[0];
        [SerializeField]
        private Button _putBackButton;
        [SerializeField]
        private Button _putBackOneButton;
        [SerializeField]
        private Button _raidButton;
        [SerializeField]
        private Text _ownedLabel;
        [SerializeField]
        private Text _lastRaidLabel;
        [SerializeField]
        private Text _messageLabel;
        [SerializeField]
        private GameObject _loadoutPanel;
        /// <summary>One per <see cref="FoldTab"/>, in that order.</summary>
        [SerializeField]
        private Button[] _tabButtons = new Button[0];

        private FoldClient _fold;
        private StationScreen _stations;
        private LoadoutPicker _picker;
        private Refusal _refusal;

        /// <summary>The loadout slot picked first, waiting for a place to go or a button; -1 for none.</summary>
        public int Selected { get; private set; } = Nothing;

        public FoldTab Tab { get; private set; }

        public string Message => _refusal != Refusal.None ? ItemText.Of(_refusal) : FoldText.StatusOf(_fold);

        /// <summary>Authoring seam: the generator hands the view's parts here.</summary>
        public void SetView(
            GameObject view, ItemTile[] stashTiles, ItemTile[] slotTiles, Button putBack, Button putBackOne, Button raid,
            Text owned, Text lastRaid, Text message)
        {
            _view = view;
            _stashTiles = stashTiles;
            _slotTiles = slotTiles;
            _putBackButton = putBack;
            _putBackOneButton = putBackOne;
            _raidButton = raid;
            _ownedLabel = owned;
            _lastRaidLabel = lastRaid;
            _messageLabel = message;
        }

        /// <summary>Authoring seam: the generator hands the tabs here.</summary>
        public void SetTabs(GameObject loadoutPanel, Button[] tabButtons)
        {
            _loadoutPanel = loadoutPanel;
            _tabButtons = tabButtons;
        }

        public void OpenTab(FoldTab tab)
        {
            Tab = tab;
            Selected = Nothing;
            _refusal = Refusal.None;
            _stations.Open(tab);
        }

        /// <summary>Adds an item of the Stash to the loadout, or hands it to the station of the open tab.</summary>
        public void ClickStash(int slot)
        {
            if (Tab != FoldTab.Loadout)
            {
                _stations.ClickStash(slot);
                return;
            }

            if (!CanPick)
                return;
            Selected = Nothing;
            _refusal = _fold.Picker.Pick(slot);
        }

        /// <summary>Picks an item of the loadout up with the first click, and puts it in the slot of the second.</summary>
        public void ClickSlot(int slot)
        {
            if (!CanPick)
                return;

            _refusal = Refusal.None;
            if (Selected == Nothing)
            {
                // What is free is only shown: it is not the player's to move.
                if (!_fold.Picker.Loadout[slot].IsEmpty)
                    Selected = slot;
                return;
            }

            if (slot != Selected)
                _refusal = _fold.Picker.Place(Selected, slot);
            Selected = Nothing;
        }

        /// <summary>Returns the whole stack to the Stash.</summary>
        public void PutBackSelected() => PutBack(onlyOne: false);

        /// <summary>Returns one of the stack, which stays selected.</summary>
        public void PutBackOneSelected() => PutBack(onlyOne: true);

        public void ClickRaid()
        {
            _refusal = Refusal.None;
            Selected = Nothing;
            _fold.RequestRaid();
        }

        /// <summary>Not while the server answers: it has the loadout as it was.</summary>
        private bool CanPick => _fold.HasProfile && _fold.IsInFold && !_fold.IsEntering;

        private void PutBack(bool onlyOne)
        {
            if (!CanPick || Selected == Nothing)
                return;
            _refusal = _fold.Picker.PutBack(Selected, onlyOne);
            if (_fold.Picker.Loadout[Selected].IsEmpty)
                Selected = Nothing;
        }

        private void Awake()
        {
            _fold = GetComponent<FoldClient>();
            _stations = GetComponent<StationScreen>();
            for (int i = 0; i < _stashTiles.Length; i++)
            {
                int slot = i;
                _stashTiles[i].Clicked += () => ClickStash(slot);
            }

            for (int i = 0; i < _slotTiles.Length; i++)
            {
                int slot = i;
                _slotTiles[i].Clicked += () => ClickSlot(slot);
            }

            if (_view == null)
                return;
            _putBackButton.onClick.AddListener(PutBackSelected);
            _putBackOneButton.onClick.AddListener(PutBackOneSelected);
            _raidButton.onClick.AddListener(ClickRaid);
            for (int i = 0; i < _tabButtons.Length; i++)
            {
                var tab = (FoldTab)i;
                _tabButtons[i].onClick.AddListener(() => OpenTab(tab));
            }
        }

        private void Update()
        {
            // A new profile starts the loadout over.
            if (_picker != _fold.Picker)
            {
                _picker = _fold.Picker;
                Selected = Nothing;
                _refusal = Refusal.None;
            }

            if (_view == null)
                return;
            _view.SetActive(_fold.IsInFold);
            if (_fold.IsInFold)
                Draw();
        }

        private void Draw()
        {
            for (int i = 0; i < _tabButtons.Length; i++)
                _tabButtons[i].interactable = i != (int)Tab;
            _loadoutPanel.SetActive(Tab == FoldTab.Loadout);
            _stations.Draw();

            // The stations work on the whole Stash; the loadout tab shows what is left of it to take.
            IReadOnlyList<ItemStack> stash = !_fold.HasProfile
                ? new ItemStack[0]
                : Tab == FoldTab.Loadout ? _fold.Picker.Stash : _fold.Profile.Stash;
            for (int i = 0; i < _stashTiles.Length; i++)
            {
                _stashTiles[i].gameObject.SetActive(i < stash.Count || i < Stash.Capacity);
                _stashTiles[i].Show(i < stash.Count ? stash[i] : default, i == _stations.SelectedSlot);
            }

            IReadOnlyList<ItemStack> entering = _fold.HasProfile ? _fold.Picker.Entering : new ItemStack[InventorySlots.Count];
            int existing = InventorySlots.FirstCarried + Inventory.CarriedSlotsWith(entering[InventorySlots.Backpack]);
            for (int i = 0; i < _slotTiles.Length; i++)
            {
                _slotTiles[i].gameObject.SetActive(i < existing);
                _slotTiles[i].Show(entering[i], i == Selected, InventorySlots.WornAt(i));
            }

            _putBackButton.interactable = Selected != Nothing;
            _putBackOneButton.interactable = Selected != Nothing;
            _raidButton.interactable = _fold.MayEnterRaid;
            _ownedLabel.text = FoldText.OwnedOf(_fold.Profile);
            _lastRaidLabel.text = _fold.LastRaid is RaidEndedBroadcast raid ? FoldText.Of(raid) : string.Empty;
            _messageLabel.text = Message;
        }
    }
}
