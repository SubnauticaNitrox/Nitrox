using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class PowerConsumedProcessor(SimulationOwnershipData simulationOwnershipData) : IAuthPacketProcessor<PowerConsumed>
{
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;

    public async Task Process(AuthProcessorContext context, PowerConsumed packet)
    {
        Player? simulatingPlayer = simulationOwnershipData.GetPlayerForLock(packet.PowerOwnerId);
        if (simulatingPlayer != null)
        {
            await context.SendAsync(packet, simulatingPlayer.SessionId);
        }
    }
}
