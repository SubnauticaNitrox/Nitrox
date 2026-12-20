using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class DisconnectProcessor(PlayerManager remotePlayerManager) : IClientPacketProcessor<Disconnect>
{
    private readonly PlayerManager remotePlayerManager = remotePlayerManager;

    public Task Process(ClientProcessorContext context, Disconnect disconnect)
    {
        remotePlayerManager.SchedulePlayerRemoval(disconnect.SessionId);
        return Task.CompletedTask;
    }
}
