using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours.Cyclops;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

public class PlayerMovementBroadcaster : MonoBehaviour
{
    private static PlayerCinematicController activeCinematic;
    private LocalPlayer localPlayer;
    private IPacketSender packetSender;

    public void Awake()
    {
        localPlayer = this.Resolve<LocalPlayer>();
        packetSender = this.Resolve<IPacketSender>();
    }

    public void Update()
    {
        // TODO: Replace this temporary fix. Mostly prevents server console being spammed with warnings when a client is in the queue.
        // There should be a way to block all packets from being sent when in the join queue or during initial sync.
        if (!Multiplayer.Main.InitialSyncCompleted)
        {
            return;
        }

        // Freecam does disable main camera control
        // But it's also disabled when driving the cyclops through a cyclops camera (content.activeSelf is only true when controlling through a cyclops camera)
        if (!MainCameraControl.main.isActiveAndEnabled &&
            !uGUI_CameraCyclops.main.content.activeSelf)
        {
            return;
        }

        Player player = Player.main;
        bool isPiloting = player.isPiloting;
        if (!isPiloting && BroadcastPlayerInCyclopsMovement())
        {
            return;
        }

        if (activeCinematic && !activeCinematic.cinematicModeActive)
        {
            activeCinematic = null;
        }

        if (isPiloting || activeCinematic)
        {
            return;
        }

        Vector3 currentPosition = player.transform.position;
        Vector3 playerVelocity = player.playerController.velocity;

        // IDEA: possibly only CameraRotation is of interest, because bodyrotation is extracted from that.
        Quaternion bodyRotation = MainCameraControl.main.viewModel.transform.rotation;
        Quaternion aimingRotation = player.camRoot.GetAimingTransform().rotation;

        SubRoot subRoot = player.GetCurrentSub();

        // If in a subroot the position will be relative to the subroot
        if (subRoot)
        {
            // Rotate relative player position relative to the subroot (else there are problems with respawning)
            Transform subRootTransform = subRoot.transform;
            Quaternion undoVehicleAngle = subRootTransform.rotation.GetInverse();
            currentPosition = currentPosition - subRootTransform.position;
            currentPosition = undoVehicleAngle * currentPosition;
            bodyRotation = undoVehicleAngle * bodyRotation;
            aimingRotation = undoVehicleAngle * aimingRotation;
            currentPosition = subRootTransform.TransformPoint(currentPosition);
        }

        localPlayer.BroadcastLocation(currentPosition, playerVelocity, bodyRotation, aimingRotation);
    }

    private bool BroadcastPlayerInCyclopsMovement()
    {
        CyclopsPawn pawn = CyclopsMotor.Main.Pawn;
        if (pawn != null)
        {
            Transform pawnTransform = pawn.Handle.transform;
            PlayerInCyclopsMovement packet = new(localPlayer.SessionId.Value, pawnTransform.localPosition.ToDto(), pawnTransform.localRotation.ToDto());
            packetSender.Send(packet);
            return true;
        }
        return false;
    }

    public static void SuppressWhileCinematicActive(PlayerCinematicController controller)
    {
        activeCinematic = controller;
    }
}
