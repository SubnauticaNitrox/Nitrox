using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class ReaperLeviathanReleaseVehicleProcessor : IClientPacketProcessor<ReaperLeviathanReleaseVehicle>
{
    public Task Process(ClientProcessorContext context, ReaperLeviathanReleaseVehicle packet)
    {
        if (NitroxEntity.TryGetComponentFrom(packet.ReaperLeviathanId, out ReaperLeviathan reaperLeviathan) && reaperLeviathan.IsHoldingVehicle())
        {
            reaperLeviathan.CancelInvoke(nameof(ReaperLeviathan.ReleaseVehicle));
            reaperLeviathan.ReleaseVehicle();
        }
        return Task.CompletedTask;
    }
}
