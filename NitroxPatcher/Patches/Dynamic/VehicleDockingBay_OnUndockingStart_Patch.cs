using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Broadcasts vehicle undocking start and suppresses local player movement broadcasts during the undocking cinematic.
/// </summary>
public sealed partial class VehicleDockingBay_OnUndockingStart_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo targetMethod = Reflect.Method((VehicleDockingBay t) => t.OnUndockingStart());

    public static void Prefix(VehicleDockingBay __instance)
    {
        Vehicle vehicle = __instance.GetDockedVehicle();
        if (!vehicle || !__instance.TryGetIdOrWarn(out NitroxId dockId) || !vehicle.TryGetIdOrWarn(out NitroxId vehicleId))
        {
            return;
        }

        PlayerCinematicController cinematicController = DockedVehicleHandTarget_OnHandClick_Patch.PendingCinematicController;
        string launchAnimationName = null;
        if (cinematicController)
        {
            PlayerMovementBroadcaster.SuppressWhileCinematicActive(cinematicController);
            launchAnimationName = string.IsNullOrEmpty(cinematicController.playerViewAnimationName) ? null : cinematicController.playerViewAnimationName;
        }

        Resolve<IPacketSender>().Send(new VehicleUndocking(vehicleId, dockId, Resolve<IMultiplayerSession>().Reservation.SessionId, true, launchAnimationName));
    }
}
