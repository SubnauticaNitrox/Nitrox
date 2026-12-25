using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Simulation;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class DockedVehicleHandTarget_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo targetMethod = Reflect.Method((DockedVehicleHandTarget t) => t.OnHandClick(default));

    // cyclops_launch_bay_controller ignores prepare == true in these transient states; starting an undock during them
    // clears prepare after 0.25s and permanently deadlocks once the animator reaches launchbay_closed.
    private static readonly int[] busyCyclopsDockStateHashes =
    [
        Animator.StringToHash("doors open"),
        Animator.StringToHash("opened"),
        Animator.StringToHash("doors close"),
        Animator.StringToHash("seamoth_docking animation"),
        Animator.StringToHash("seamoth_docking animation VR"),
        Animator.StringToHash("launchbay_doors_close")
    ];

    internal static PlayerCinematicController PendingCinematicController { get; private set; }

    public static bool Prefix(DockedVehicleHandTarget __instance, GUIHand hand)
    {
        Vehicle vehicle = __instance.dockingBay.GetDockedVehicle();

        // Conditions under which the function does nothing
        if (!__instance.dockingBay.HasUndockingClearance() || !vehicle || IsCyclopsDockBusy(__instance.dockingBay) || !vehicle.TryGetIdOrWarn(out NitroxId vehicleId))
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

    // Prevent activity while an animation transition is still ongoing to avoid deadlocks
    private static bool IsCyclopsDockBusy(VehicleDockingBay bay)
    {
        if (!bay.GetSubRoot().isCyclops)
        {
            return false;
        }

        int currentStateHash = bay.animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
        for (int i = 0; i < busyCyclopsDockStateHashes.Length; i++)
        {
            if (currentStateHash == busyCyclopsDockStateHashes[i])
            {
                return true;
            }
        }
        return false;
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
