using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.PlayerProperties.Connected;
using Nitrox.Server.Subnautica.Services;
using static Nitrox.Model.Subnautica.Packets.EntityTransformUpdates;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class LastEntityTransformUpdateProcessor(WorldEntityManager worldEntityManager, SimulationOwnershipData simulationOwnershipData, PlayerService playerService, EntitySimulation entitySimulation) : IAuthPacketProcessor<LastEntityTransformUpdate>
{
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly PlayerService playerService = playerService;
    private readonly EntitySimulation entitySimulation = entitySimulation;

    public async Task Process(AuthProcessorContext context, LastEntityTransformUpdate packet)
    {
        EntityTransformUpdate lastUpdate = packet.LastUpdate;
        if (!simulationOwnershipData.RevokeIfOwner(lastUpdate.Id, context.Sender))
        {
            return;
        }

        if (!worldEntityManager.TryUpdateEntityPosition(lastUpdate.Id, lastUpdate.Position, lastUpdate.Rotation, out AbsoluteEntityCell _, out WorldEntity worldEntity))
        {
            return;
        }
        if (SimulationWhitelist.ShouldPropagateSimulation(worldEntity))
        {
            foreach (Entity childEntity in worldEntity.ChildEntities)
            {
                simulationOwnershipData.RevokeIfOwner(childEntity.Id, context.Sender);
            }
        }

        EntityTransformUpdates entityTransformUpdates = new([lastUpdate]);

        foreach (SessionId sessionId in playerService.GetSessionIds())
        {
            if (sessionId == context.Sender)
            {
                continue;
            }
            if (!playerService.TryGet(sessionId, out VisibleCellsProperty visibleCellsProperty) || !visibleCellsProperty.CanSee(worldEntity))
            {
                continue;
            }

            await context.SendAsync(entityTransformUpdates, sessionId);
        }

        List<SimulatedEntity> simulationChanges = [];
        entitySimulation.AssignEntitiesToOtherPlayers(context.Sender, [worldEntity], simulationChanges, true);

        await context.SendToAllAsync(new SimulationOwnershipChange(simulationChanges));
    }
}
