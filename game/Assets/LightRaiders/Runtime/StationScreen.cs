using System.Collections.Generic;
using System.Linq;
using LightRaiders.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LightRaiders
{
    /// <summary>The tabs of the Fold.</summary>
    public enum FoldTab
    {
        Loadout,
        Workbench,
        Recycler,
        Trader
    }

    /// <summary>
    /// The Workbench, the Recycler and the Trader (#93), as one panel whose content follows the tab. The player picks a
    /// recipe, an offer or an item of the Stash, reads what would happen, and confirms. Every change the server makes
    /// drops the pick, so a click repeated late finds nothing to do. <see cref="FoldScreen"/> draws it; it works
    /// without its view, which tests rely on.
    /// </summary>
    [RequireComponent(typeof(FoldClient))]
    public sealed class StationScreen : MonoBehaviour
    {
        private const int Nothing = -1;

        [SerializeField]
        private GameObject _panel;
        [SerializeField]
        private Text _titleLabel;
        [SerializeField]
        private ItemTile[] _offerTiles = new ItemTile[0];
        [SerializeField]
        private Text _detailsLabel;
        [SerializeField]
        private Button _actButton;
        [SerializeField]
        private Button _actOneButton;
        [SerializeField]
        private Text _messageLabel;

        private FoldClient _fold;
        private Text _actText;
        private FoldTab _tab;
        private ItemId _offer;
        private StationAction _asked;
        private string _done;

        /// <summary>What the picked request would meet, and what to say about it. Null when they have to be worked out again.</summary>
        private string _details;
        private StationRefusal _verdict;
        private StationRefusal _verdictOnOne;

        /// <summary>The Stash slot picked to recycle or sell; -1 for none.</summary>
        public int SelectedSlot { get; private set; } = Nothing;

        /// <summary>What is for crafting or for sale at this station, in the order of its tiles.</summary>
        public IReadOnlyList<ItemId> Offers
        {
            get
            {
                if (_tab == FoldTab.Workbench)
                    return EconomyTuning.Recipes.Keys.ToArray();
                return _tab == FoldTab.Trader ? EconomyTuning.Offers.Keys.ToArray() : new ItemId[0];
            }
        }

        public bool MayAct => _fold.MayUseStations && Details.Length > 0 && _verdict == StationRefusal.None;

        /// <summary>Whether one of the picked stack can be recycled on its own.</summary>
        public bool MayActOnOne =>
            _fold.MayUseStations && _tab == FoldTab.Recycler && TryPicked(out _, out ItemStack item) && item.Count > 1
            && Details.Length > 0 && _verdictOnOne == StationRefusal.None;

        /// <summary>What the picked request takes and gives; empty with nothing picked.</summary>
        public string Details
        {
            get
            {
                if (_details != null)
                    return _details;
                if (!TryPicked(out StationAction action, out ItemStack item))
                    return _details = string.Empty;

                _verdict = VerdictOn(action, item);
                _verdictOnOne = VerdictOn(action, item.WithCount(1));
                return _details = StationText.Describe(action, item, StandIn(), _verdict);
            }
        }

        /// <summary>The outcome of the latest request, unless something is more urgent.</summary>
        public string Message
        {
            get
            {
                if (_done == null || _fold.IsAwaitingStation || !_fold.Profile.IsSaved)
                    return FoldText.StatusOf(_fold);
                return _fold.StationRefusal == StationRefusal.None ? _done : StationText.Of(_fold.StationRefusal, _asked);
            }
        }

        /// <summary>Authoring seam: the generator hands the panel's parts here.</summary>
        public void SetView(GameObject panel, Text title, ItemTile[] offerTiles, Text details, Button act, Button actOne, Text message)
        {
            _panel = panel;
            _titleLabel = title;
            _offerTiles = offerTiles;
            _detailsLabel = details;
            _actButton = act;
            _actOneButton = actOne;
            _messageLabel = message;
        }

        /// <summary>Shows the station of a tab; none for the loadout.</summary>
        public void Open(FoldTab tab)
        {
            _tab = tab;
            _done = null;
            Drop();
        }

        public void ClickOffer(int index)
        {
            IReadOnlyList<ItemId> offers = Offers;
            if (!_fold.MayUseStations || index < 0 || index >= offers.Count)
                return;
            Drop();
            _done = null;
            _offer = offers[index];
        }

        /// <summary>Only the Recycler and the Trader take items of the Stash.</summary>
        public void ClickStash(int slot)
        {
            if (!_fold.MayUseStations || (_tab != FoldTab.Recycler && _tab != FoldTab.Trader) || slot < 0 || slot >= _fold.Profile.Stash.Length)
                return;
            Drop();
            _done = null;
            SelectedSlot = slot;
        }

        /// <summary>Crafts, buys, recycles or sells what is picked.</summary>
        public void Act()
        {
            if (MayAct && TryPicked(out StationAction action, out ItemStack item))
                Ask(action, item);
        }

        /// <summary>Recycles one of the picked stack.</summary>
        public void ActOnOne()
        {
            if (MayActOnOne && TryPicked(out StationAction action, out ItemStack item))
                Ask(action, item.WithCount(1));
        }

        /// <summary>Puts the current state into the panel, which is hidden on the loadout tab.</summary>
        public void Draw()
        {
            if (_panel == null)
                return;
            _panel.SetActive(_tab != FoldTab.Loadout);
            if (_tab == FoldTab.Loadout)
                return;

            IReadOnlyList<ItemId> offers = Offers;
            for (int i = 0; i < _offerTiles.Length; i++)
            {
                _offerTiles[i].gameObject.SetActive(i < offers.Count);
                if (i < offers.Count)
                    _offerTiles[i].Show(ShownFor(offers[i]), offers[i] == _offer);
            }

            bool hasPick = TryPicked(out StationAction action, out _);
            _titleLabel.text = StationText.TitleOf(_tab);
            _detailsLabel.text = Details;
            _actText.text = StationText.VerbOf(hasPick ? action : DefaultAction);
            _actButton.interactable = MayAct;
            _actOneButton.gameObject.SetActive(_tab == FoldTab.Recycler);
            _actOneButton.interactable = MayActOnOne;
            _messageLabel.text = Message;
        }

        private StationAction DefaultAction
        {
            get
            {
                if (_tab == FoldTab.Workbench)
                    return StationAction.Craft;
                return _tab == FoldTab.Recycler ? StationAction.Recycle : StationAction.Buy;
            }
        }

        private ItemStack ShownFor(ItemId offer) =>
            _tab == FoldTab.Trader ? EconomyTuning.Offers[offer].Lot : new ItemStack(offer);

        private bool TryPicked(out StationAction action, out ItemStack item)
        {
            action = DefaultAction;
            item = default;
            if (!_fold.HasProfile)
                return false;

            if (_offer != ItemId.None)
            {
                item = new ItemStack(_offer);
                return true;
            }

            if (SelectedSlot == Nothing || SelectedSlot >= _fold.Profile.Stash.Length)
                return false;
            if (_tab == FoldTab.Trader)
                action = StationAction.Sell;
            item = _fold.Profile.Stash[SelectedSlot];
            return true;
        }

        private void Ask(StationAction action, ItemStack item)
        {
            if (!_fold.RequestStation(action, item))
                return;
            _asked = action;
            _done = StationText.Done(action, item);
        }

        private Profile StandIn() => Profile.StandIn(_fold.Profile.Stash, _fold.Profile.Lumens);

        /// <summary>What the stations themselves would answer, asked on a stand-in that nothing comes of.</summary>
        private StationRefusal VerdictOn(StationAction action, ItemStack item) => Stations.Apply(StandIn(), action, item);

        private void Drop()
        {
            _offer = ItemId.None;
            SelectedSlot = Nothing;
            _details = null;
        }

        private void OnProfileChanged()
        {
            Drop();
            // Without a profile the connection is gone, and with it whatever was asked.
            if (!_fold.HasProfile)
                _done = null;
        }

        private void Awake()
        {
            _fold = GetComponent<FoldClient>();
            _fold.ProfileChanged += OnProfileChanged;
            for (int i = 0; i < _offerTiles.Length; i++)
            {
                int index = i;
                _offerTiles[i].Clicked += () => ClickOffer(index);
            }

            if (_panel == null)
                return;
            // The generator leaves the panel inactive.
            _actText = _actButton.GetComponentInChildren<Text>(includeInactive: true);
            _actButton.onClick.AddListener(Act);
            _actOneButton.onClick.AddListener(ActOnOne);
        }

        private void OnDestroy()
        {
            if (_fold != null)
                _fold.ProfileChanged -= OnProfileChanged;
        }
    }
}
