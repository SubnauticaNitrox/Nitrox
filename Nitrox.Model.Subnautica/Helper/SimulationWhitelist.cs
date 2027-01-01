using System;
using System.Collections.Generic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Model.Subnautica.Helper;

public static class SimulationWhitelist
{
    /// <summary>
    ///     We don't want to give out simulation to all entities that the server sent out because there is a lot of stationary items and junk (TechType.None).
    ///     It is easier to maintain a list of items we should simulate than try to blacklist items. This list should not be checked for non-server spawned items
    ///     as they were probably dropped by the player and are mostly guaranteed to move.
    /// </summary>
    private static readonly HashSet<NitroxTechType> movementTechTypeWhitelist =
    [
        TechType.Biter.ToDto(),
        TechType.Bladderfish.ToDto(),
        TechType.Blighter.ToDto(),
        TechType.Bloom.ToDto(),
        TechType.BlueAmoeba.ToDto(),
        TechType.BoneShark.ToDto(),
        TechType.Boomerang.ToDto(),
        TechType.CaveCrawler.ToDto(),
        TechType.Constructor.ToDto(),
        TechType.CrabSquid.ToDto(),
        TechType.Crabsnake.ToDto(),
        TechType.Crash.ToDto(),
        TechType.Cutefish.ToDto(),
        TechType.Eyeye.ToDto(),
        TechType.Floater.ToDto(),
        TechType.GarryFish.ToDto(),
        TechType.Gasopod.ToDto(),
        TechType.GhostLeviathan.ToDto(),
        TechType.GhostLeviathanJuvenile.ToDto(),
        TechType.GhostRayBlue.ToDto(),
        TechType.GhostRayRed.ToDto(),
        TechType.HoleFish.ToDto(),
        TechType.Hoopfish.ToDto(),
        TechType.Hoverfish.ToDto(),
        TechType.Jellyray.ToDto(),
        TechType.Jumper.ToDto(),
        TechType.LargeFloater.ToDto(),
        TechType.LargeKoosh.ToDto(),
        TechType.LavaBoomerang.ToDto(),
        TechType.LavaEyeye.ToDto(),
        TechType.LavaLarva.ToDto(),
        TechType.LavaLizard.ToDto(),
        TechType.Mesmer.ToDto(),
        TechType.Oculus.ToDto(),
        TechType.Peeper.ToDto(),
        TechType.PipeSurfaceFloater.ToDto(),
        TechType.RabbitRay.ToDto(),
        TechType.ReaperLeviathan.ToDto(),
        TechType.Reefback.ToDto(),
        TechType.Reginald.ToDto(),
        TechType.RockPuncher.ToDto(),
        TechType.Rockgrub.ToDto(),
        TechType.Sandshark.ToDto(),
        TechType.SeaDragon.ToDto(),
        TechType.SeaEmperor.ToDto(),
        TechType.SeaEmperorBaby.ToDto(),
        TechType.SeaEmperorJuvenile.ToDto(),
        TechType.SeaEmperorLeviathan.ToDto(),
        TechType.SeaTreader.ToDto(),
        TechType.Shocker.ToDto(),
        TechType.Shuttlebug.ToDto(),
        TechType.Skyray.ToDto(),
        TechType.Spadefish.ToDto(),
        TechType.SpineEel.ToDto(),
        TechType.Spinefish.ToDto(),
        TechType.Stalker.ToDto(),
        TechType.Warper.ToDto()
    ];

    private static readonly HashSet<string> movementClassIdWhitelist = [
        "f895696c-cdc6-4427-a87f-2b62666ea0cb", // FloatingStone4_Floaters
        "9a9cdb4e-f110-412d-b16b-b9ace904b569" // FloatingStone5_Floaters
    ];

    /// <summary>
    ///     We differentiate the entities which should be simulated because of one of their behaviour (ie for utility)
    ///     from those are simulated for their movements.
    /// </summary>
    private static readonly HashSet<NitroxTechType> utilityWhitelist = [
        TechType.CrashHome.ToDto(),
    ];

    // For now there's an hypothesis that these Entities must be top-level (ParentId == null)
    // If this needs broadening in the future, make sure to adapt the propagation without doing full tree traversals
    private static readonly HashSet<Type> propagateSimulationEntityTypes = [
        // Reefbacks host creatures as children. These creatures have their LargeWorldEntity disabled, which means they only dispawn when the parent Reefback dispawns.
        // Thus they're are so connected to it that we can assume taking ownership on a Reefback is equivalent to taking it on its children.
        typeof(ReefbackEntity),
    ];

    public static bool ShouldSimulateEntity(Entity entity)
    {
        return utilityWhitelist.Contains(entity.TechType) ||
            (entity is WorldEntity worldEntity && ShouldSimulateEntityMovement(worldEntity));
    }

    public static bool ShouldSimulateEntityMovement(WorldEntity entity)
    {
        return !entity.SpawnedByServer || movementTechTypeWhitelist.Contains(entity.TechType) || movementClassIdWhitelist.Contains(entity.ClassId);
    }

    public static bool ShouldPropagateSimulation(Entity entity)
    {
        return propagateSimulationEntityTypes.Contains(entity.GetType());
    }
}
