using System.Collections;
using System.Collections.Generic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.Cyclops;
using NitroxClient.MonoBehaviours.Vehicles;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class VehicleUndockingProcessor(Vehicles vehicles, PlayerManager remotePlayerManager) : IClientPacketProcessor<VehicleUndocking>
{
    private readonly PlayerManager remotePlayerManager = remotePlayerManager;
    private readonly Vehicles vehicles = vehicles;
    private readonly Dictionary<VehicleDockingBay, ActiveUndockAnimation> activeUndockAnimations = [];

    public Task Process(ClientProcessorContext context, VehicleUndocking packet)
    {
        GameObject vehicleGo = NitroxEntity.RequireObjectFrom(packet.VehicleId);
        GameObject vehicleDockingBayGo = NitroxEntity.RequireObjectFrom(packet.DockId);

        Vehicle vehicle = vehicleGo.RequireComponent<Vehicle>();
        VehicleDockingBay vehicleDockingBay = vehicleDockingBayGo.RequireComponent<VehicleDockingBay>();

        using (PacketSuppressor<VehicleUndocking>.Suppress())
        {
            if (packet.IsStarting)
            {
                StartVehicleUndocking(packet, vehicle, vehicleDockingBay);
            }
            else
            {
                FinishVehicleUndocking(packet, vehicleGo, vehicle, vehicleDockingBay);
            }
        }
        return Task.CompletedTask;
    }

    private void StartVehicleUndocking(VehicleUndocking packet, Vehicle vehicle, VehicleDockingBay vehicleDockingBay)
    {
        vehicleDockingBay.subRoot.BroadcastMessage("OnLaunchBayOpening", SendMessageOptions.DontRequireReceiver);

        if (remotePlayerManager.TryFind(packet.SessionId, out RemotePlayer player))
        {
            // It can happen that the player turns in circles around himself in the vehicle. This stops it.
            player.RigidBody.angularVelocity = Vector3.zero;
            vehicles.SetOnPilotMode(packet.VehicleId, packet.SessionId, true);
        }

        CancelUndockAnimation(vehicleDockingBay);

        if (TryFindLaunchController(vehicleDockingBay, vehicle, packet.LaunchAnimationName, out PlayerCinematicController controller))
        {
            Coroutine coroutine = vehicleDockingBay.StartCoroutine(PlayUndockAnimation(vehicleDockingBay, controller));
            activeUndockAnimations[vehicleDockingBay] = new ActiveUndockAnimation(coroutine, controller.interpolateAnimParam, controller.animParam, controller.receiversAnimParam, controller.animParamReceivers);
        }
        else
        {
            // Fallback path if no matching launch controller is found
            vehicleDockingBay.vehicle_docked_param = false;
        }

        if (vehicle.TryGetComponent(out MovementReplicator vehicleMovementReplicator))
        {
            vehicleMovementReplicator.ClearBuffer();
            Log.Debug($"[{nameof(VehicleUndockingProcessor)}] Clear MovementReplicator on {packet.VehicleId}");
        }
    }

    private void FinishVehicleUndocking(VehicleUndocking packet, GameObject vehicleGo, Vehicle vehicle, VehicleDockingBay vehicleDockingBay)
    {
        CancelUndockAnimation(vehicleDockingBay);
        vehicleDockingBay.vehicle_docked_param = false;

        bool isCyclops = vehicleDockingBay.GetSubRoot().isCyclops;
        if (isCyclops)
        {
            vehicleDockingBay.SetVehicleUndocked();
        }
        vehicleDockingBay.dockedVehicle = null;
        vehicle.docked = false;
        SkyEnvironmentChanged.Broadcast(vehicleGo, (GameObject)null);

        if (isCyclops && vehicle.TryGetComponent(out VehicleMovementReplicator replicator))
        {
            replicator.ClearBuffer();
        }

        if (remotePlayerManager.TryFind(packet.SessionId, out RemotePlayer player))
        {
            // Sometimes the player is not set accordingly which stretches the player's model instead of putting them in place
            // after undocking. This fixes it (the player rigid body seems to not be set right sometimes)
            player.SetSubRoot(null);
            player.SetVehicle(null);
            player.SetVehicle(vehicle);
        }

        if (isCyclops)
        {
            if (vehicleDockingBay.GetSubRoot().TryGetComponent(out NitroxCyclops cyclops))
            {
                cyclops.SetVehicleCollisionsIgnored(vehicle, false);
            }
        }
        else
        {
            vehicle.StartCoroutine(PlayUndockDrop(vehicle, vehicleDockingBay.transform.position.y));
        }

        Log.Debug("Set vehicle undocking complete");
    }

    /// <summary>
    ///     Mirror of the animation part of PlayerCinematicController.StartCinematicMode from DockedVehicleHandTarget.OnHandClick's cinematicController call.
    /// </summary>
    /// <remarks>
    ///     Once we have proper RemotePlayerCinematicController, we can use it instead.
    /// </remarks>
    private static IEnumerator PlayUndockAnimation(VehicleDockingBay bay, PlayerCinematicController controller)
    {
        string prepareParam = controller.interpolateAnimParam;
        string cinematicParam = controller.animParam;
        string receiversAnimParam = controller.receiversAnimParam;
        GameObject[] animParamReceivers = controller.animParamReceivers;
        float prepDuration = controller.interpolationTime;

        if (!string.IsNullOrEmpty(prepareParam))
        {
            SafeAnimator.SetBool(bay.animator, prepareParam, true);
        }
        // Safe on the same frame: prepareLeft/prepareRight outrank seamoth_docked/exosuit_docked == false in moon_pool_anim_controller
        bay.vehicle_docked_param = false;

        // Match PlayerCinematicController.ManagedLateUpdate waiting interpolationTime (or next frame) before entering the launch state
        yield return prepDuration > 0f ? new WaitForSeconds(prepDuration) : null;

        if (!string.IsNullOrEmpty(prepareParam))
        {
            SafeAnimator.SetBool(bay.animator, prepareParam, false);
        }
        if (!string.IsNullOrEmpty(cinematicParam))
        {
            SafeAnimator.SetBool(bay.animator, cinematicParam, true);
        }
        ForwardAnimationParameterBool(animParamReceivers, receiversAnimParam, true);
    }

    private static void ForwardAnimationParameterBool(GameObject[] receivers, string paramName, bool value)
    {
        if (receivers == null || string.IsNullOrEmpty(paramName))
        {
            return;
        }

        foreach (GameObject receiverGo in receivers)
        {
            if (!receiverGo)
            {
                continue;
            }
            IAnimParamReceiver receiver = receiverGo.GetComponent<IAnimParamReceiver>();
            if (receiver != null && !receiver.Equals(null))
            {
                receiver.ForwardAnimationParameterBool(paramName, value);
            }
        }
    }

    private static bool TryFindLaunchController(VehicleDockingBay bay, Vehicle vehicle, string launchAnimationName, out PlayerCinematicController controller)
    {
        controller = null;
        if (string.IsNullOrEmpty(launchAnimationName))
        {
            return false;
        }

        // LaunchFromLeft/LaunchFromRight are siblings of DockBottom under Launchbay_cinematic, not children of VehicleDockingBay
        Transform searchRoot = bay.transform.parent ? bay.transform.parent : bay.transform;
        foreach (DockedVehicleHandTarget target in searchRoot.GetComponentsInChildren<DockedVehicleHandTarget>(true))
        {
            if (target.dockingBay != bay)
            {
                continue;
            }
            PlayerCinematicController candidate = vehicle is Exosuit ? target.exosuitCinematicController : target.seamothCinematicController;
            if (candidate && candidate.playerViewAnimationName == launchAnimationName)
            {
                controller = candidate;
                return true;
            }
        }
        return false;
    }

    private void CancelUndockAnimation(VehicleDockingBay bay)
    {
        if (!activeUndockAnimations.TryGetValue(bay, out ActiveUndockAnimation state))
        {
            return;
        }
        activeUndockAnimations.Remove(bay);

        if (state.Coroutine != null)
        {
            bay.StopCoroutine(state.Coroutine);
        }

        if (!string.IsNullOrEmpty(state.PrepareParam))
        {
            SafeAnimator.SetBool(bay.animator, state.PrepareParam, false);
        }
        if (!string.IsNullOrEmpty(state.CinematicParam))
        {
            SafeAnimator.SetBool(bay.animator, state.CinematicParam, false);
        }
        ForwardAnimationParameterBool(state.AnimParamReceivers, state.ReceiversAnimParam, false);
    }

    /// <summary>
    /// Mirrors the vertical drop portion of <see cref="Vehicle.Undock"/> without touching the local Player.
    /// </summary>
    private static IEnumerator PlayUndockDrop(Vehicle vehicle, float yUndockedPosition)
    {
        VehicleMovementReplicator replicator = vehicle.GetComponent<VehicleMovementReplicator>();
        if (replicator)
        {
            replicator.Suppressed = true;
        }

        UWE.Utils.SetIsKinematicAndUpdateInterpolation(vehicle.useRigidbody, true, false);
        Vector3 initialPosition = vehicle.transform.position;
        Vector3 finalPosition = new(initialPosition.x, yUndockedPosition, initialPosition.z);
        float duration = (initialPosition.y - finalPosition.y) / 5f;
        float timeInterpolated = 0f;

        if (duration > 0f)
        {
            do
            {
                vehicle.transform.position = Vector3.Lerp(initialPosition, finalPosition, timeInterpolated / duration);
                timeInterpolated += Time.deltaTime;
                yield return null;
            }
            while (timeInterpolated < duration && vehicle);
            if (vehicle)
            {
                vehicle.transform.position = finalPosition;
            }
        }

        if (vehicle)
        {
            UWE.Utils.SetIsKinematicAndUpdateInterpolation(vehicle.useRigidbody, false, false);
        }
        if (replicator)
        {
            replicator.ClearBuffer();
            replicator.Suppressed = false;
        }
    }

    private readonly struct ActiveUndockAnimation(Coroutine coroutine, string prepareParam, string cinematicParam, string receiversAnimParam, GameObject[] animParamReceivers)
    {
        public Coroutine Coroutine { get; } = coroutine;
        public string PrepareParam { get; } = prepareParam;
        public string CinematicParam { get; } = cinematicParam;
        public string ReceiversAnimParam { get; } = receiversAnimParam;
        public GameObject[] AnimParamReceivers { get; } = animParamReceivers;
    }
}
