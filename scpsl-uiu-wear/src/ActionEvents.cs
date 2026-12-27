using System;
using LabApi.Events.Arguments.PlayerEvents;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using UiuMotion;

public sealed partial class UiuWear {
    bool TryGetRig(Player player,out Shell rig){
        rig=null;
        if(player==null)return false;
        for(int i=0;i<active.Count;i++){
            var s=active[i];
            if(s.player!=player || !s.Valid)continue;
            rig=s;
            s.Wake();
            return true;
        }
        return false;
    }
    void StartActions(){
        PlayerEvents.SearchingPickup += OnSearchingPickup;
        PlayerEvents.PickingUpItem += OnPickingUpItem;
        PlayerEvents.Jumped += OnPlayerJumped;
        PlayerEvents.AimedWeapon += OnPlayerAimedWeapon;
        PlayerEvents.ShotWeapon += OnPlayerShotWeapon;
        PlayerEvents.DryFiredWeapon += OnPlayerDryFiredWeapon;
        PlayerEvents.ReloadingWeapon += OnPlayerReloadingWeapon;
        PlayerEvents.ReloadedWeapon += OnPlayerReloadedWeapon;
        PlayerEvents.UnloadingWeapon += OnPlayerUnloadingWeapon;
        PlayerEvents.SpinnedRevolver += OnPlayerSpinnedRevolver;
        PlayerEvents.ThrowingProjectile += OnPlayerThrowingProjectile;
        PlayerEvents.UsingItem += OnPlayerUsingItem;
        PlayerEvents.UsedItem += OnPlayerUsedItem;
        PlayerEvents.CancelledUsingItem += OnPlayerCancelledUsingItem;
        PlayerEvents.ChangedItem += OnPlayerChangedItem;
        PlayerEvents.FlippedCoin += OnPlayerFlippedCoin;
        PlayerEvents.ToggledFlashlight += OnPlayerToggledFlashlight;
        PlayerEvents.InspectedItem += OnPlayerInspectedItem;
        PlayerEvents.InteractingDoor += OnPlayerInteractingDoor;
        PlayerEvents.InteractingElevator += OnPlayerInteractingElevator;
        PlayerEvents.InteractingLocker += OnPlayerInteractingLocker;
        PlayerEvents.InteractingGenerator += OnPlayerInteractingGenerator;
        PlayerEvents.InteractingWarheadLever += OnPlayerInteractingWarheadLever;
        PlayerEvents.InteractingScp330 += OnPlayerInteractingScp330;
        PlayerEvents.InspectingKeycard += OnPlayerInspectingKeycard;
        PlayerEvents.PickedUpItem += OnPlayerPickedUpItem;
        PlayerEvents.PickedUpArmor += OnPlayerPickedUpArmor;
        PlayerEvents.DroppedItem += OnPlayerDroppedItem;
        PlayerEvents.ProcessedJailbirdMessage += OnPlayerJailbird;
        PlayerEvents.ProcessedScp1509Message += OnPlayerScp1509;
        PlayerEvents.ToggledDisruptorFiringMode += OnPlayerToggledDisruptorMode;
        PlayerEvents.ToggledRadio += OnPlayerToggledRadio;
        PlayerEvents.ChangedRadioRange += OnPlayerChangedRadioRange;
    }
    void StopActions(){
        PlayerEvents.SearchingPickup -= OnSearchingPickup;
        PlayerEvents.PickingUpItem -= OnPickingUpItem;
        PlayerEvents.Jumped -= OnPlayerJumped;
        PlayerEvents.AimedWeapon -= OnPlayerAimedWeapon;
        PlayerEvents.ShotWeapon -= OnPlayerShotWeapon;
        PlayerEvents.DryFiredWeapon -= OnPlayerDryFiredWeapon;
        PlayerEvents.ReloadingWeapon -= OnPlayerReloadingWeapon;
        PlayerEvents.ReloadedWeapon -= OnPlayerReloadedWeapon;
        PlayerEvents.UnloadingWeapon -= OnPlayerUnloadingWeapon;
        PlayerEvents.SpinnedRevolver -= OnPlayerSpinnedRevolver;
        PlayerEvents.ThrowingProjectile -= OnPlayerThrowingProjectile;
        PlayerEvents.UsingItem -= OnPlayerUsingItem;
        PlayerEvents.UsedItem -= OnPlayerUsedItem;
        PlayerEvents.CancelledUsingItem -= OnPlayerCancelledUsingItem;
        PlayerEvents.ChangedItem -= OnPlayerChangedItem;
        PlayerEvents.FlippedCoin -= OnPlayerFlippedCoin;
        PlayerEvents.ToggledFlashlight -= OnPlayerToggledFlashlight;
        PlayerEvents.InspectedItem -= OnPlayerInspectedItem;
        PlayerEvents.InteractingDoor -= OnPlayerInteractingDoor;
        PlayerEvents.InteractingElevator -= OnPlayerInteractingElevator;
        PlayerEvents.InteractingLocker -= OnPlayerInteractingLocker;
        PlayerEvents.InteractingGenerator -= OnPlayerInteractingGenerator;
        PlayerEvents.InteractingWarheadLever -= OnPlayerInteractingWarheadLever;
        PlayerEvents.InteractingScp330 -= OnPlayerInteractingScp330;
        PlayerEvents.InspectingKeycard -= OnPlayerInspectingKeycard;
        PlayerEvents.PickedUpItem -= OnPlayerPickedUpItem;
        PlayerEvents.PickedUpArmor -= OnPlayerPickedUpArmor;
        PlayerEvents.DroppedItem -= OnPlayerDroppedItem;
        PlayerEvents.ProcessedJailbirdMessage -= OnPlayerJailbird;
        PlayerEvents.ProcessedScp1509Message -= OnPlayerScp1509;
        PlayerEvents.ToggledDisruptorFiringMode -= OnPlayerToggledDisruptorMode;
        PlayerEvents.ToggledRadio -= OnPlayerToggledRadio;
        PlayerEvents.ChangedRadioRange -= OnPlayerChangedRadioRange;
    }
    private void OnSearchingPickup(PlayerSearchingPickupEventArgs ev)
    {
        if (ev.Pickup != null && HeldPropRig.IsDecorativePickup(ev.Pickup.Serial))
            ev.IsAllowed = false;
    }

    private void OnPickingUpItem(PlayerPickingUpItemEventArgs ev)
    {
        if (ev.Pickup != null && HeldPropRig.IsDecorativePickup(ev.Pickup.Serial))
            ev.IsAllowed = false;
    }

    private void OnPlayerJumped(PlayerJumpedEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Jump();
    }

    private void OnPlayerAimedWeapon(PlayerAimedWeaponEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.SetAiming(ev.Aiming);
    }

    private void OnPlayerShotWeapon(PlayerShotWeaponEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerShoot();
    }

    private void OnPlayerReloadingWeapon(PlayerReloadingWeaponEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerReload();
    }

    private void OnPlayerReloadedWeapon(PlayerReloadedWeaponEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.StopReload();
    }

    private void OnPlayerThrowingProjectile(PlayerThrowingProjectileEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerThrow(ev.FullForce);
    }

    private void OnPlayerUsingItem(PlayerUsingItemEventArgs ev)
    {
        if (!TryGetRig(ev.Player, out Shell rig)) return;
        ItemType t = ev.UsableItem != null ? ev.UsableItem.Type : ItemType.Medkit;
        rig.Actions.StartMedical(t);
    }

    private void OnPlayerUsedItem(PlayerUsedItemEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.StopMedical();
    }

    private void OnPlayerCancelledUsingItem(PlayerCancelledUsingItemEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.StopMedical();
    }

    private void OnPlayerChangedItem(PlayerChangedItemEventArgs ev)
    {
        if (!TryGetRig(ev.Player, out Shell rig)) return;
        if (ev.NewItem != null)
            rig.Actions.SetEquippedItem(ev.NewItem.Type, ev.NewItem.Category);
        else
            rig.Actions.SetEquippedItem(ItemType.None, ItemCategory.None);
    }

    private void OnPlayerInteractingDoor(PlayerInteractingDoorEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerInteract();
    }

    private void OnPlayerInspectingKeycard(PlayerInspectingKeycardEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerInteract();
    }

    private void OnPlayerJailbird(PlayerProcessedJailbirdMessageEventArgs ev)
    {
        if (!TryGetRig(ev.Player, out Shell rig)) return;
        string msg = ev.Message.ToString();
        if (msg.IndexOf("Attack", StringComparison.OrdinalIgnoreCase) >= 0)
            rig.Actions.TriggerMeleeSwing(heavy: false);
        else if (msg.IndexOf("Charge", StringComparison.OrdinalIgnoreCase) >= 0)
            rig.Actions.TriggerMeleeSwing(heavy: true);
    }

    private void OnPlayerScp1509(PlayerProcessedScp1509MessageEventArgs ev)
    {
        if (!TryGetRig(ev.Player, out Shell rig)) return;
        string msg = ev.Message.ToString();
        if (msg.IndexOf("AttackTriggered", StringComparison.OrdinalIgnoreCase) >= 0)
            rig.Actions.TriggerMeleeSwing(heavy: false);
        else if (msg.IndexOf("Inspect", StringComparison.OrdinalIgnoreCase) >= 0)
            rig.Actions.TriggerInspect();
    }

    private void OnPlayerToggledDisruptorMode(PlayerToggledDisruptorFiringModeEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerModeSwitch();
    }

    private void OnPlayerToggledRadio(PlayerToggledRadioEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerRadioClick();
    }

    private void OnPlayerChangedRadioRange(PlayerChangedRadioRangeEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerRadioClick();
    }

    private void OnPlayerDryFiredWeapon(PlayerDryFiredWeaponEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerDryFire();
    }

    private void OnPlayerUnloadingWeapon(PlayerUnloadingWeaponEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerUnload();
    }

    private void OnPlayerSpinnedRevolver(PlayerSpinnedRevolverEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerRevolverSpin();
    }

    private void OnPlayerFlippedCoin(PlayerFlippedCoinEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerCoinFlip();
    }

    private void OnPlayerToggledFlashlight(PlayerToggledFlashlightEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerRadioClick();
    }

    private void OnPlayerInspectedItem(PlayerInspectedItemEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerInspect();
    }

    private void OnPlayerInteractingElevator(PlayerInteractingElevatorEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerInteract();
    }

    private void OnPlayerInteractingLocker(PlayerInteractingLockerEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerInteract();
    }

    private void OnPlayerInteractingGenerator(PlayerInteractingGeneratorEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerInteract();
    }

    private void OnPlayerInteractingWarheadLever(PlayerInteractingWarheadLeverEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerInteract();
    }

    private void OnPlayerInteractingScp330(PlayerInteractingScp330EventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerPickup();
    }

    private void OnPlayerPickedUpItem(PlayerPickedUpItemEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerPickup();
    }

    private void OnPlayerPickedUpArmor(PlayerPickedUpArmorEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerArmorPat();
    }

    private void OnPlayerDroppedItem(PlayerDroppedItemEventArgs ev)
    {
        if (TryGetRig(ev.Player, out Shell rig))
            rig.Actions.TriggerDrop();
    }

}
