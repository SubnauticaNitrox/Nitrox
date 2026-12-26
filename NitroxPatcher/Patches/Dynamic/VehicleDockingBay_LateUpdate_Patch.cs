using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxPatcher.Helper;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Prevents remote vehicles interpolating inside <see cref="VehicleDockingBay.LateUpdate"/> from triggering
/// local-only <see cref="VehicleDockingBay.DockVehicle"/> and cinematic side effects.
/// </summary>
public sealed partial class VehicleDockingBay_LateUpdate_Patch : NitroxPatch, IDynamicPatch
{
    internal static readonly MethodInfo TARGET_METHOD = Reflect.Method((VehicleDockingBay t) => t.LateUpdate());

    /*
     * MODIFIED:
     * if (this.interpolatingVehicle != null && num == 1f)
     * TO:
     * if (this.interpolatingVehicle != null && num == 1f && IsSimulatedByLocalPlayer(this.interpolatingVehicle))
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        CodeInstruction numLdloc = TARGET_METHOD.Ldloc<float>();

        CodeMatcher matcher = new CodeMatcher(instructions)
            .MatchEndForward([
                new CodeMatch(numLdloc.opcode, numLdloc.operand),
                new CodeMatch(OpCodes.Ldc_R4, 1f),
                new CodeMatch(ci => ci.opcode == OpCodes.Bne_Un || ci.opcode == OpCodes.Bne_Un_S)
            ]);

        object jumpLabel = matcher.Instruction.operand;

        return matcher.Advance(1)
                      .Insert([
                          new CodeInstruction(OpCodes.Ldarg_0),
                          new CodeInstruction(OpCodes.Ldfld, Reflect.Field((VehicleDockingBay t) => t.interpolatingVehicle)),
                          new CodeInstruction(OpCodes.Call, Reflect.Method(() => IsSimulatedByLocalPlayer(default))),
                          new CodeInstruction(OpCodes.Brfalse, jumpLabel)
                      ])
                      .InstructionEnumeration();
    }

    public static bool IsSimulatedByLocalPlayer(Vehicle vehicle)
    {
        return vehicle.TryGetNitroxId(out NitroxId vehicleId) && Resolve<SimulationOwnership>().HasAnyLockType(vehicleId);
    }
}
