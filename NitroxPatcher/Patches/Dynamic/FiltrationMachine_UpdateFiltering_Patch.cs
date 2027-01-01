using System;
using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Only the player simulating the base runs its filtration machines, otherwise every player's game would make its own water and salt.
/// That player broadcasts the progress to the others.
/// </summary>
public sealed partial class FiltrationMachine_UpdateFiltering_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((FiltrationMachine t) => t.UpdateFiltering());

    // TODO: Refactor this code when we have a new power system, to avoid updating on a never ending interval for every filtration machine.
    /// <summary>
    /// One percent of the 420 seconds for a salt, half a percent of the 840 for a water (see <see cref="FiltrationMachine.OnHover"/>).
    /// </summary>
    private const float BROADCAST_STEP_SECONDS = 4.2f;

    public static bool Prefix(FiltrationMachine __instance, out (float Water, float Salt) __state)
    {
        __state = (__instance.timeRemainingWater, __instance.timeRemainingSalt);

        if (__instance.baseComp.TryGetNitroxId(out NitroxId baseId) && Resolve<SimulationOwnership>().HasAnyLockType(baseId))
        {
            return true;
        }

        // Copied from UpdateFiltering: the model only stops its beams and sound when it is refreshed
        __instance.GetModel().AliveOrNull()?.SetDirty();
        return false;
    }

    public static void Postfix(FiltrationMachine __instance, (float Water, float Salt) __state)
    {
        if ((CrossedStep(__state.Water, __instance.timeRemainingWater) || CrossedStep(__state.Salt, __instance.timeRemainingSalt)) &&
            __instance.TryGetNitroxId(out NitroxId id))
        {
            Resolve<Entities>().EntityMetadataChanged(__instance, id);
        }

        static bool CrossedStep(float previous, float current) => Math.Floor(previous / BROADCAST_STEP_SECONDS) != Math.Floor(current / BROADCAST_STEP_SECONDS);
    }
}
