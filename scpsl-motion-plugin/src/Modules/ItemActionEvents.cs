using System;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using MotionLabSL.Core;

namespace MotionLabSL.Modules
{
    internal sealed class ItemActionEvents
    {
        private readonly Func<Player, PlayerMotionHost?> _getHost;

        public ItemActionEvents(Func<Player, PlayerMotionHost?> getHost) => _getHost = getHost;

        public void Enable()
        {
            PlayerEvents.ReloadingWeapon += OnReloading;
            PlayerEvents.UsingItem += OnUsing;
            PlayerEvents.UsedItem += OnUsed;
            PlayerEvents.CancelledUsingItem += OnCancelled;
            PlayerEvents.ChangedItem += OnChangedItem;
            PlayerEvents.ThrewProjectile += OnThrew;
            PlayerEvents.ToggledFlashlight += OnFlashlight;
            PlayerEvents.ToggledRadio += OnRadio;
            PlayerEvents.FlippedCoin += OnCoin;
            PlayerEvents.InspectedKeycard += OnKeycard;
            PlayerEvents.InteractedScp330 += OnCandy;
        }

        public void Disable()
        {
            PlayerEvents.ReloadingWeapon -= OnReloading;
            PlayerEvents.UsingItem -= OnUsing;
            PlayerEvents.UsedItem -= OnUsed;
            PlayerEvents.CancelledUsingItem -= OnCancelled;
            PlayerEvents.ChangedItem -= OnChangedItem;
            PlayerEvents.ThrewProjectile -= OnThrew;
            PlayerEvents.ToggledFlashlight -= OnFlashlight;
            PlayerEvents.ToggledRadio -= OnRadio;
            PlayerEvents.FlippedCoin -= OnCoin;
            PlayerEvents.InspectedKeycard -= OnKeycard;
            PlayerEvents.InteractedScp330 -= OnCandy;
        }

        private void OnReloading(PlayerReloadingWeaponEventArgs ev)
        {
            if (ev.IsAllowed)
                _getHost(ev.Player)?.ItemActions.StartReload(ev.FirearmItem);
        }

        private void OnUsing(PlayerUsingItemEventArgs ev)
        {
            if (ev.IsAllowed)
                _getHost(ev.Player)?.ItemActions.StartUsing(ev.UsableItem);
        }

        private void OnUsed(PlayerUsedItemEventArgs ev) => _getHost(ev.Player)?.ItemActions.ReportUsed(ev.UsableItem);
        private void OnCancelled(PlayerCancelledUsingItemEventArgs ev) => _getHost(ev.Player)?.ItemActions.CancelUsing(ev.UsableItem);
        private void OnChangedItem(PlayerChangedItemEventArgs ev) => _getHost(ev.Player)?.ItemActions.HandleItemChanged(ev.OldItem, ev.NewItem);

        private void OnThrew(PlayerThrewProjectileEventArgs ev)
        {
            string? label = ev.ThrowableItem.Type switch
            {
                ItemType.GrenadeHE => "游戏内爆破弹",
                ItemType.GrenadeFlash => "闪光弹",
                ItemType.SCP018 => "SCP-018",
                ItemType.SCP2176 => "SCP-2176",
                ItemType.Snowball => "雪球",
                _ => null
            };
            _getHost(ev.Player)?.ItemNotices.Notify(ItemHudKind.Projectile, "已投出", label);
        }

        private void OnFlashlight(PlayerToggledFlashlightEventArgs ev) => _getHost(ev.Player)?.ItemNotices.Notify(ItemHudKind.Flashlight, ev.NewState ? "已开启" : "已关闭");
        private void OnRadio(PlayerToggledRadioEventArgs ev) => _getHost(ev.Player)?.ItemNotices.Notify(ItemHudKind.Radio, ev.NewState ? "已开启" : "已关闭");
        private void OnCoin(PlayerFlippedCoinEventArgs ev) => _getHost(ev.Player)?.ItemNotices.Notify(ItemHudKind.Coin, ev.IsTails ? "反面" : "正面");
        private void OnKeycard(PlayerInspectedKeycardEventArgs ev) => _getHost(ev.Player)?.ItemNotices.Notify(ItemHudKind.Keycard, "正在检视");
        private void OnCandy(PlayerInteractedScp330EventArgs ev) => _getHost(ev.Player)?.ItemNotices.Notify(ItemHudKind.Candy, "已交互", "SCP-330 糖果碗");
    }
}
