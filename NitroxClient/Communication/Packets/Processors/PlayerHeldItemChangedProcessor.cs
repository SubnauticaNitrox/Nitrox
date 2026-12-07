using System;
using System.Collections;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Helper;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using UWE;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class PlayerHeldItemChangedProcessor : IClientPacketProcessor<PlayerHeldItemChanged>
{
    private readonly PlayerManager playerManager;
    private int defaultLayer;
    private int viewModelLayer;
    private Optional<NitroxId> previousHeldItemId = Optional.Empty;

    public delegate void HeldItemChanged(Optional<NitroxId> previousId);
    public static event HeldItemChanged? OnHeldItemChanged;

    public PlayerHeldItemChangedProcessor(PlayerManager playerManager)
    {
        this.playerManager = playerManager;

        if (NitroxEnvironment.IsNormal)
        {
            SetupLayers();
        }
    }

    public Task Process(ClientProcessorContext context, PlayerHeldItemChanged packet)
    {
        CoroutineHost.StartCoroutine(ProcessWhenReady(packet));
        return Task.CompletedTask;
    }

    private IEnumerator ProcessWhenReady(PlayerHeldItemChanged packet)
    {
        for (int attempt = 0; attempt <= 10; attempt++)
        {
            if (NitroxEntity.TryGetObjectFrom(packet.ItemId, out GameObject item))
            {
                Pickupable pickupable = item.GetComponent<Pickupable>();
                if (pickupable && pickupable.inventoryItem != null)
                {
                    Process(packet, item, pickupable);
                    yield break;
                }
            }

            if (attempt < 10)
            {
                // The item entity may have just been spawned by another client.
                yield return null;
            }
        }

        Log.Warn($"[{nameof(PlayerHeldItemChangedProcessor)}] Could not find entity with id: {packet.ItemId}.");
    }

    private void Process(PlayerHeldItemChanged packet, GameObject item, Pickupable pickupable)
    {
        if (!playerManager.TryFind(packet.SessionId, out RemotePlayer player))
        {
            Log.Warn($"[{nameof(PlayerHeldItemChangedProcessor)}] Could not find player with session id: {packet.SessionId}.");
            return;
        }

        ItemsContainer inventory = player.Inventory;
        PlayerTool tool = item.GetComponent<PlayerTool>();

        OnHeldItemChanged?.Invoke(previousHeldItemId);
        previousHeldItemId = Optional.Of(packet.ItemId);

        // Copied from QuickSlots
        switch (packet.Type)
        {
            case PlayerHeldItemChanged.ChangeType.DRAW_AS_TOOL:
                Validate.IsTrue(tool);
                ModelPlug.PlugIntoSocket(tool, player.ItemAttachPoint);
                Utils.SetLayerRecursively(item, viewModelLayer);
                foreach (Animator componentsInChild in tool.GetComponentsInChildren<Animator>())
                {
                    componentsInChild.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
                if (tool.mainCollider)
                {
                    tool.mainCollider.enabled = false;
                }
                tool.GetComponent<Rigidbody>().isKinematic = true;
                if (tool.TryGetComponent(out Floater floater))
                {
                    floater.collider.enabled = false;
                }
                item.SetActive(true);
                tool.SetHandIKTargetsEnabled(true);
                SafeAnimator.SetBool(player.ArmsController.GetComponent<Animator>(), $"holding_{tool.animToolName}", true);
                player.AnimationController["using_tool_first"] = packet.IsFirstTime != null;

                if (item.TryGetComponent(out FPModel fpModelDraw)) //FPModel needs to be updated
                {
                    fpModelDraw.OnEquip(null, null);
                }
                break;

            case PlayerHeldItemChanged.ChangeType.HOLSTER_AS_TOOL:
                Validate.IsTrue(tool);
                item.SetActive(false);
                Utils.SetLayerRecursively(item, defaultLayer);
                if (tool.mainCollider)
                {
                    tool.mainCollider.enabled = true;
                }
                tool.GetComponent<Rigidbody>().isKinematic = false;
                if (tool.TryGetComponent(out floater))
                {
                    floater.collider.enabled = true;
                }
                pickupable.inventoryItem.item.Reparent(inventory.tr);
                foreach (Animator componentsInChild in tool.GetComponentsInChildren<Animator>())
                {
                    componentsInChild.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                }
                SafeAnimator.SetBool(player.ArmsController.GetComponent<Animator>(), $"holding_{tool.animToolName}", false);
                player.AnimationController["using_tool_first"] = false;

                if (item.TryGetComponent(out FPModel fpModelHolster)) //FPModel needs to be updated
                {
                    fpModelHolster.OnUnequip(null, null);
                }

                break;

            case PlayerHeldItemChanged.ChangeType.DRAW_AS_ITEM:
                pickupable.inventoryItem.item.Reparent(player.ItemAttachPoint);
                pickupable.inventoryItem.item.SetVisible(true);
                Utils.SetLayerRecursively(pickupable.inventoryItem.item.gameObject, viewModelLayer);
                break;

            case PlayerHeldItemChanged.ChangeType.HOLSTER_AS_ITEM:
                pickupable.inventoryItem.item.Reparent(inventory.tr);
                pickupable.inventoryItem.item.SetVisible(false);
                Utils.SetLayerRecursively(pickupable.inventoryItem.item.gameObject, defaultLayer);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(packet.Type));
        }
    }

    private void SetupLayers()
    {
        defaultLayer = LayerMask.NameToLayer("Default");
        viewModelLayer = LayerMask.NameToLayer("Viewmodel");
    }
}
