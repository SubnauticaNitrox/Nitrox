using System.Reflection;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Suppresses local player movement broadcasts during the docking cinematic.
/// </summary>
public sealed partial class VehicleDockingBay_DockVehicle_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo targetMethod = Reflect.Method((VehicleDockingBay t) => t.DockVehicle(default, default));

    public static void Postfix(VehicleDockingBay __instance, Vehicle vehicle)
    {
        if (vehicle && vehicle.GetPilotingMode())
        {
            PlayerCinematicController cinematic = vehicle is Exosuit ? __instance.exosuitDockPlayerCinematic : __instance.dockPlayerCinematic;
            PlayerMovementBroadcaster.SuppressWhileCinematicActive(cinematic);
        }
    }
}
