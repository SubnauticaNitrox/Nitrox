using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Simulation;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class DockedVehicleHandTarget_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo targetMethod = Reflect.Method((DockedVehicleHandTarget t) => t.OnHandClick(default));

    internal static PlayerCinematicController PendingCinematicController { get; private set; }

    public static bool Prefix(DockedVehicleHandTarget __instance, GUIHand hand)
    {
        Vehicle vehicle = __instance.dockingBay.GetDockedVehicle();

        // Conditions under which the function does nothing
        if (!__instance.dockingBay.HasUndockingClearance() || !vehicle || !vehicle.TryGetIdOrWarn(out NitroxId vehicleId))
        {
            return false;
        }

        if (Resolve<SimulationOwnership>().HasExclusiveLock(vehicleId))
        {
            PendingCinematicController = vehicle is Exosuit ? __instance.exosuitCinematicController : __instance.seamothCinematicController;
            return true;
        }

        HandInteraction<DockedVehicleHandTarget> context = new(__instance, hand);
        LockRequest<HandInteraction<DockedVehicleHandTarget>> lockRequest = new(vehicleId, SimulationLockType.EXCLUSIVE, ReceivedSimulationLockResponse, context);
        Resolve<SimulationOwnership>().RequestSimulationLock(lockRequest);

        return false;
    }

    public static void Finalizer()
    {
        PendingCinematicController = null;
    }

    private static void ReceivedSimulationLockResponse(NitroxId vehicleId, bool lockAcquired, HandInteraction<DockedVehicleHandTarget> context)
    {
        if (lockAcquired)
        {
            // The call will propagate since we now have an Exclusive lock on the vehicle
            context.Target.OnHandClick(context.GuiHand);
        }
        else
        {
            HandReticle.main.SetText(HandReticle.TextType.Hand, "Another player is using this vehicle!", false, GameInput.Button.None);
            HandReticle.main.SetText(HandReticle.TextType.HandSubscript, string.Empty, false, GameInput.Button.None);
            HandReticle.main.SetIcon(HandReticle.IconType.HandDeny, 1f);
            context.Target.isValidHandTarget = false;
        }
    }
}
