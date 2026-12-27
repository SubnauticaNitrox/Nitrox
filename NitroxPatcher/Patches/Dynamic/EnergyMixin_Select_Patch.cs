using System;
using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Helper;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Synchronizes manual battery inserts, removals, and swaps performed through <see cref="EnergyMixin.Select"/>
/// (tools, Seamoth, Exosuit, Cyclops power cells, and destroyed Cyclops cell removal).
/// </summary>
public sealed partial class EnergyMixin_Select_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((EnergyMixin t) => t.Select(default));
    public static bool Running { get; private set; }

    public static void Prefix(EnergyMixin __instance, out State __state)
    {
        if (!Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted)
        {
            __state = default;
            return;
        }

        InventoryItem? previousItem = __instance.batterySlot?.storedItem;
        NitroxId? previousBatteryId = null;
        if (previousItem?.item)
        {
            previousItem.item.TryGetNitroxId(out previousBatteryId);
        }

        // Prevent Pickupable_Pickup_Patch from broadcasting creation of the item
        Running = true;
        __state = new State(previousItem, previousBatteryId, PacketSuppressor<EntityReparented>.Suppress());
    }

    public static void Postfix(EnergyMixin __instance, State __state)
    {
        if (!Running)
        {
            return;
        }

        InventoryItem? currentItem = __instance.batterySlot?.storedItem;
        if (currentItem == __state.PreviousItem)
        {
            return;
        }

        if (!__instance.gameObject.TryGetComponentInParent(out NitroxEntity ownerNitroxEntity, true))
        {
            Log.Error($"[{nameof(EnergyMixin_Select_Patch)}] Could not find an owner NitroxEntity for {__instance.gameObject.name}");
            return;
        }
        NitroxId ownerId = ownerNitroxEntity.Id;
        GameObject ownerObject = ownerNitroxEntity.gameObject;

        string storageRootPath = __instance.storageRoot.gameObject.GetHierarchyPath(ownerObject);

        InventoryItemEntity? removedBattery = null;
        if (__state.PreviousItem?.item != null &&
            __state.PreviousItem.item.inventoryItem?.container == Inventory.main.container &&
            Player.main.TryGetNitroxId(out NitroxId playerId))
        {
            removedBattery = Items.ConvertToInventoryItemEntity(__state.PreviousItem.item.gameObject, playerId, Resolve<EntityMetadataManager>());
        }
        else if (__state.PreviousBatteryId != null)
        {
            // Inventory overflowed, the battery is in the pending items so we can drop tracking until the pending PickupItem eventually completes
            Resolve<Entities>().RemoveEntity(__state.PreviousBatteryId);
        }

        InstalledBatteryEntity? installedBattery = null;
        if (currentItem != null)
        {
            BatteryChildEntityHelper.TryBuildInstalledBatteryEntity(__instance, ownerId, ownerObject, Resolve<EntityMetadataManager>(), out installedBattery);
        }

        // Nothing to do
        if (__state.PreviousBatteryId == null && removedBattery == null && installedBattery == null)
        {
            return;
        }

        Resolve<IPacketSender>().Send(new BatterySlotChanged(ownerId, storageRootPath, __state.PreviousBatteryId, removedBattery, installedBattery));
    }

    public static void Finalizer(State __state)
    {
        if (Running)
        {
            Running = false;
            __state.ReparentSuppressor.Dispose();
        }
    }

    public readonly record struct State(InventoryItem? PreviousItem, NitroxId? PreviousBatteryId, IDisposable ReparentSuppressor);
}
