using System.Collections;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.Cyclops;
using NitroxClient.MonoBehaviours.Vehicles;
using NitroxClient.Unity.Helper;
using UnityEngine;
using UWE;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class VehicleDockingProcessor(Vehicles vehicles) : IClientPacketProcessor<VehicleDocking>
{
    private readonly Vehicles vehicles = vehicles;

    public Task Process(ClientProcessorContext context, VehicleDocking packet)
    {
        if (!NitroxEntity.TryGetComponentFrom(packet.VehicleId, out Vehicle vehicle))
        {
            Log.Error($"[{nameof(VehicleDockingProcessor)}] could not find Vehicle component on {packet.VehicleId}");
            return Task.CompletedTask;
        }

        if (!NitroxEntity.TryGetComponentFrom(packet.DockId, out VehicleDockingBay dockingBay))
        {
            Log.Error($"[{nameof(VehicleDockingProcessor)}] could not find VehicleDockingBay component on {packet.DockId}");
            return Task.CompletedTask;
        }

        if (dockingBay.GetSubRoot().TryGetComponent(out NitroxCyclops cyclops))
        {
            // Prevent the remote vehicle from shoving/rotating a piloted Cyclops during waitTime and the docking lerp
            cyclops.SetVehicleCollisionsIgnored(vehicle, true);
        }

        VehicleMovementReplicator vehicleMovementReplicator = vehicle.GetComponent<VehicleMovementReplicator>();

        CoroutineHost.StartCoroutine(DelayAnimationAndDisablePiloting(vehicle, vehicleMovementReplicator, dockingBay, packet.VehicleId, packet.SessionId));
        return Task.CompletedTask;
    }

    private IEnumerator DelayAnimationAndDisablePiloting(Vehicle vehicle, VehicleMovementReplicator vehicleMovementReplicator, VehicleDockingBay vehicleDockingBay, NitroxId vehicleId, SessionId sessionId)
    {
        // Consider the vehicle movement latency (we don't teleport the vehicle to the docking position)
        if (vehicleMovementReplicator)
        {
            // NB: We don't have a lifetime ahead of us
            float waitTime = Mathf.Clamp(vehicleMovementReplicator.MaxAllowedLatency + MovementReplicator.INTERPOLATION_TIME, 0f, 2f);
            yield return new WaitForSeconds(waitTime);
        }

        StartDockingInterpolation(vehicleDockingBay, vehicle, vehicleMovementReplicator);

        if (vehicleDockingBay.interpolationTime > 0f)
        {
            yield return new WaitForSeconds(vehicleDockingBay.interpolationTime);
        }

        DockRemoteVehicle(vehicleDockingBay, vehicle, vehicleMovementReplicator);

        yield return Yielders.WaitFor2Seconds;
        vehicles.SetOnPilotMode(vehicleId, sessionId, false);
    }

    /// <summary>
    ///     Prepares <see cref="VehicleDockingBay.LateUpdate"/> to lerp the vehicle into place;
    ///     <c>VehicleDockingBay_LateUpdate_Patch</c> prevents local player side effects.
    /// </summary>
    private static void StartDockingInterpolation(VehicleDockingBay bay, Vehicle vehicle, VehicleMovementReplicator vehicleMovementReplicator)
    {
        bay.timeDockingStarted = Time.time;
        bay.startPosition = vehicle.transform.position;
        bay.startRotation = vehicle.transform.rotation;
        bay.interpolatingVehicle = vehicle;
        bay.vehicle_docked_param = false;

        if (vehicleMovementReplicator)
        {
            vehicleMovementReplicator.Suppressed = true;
        }
    }

    /// Copy of <see cref="VehicleDockingBay.DockVehicle" /> without the player centric bits
    private static void DockRemoteVehicle(VehicleDockingBay bay, Vehicle vehicle, VehicleMovementReplicator vehicleMovementReplicator)
    {
        bay.dockedVehicle = vehicle;
        bay.interpolatingVehicle = null;
        LargeWorldStreamer.main.cellManager.UnregisterEntity(bay.dockedVehicle.gameObject);
        bay.dockedVehicle.transform.parent = bay.GetSubRoot().transform;
        vehicle.docked = true;
        bay.vehicle_docked_param = true;
        SkyEnvironmentChanged.Broadcast(vehicle.gameObject, bay.subRoot);
        bay.GetSubRoot().BroadcastMessage("UnlockDoors", SendMessageOptions.DontRequireReceiver);

        // We are only actually adding the health if we have a lock on the vehicle so we're fine to keep this routine going on.
        // If vehicle ownership changes then it'll still be fine because the verification will still be on the vehicle ownership.
        bay.CancelInvoke(nameof(VehicleDockingBay.RepairVehicle));
        bay.InvokeRepeating(nameof(VehicleDockingBay.RepairVehicle), 0.0f, 5f);

        if (vehicleMovementReplicator)
        {
            vehicleMovementReplicator.Suppressed = false;
        }
    }
}
