using FishNet.Managing;
using FishNet.Object;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// Graybox raid-state HUD (Phase 2): the local Raider's current Layer, plus
    /// a fade on every door or Waygate transit, and the nearby Waygate cooldown. Client-local and read-only - it reads the
    /// replicated <see cref="LayerMember"/> of the owned Raider, and fades on the
    /// owner's predicted transit (<see cref="RaiderMovement.LocalTransit"/>)
    /// so the fade hides the jump rather than trailing the Layer SyncVar. IMGUI on purpose:
    /// Phase 6 replaces all of it. Later Phase 2 slices add Waygate cooldown,
    /// Exfil countdown and Hatch channel lines here.
    /// </summary>
    public sealed class RaidHud : MonoBehaviour
    {
        [SerializeField]
        private NetworkManager _networkManager;
        [SerializeField]
        private ScreenFade _fade;

        /// <summary>The Waygate line shows while the Raider is this close to a gate.</summary>
        public const float WaygateHudRadius = 6f;
        /// <summary>The Hatch prompt shows while the Raider is this close to a Hatch.</summary>
        public const float HatchHudRadius = 4f;
        /// <summary>The same for a loot container.</summary>
        public const float ContainerHudRadius = 4f;

        private NetworkObject _owned;
        private RaiderMovement _ownedMovement;
        private int _lastLayer = int.MinValue;

        public void SetNetworkManager(NetworkManager networkManager) => _networkManager = networkManager;

        public void SetFade(ScreenFade fade) => _fade = fade;

        /// <summary>The locally owned Raider, or null. Re-acquired after death/respawn.</summary>
        public NetworkObject OwnedRaider => _owned;

        /// <summary>The items a Raider uses in the raid, and its Remnants. Empty without a Raider.</summary>
        public string ItemsText
        {
            get
            {
                if (_owned == null)
                    return string.Empty;
                RaiderInventory inventory = _owned.GetComponent<RaiderInventory>();
                return "Shield Cells: " + inventory.CountOf(ItemId.ShieldCell) + " (Q)"
                    + " | Bandages: " + inventory.CountOf(ItemId.Bandage) + ", Medkits: " + inventory.CountOf(ItemId.Medkit) + " (F)"
                    + " | Hatch Keys: " + inventory.CountOf(ItemId.HatchKey)
                    + " | Choir Remnants: " + inventory.CountOf(LootFamily.ChoirRemnants);
            }
        }

        /// <summary>The gun in hand, its magazine and the ammo left for it. Empty without a Raider.</summary>
        public string WeaponText
        {
            get
            {
                if (_owned == null)
                    return string.Empty;
                RaiderWeapon weapon = _owned.GetComponent<RaiderWeapon>();
                ItemStack gun = weapon.InHand;
                if (gun.IsEmpty)
                    return "No weapon";

                string text = ItemText.NameOf(gun.Id);
                if (WeaponCatalog.TryGet(gun.Id, out WeaponDefinition definition))
                {
                    text += ": " + gun.Rounds + "/" + ItemCatalog.Get(gun.Id).Magazine
                        + " | " + ItemText.NameOf(definition.Ammo) + ": " + _owned.GetComponent<RaiderInventory>().CountOf(definition.Ammo);
                }

                return text + (weapon.IsReloading
                    ? " | Reloading " + Mathf.RoundToInt(weapon.ReloadProgress * 100f) + "%"
                    : " | Reload (R), swap (X)");
            }
        }

        private void Update()
        {
            if (_owned == null || !_owned.IsSpawned)
                Acquire(Raider.FindOwned(_networkManager));

            if (_owned == null)
                return;

            LayerMember member = _owned.GetComponent<LayerMember>();
            _lastLayer = member != null ? member.LayerId : LayerMember.Surface;
        }

        private void Acquire(NetworkObject owned)
        {
            if (_ownedMovement != null)
                _ownedMovement.LocalTransit -= OnLocalTransit;

            _owned = owned;
            _ownedMovement = owned != null ? owned.GetComponent<RaiderMovement>() : null;
            _lastLayer = int.MinValue;

            if (_ownedMovement != null)
                _ownedMovement.LocalTransit += OnLocalTransit;
        }

        private void OnLocalTransit()
        {
            if (_fade != null)
                _fade.Trigger();
        }

        private void OnDisable() => Acquire(null);

        private void OnGUI()
        {
            if (_owned == null)
                return;

            float y = 40f;
            Color previous = GUI.color;
            GUI.color = Color.white;
            GUI.Label(new Rect(10f, y, 400f, 22f), "Layer: " + LayerInfo.NameOf(_lastLayer == int.MinValue ? LayerMember.Surface : _lastLayer));
            y += 22f;

            Waygate gate = Waygate.FindNearest(_owned.transform.position, _networkManager, WaygateHudRadius);
            if (gate != null)
            {
                float remaining = gate.CooldownRemainingSeconds;
                string gateLine = "Waygate: ready (E)";
                if (remaining > 0f)
                {
                    gateLine = "Waygate: cooling down " + Mathf.CeilToInt(remaining) + "s";
                    if (gate.UseBy(RaiderInventory.WornRelicOf(_owned)) != GateUse.Refused)
                        gateLine += ", your Relic opens it (E)";
                }

                GUI.Label(new Rect(10f, y, 400f, 22f), gateLine);
                y += 22f;
            }

            // Hatch (#39): the channel progress or a prompt at a nearby Hatch.
            Hatch hatch = Hatch.FindNearest(_owned.transform.position, _networkManager, HatchHudRadius);
            if (hatch != null)
            {
                string hatchLine;
                if (hatch.IsChannelling && hatch.ChannellerId == _owned.ObjectId)
                    hatchLine = "Hatch: opening " + Mathf.RoundToInt(hatch.ChannelProgress * 100f) + "% (stay close, don't get hit)";
                else
                    hatchLine = _owned.GetComponent<RaiderInventory>().CountOf(ItemId.HatchKey) > 0
                        ? "Hatch nearby (E to open)"
                        : "Hatch nearby (needs a Hatch Key)";
                GUI.Label(new Rect(10f, y, 500f, 22f), hatchLine);
                y += 22f;
            }

            GUI.Label(new Rect(10f, y, 800f, 22f), WeaponText);
            y += 22f;
            GUI.Label(new Rect(10f, y, 800f, 22f), ItemsText);
            y += 22f;

            if (LootHolder.FindInReach(_ownedMovement, holder => holder.HasItems) != null)
            {
                GUI.Label(new Rect(10f, y, 400f, 22f), "Items in reach (Tab to open)");
                y += 22f;
            }

            // A container (#90) nobody has searched yet. Once open, it is the line above.
            LootContainer container = LootContainer.FindNearest(_owned.transform.position, _networkManager, ContainerHudRadius);
            if (container != null && !container.IsOpen)
            {
                string containerLine = "Container nearby (E to search)";
                if (container.IsChannelling)
                {
                    containerLine = container.ChannellerId == _owned.ObjectId
                        ? "Searching: " + Mathf.RoundToInt(container.ChannelProgress * 100f) + "% (stay close, don't get hit)"
                        : "Container: someone is searching it";
                }

                GUI.Label(new Rect(10f, y, 500f, 22f), containerLine);
                y += 22f;
            }

            RaiderItemUse use = _owned.GetComponent<RaiderItemUse>();
            if (use.IsUsing)
            {
                GUI.Label(new Rect(10f, y, 500f, 22f), "Using a " + ItemText.NameOf(use.Item)
                    + ": " + Mathf.RoundToInt(use.Progress * 100f) + "% (can't fire)");
                y += 22f;
            }

            // Exfil (#38): every observed site that is counting down or departing.
            Vector3 position = _owned.transform.position;
            foreach (ExfilSite site in ExfilSite.Active)
            {
                if (site == null || site.NetworkManager != _networkManager || site.State == ExfilState.Idle)
                    continue;
                Vector3 offset = site.transform.position - position;
                offset.y = 0f;
                bool inZone = offset.sqrMagnitude <= ExfilSite.ZoneRadius * ExfilSite.ZoneRadius;
                string text = site.State == ExfilState.Called
                    ? "Exfil called: " + Mathf.CeilToInt(site.CountdownRemainingSeconds) + "s"
                    : "Exfil departing";
                GUI.Label(new Rect(10f, y, 400f, 22f), text + (inZone ? " (in zone)" : " (" + Mathf.RoundToInt(offset.magnitude) + " m)"));
                y += 22f;
            }
            GUI.color = previous;
        }
    }
}
