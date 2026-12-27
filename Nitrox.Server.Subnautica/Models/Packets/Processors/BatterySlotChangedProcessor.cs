using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class BatterySlotChangedProcessor(EntityRegistry entityRegistry, ILogger<BatterySlotChangedProcessor> logger) : IAuthPacketProcessor<BatterySlotChanged>
{
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<BatterySlotChangedProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, BatterySlotChanged packet)
    {
        if (!entityRegistry.TryGetEntityById<Entity>(packet.OwnerId, out _))
        {
            logger.ZLogError($"Couldn't find owner entity {packet.OwnerId} for battery slot '{packet.StorageRootPath}'");
            return;
        }

        // Clear/reparent the removed battery before installing the new one.
        if (packet.RemovedBattery != null)
        {
            entityRegistry.AddOrUpdate(packet.RemovedBattery);
        }
        else if (packet.RemovedBatteryId != null)
        {
            entityRegistry.RemoveEntity(packet.RemovedBatteryId);
        }

        if (packet.InstalledBattery != null)
        {
            entityRegistry.AddOrUpdate(packet.InstalledBattery);
        }

        await context.SendToOthersAsync(packet);
    }
}
