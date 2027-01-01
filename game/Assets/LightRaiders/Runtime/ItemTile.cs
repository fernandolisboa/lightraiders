using System;
using LightRaiders.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LightRaiders
{
    /// <summary>One slot on a screen (#89): a colored tile with text until Phase 6 brings icons.</summary>
    public sealed class ItemTile : MonoBehaviour
    {
        private static readonly Color EmptyColor = new Color(0.16f, 0.16f, 0.18f, 0.9f);

        [SerializeField]
        private Button _button;
        [SerializeField]
        private Image _background;
        [SerializeField]
        private Text _label;

        private ItemStack _stack;
        private WornKind _wears;
        private bool _isSelected;

        public event Action Clicked;

        /// <summary>Authoring seam for the generator.</summary>
        public void SetParts(Button button, Image background, Text label)
        {
            _button = button;
            _background = background;
            _label = label;
            Draw();
        }

        /// <param name="wears">What an empty slot is for; None for a slot that takes anything.</param>
        public void Show(ItemStack stack, bool isSelected = false, WornKind wears = WornKind.None)
        {
            if (stack == _stack && isSelected == _isSelected && wears == _wears)
                return;
            _stack = stack;
            _wears = wears;
            _isSelected = isSelected;
            Draw();
        }

        private void Awake() => _button.onClick.AddListener(() => Clicked?.Invoke());

        private void Draw()
        {
            Color color = _stack.IsEmpty ? EmptyColor : ColorOf(ItemCatalog.Get(_stack.Id).Family);
            _background.color = _isSelected ? Color.Lerp(color, Color.white, 0.45f) : color;
            if (_stack.IsEmpty)
                _label.text = _wears == WornKind.None ? string.Empty : _wears.ToString();
            else
                _label.text = ItemText.Of(_stack);
        }

        private static Color ColorOf(LootFamily family)
        {
            switch (family)
            {
                case LootFamily.Materials: return new Color(0.42f, 0.36f, 0.28f);
                case LootFamily.Valuables: return new Color(0.62f, 0.48f, 0.10f);
                case LootFamily.Equipment: return new Color(0.20f, 0.38f, 0.58f);
                case LootFamily.Consumables: return new Color(0.18f, 0.48f, 0.28f);
                case LootFamily.ChoirRemnants: return new Color(0.45f, 0.28f, 0.62f);
                case LootFamily.Relics: return new Color(0.64f, 0.22f, 0.24f);
                default: throw new ArgumentOutOfRangeException(nameof(family), family, null);
            }
        }
    }
}
