using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.PlayerProperties.Connected;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class EntitySpawnedByClientProcessor(PlayerService playerService, EntityRegistry entityRegistry, WorldEntityManager worldEntityManager, EntitySimulation entitySimulation)
    : IAuthPacketProcessor<EntitySpawnedByClient>
{
    private readonly PlayerService playerService = playerService;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly EntitySimulation entitySimulation = entitySimulation;

    public async Task Process(AuthProcessorContext context, EntitySpawnedByClient packet)
    {
        Entity entity = packet.Entity;

        // If the entity already exists in the registry, it is fine to update.  This is a normal case as the player
        // may have an item in their inventory (that the registry knows about) then wants to spawn it into the world.
        entityRegistry.AddOrUpdate(entity);

        List<SimulatedEntity> simulatedEntities = null;
        if (entity is WorldEntity worldEntity)
        {
            worldEntityManager.TrackEntityInTheWorld(worldEntity);

            if (packet.RequireSimulation)
            {
                simulatedEntities = [.. entitySimulation.AssignEntityToPlayer(worldEntity, context.Sender, true)];
                SimulationOwnershipChange ownershipChangePacket = new(simulatedEntities);
                await context.SendToAllAsync(ownershipChangePacket);
            }
        }

        SpawnEntities spawnEntities = new(entity, simulatedEntities, packet.RequireRespawn);
        foreach (SessionId sessionId in playerService.EnumerateSessionIds())
        {
            bool isOtherPlayer = sessionId != context.Sender;
            if (isOtherPlayer && playerService.Get<VisibleCellsProperty>(sessionId).CanSee(entity))
            {
                await context.SendAsync(spawnEntities, sessionId);
            }
        }
    }
}
