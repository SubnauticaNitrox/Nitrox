using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Channels;
using Mono.Nat;

namespace Nitrox.Server.Subnautica.Services;

/// <summary>
///     Uses <see cref="SubnauticaServerOptions" /> to automatically open server listening port on network router via
///     <a href="https://en.wikipedia.org/wiki/Universal_Plug_and_Play">UPnP</a>.
/// </summary>
/// <remarks>
///     By port forwarding, incoming connections will be forwarded to the host machine running the game server.<br /><br />
///     <b>Trivia</b>: Routers are by default configured to block incoming connections coming from WAN, for security.
/// </remarks>
internal class PortForwardService(IOptionsMonitor<SubnauticaServerOptions> optionsProvider, ILogger<PortForwardService> logger) : BackgroundService
{
    private readonly string portMappingDescription = $"Nitrox server with process id {Environment.ProcessId}";
    private readonly ILogger<PortForwardService> logger = logger;
    private readonly ConcurrentDictionary<ushort, bool> trackedPorts = [];
    private readonly IOptionsMonitor<SubnauticaServerOptions> optionsProvider = optionsProvider;

    private readonly Channel<PortForwardAction> portForwardChannel = Channel.CreateBounded<PortForwardAction>(new BoundedChannelOptions(10)
    {
        AllowSynchronousContinuations = false,
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true,
        SingleWriter = true
    });

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        ListenForOptionsChange();
        await QueueInitialPortOpenAsync();

        try
        {
            await foreach (PortForwardAction action in portForwardChannel.Reader.ReadAllAsync(stoppingToken))
            {
                switch (action)
                {
                    case { Open: true, Port: var port } when !trackedPorts.ContainsKey(port):
                        if (await OpenPortAsync(port, stoppingToken))
                        {
                            trackedPorts.TryAdd(port, true);
                        }
                        break;
                    case { Open: false, Port: var port } when trackedPorts.ContainsKey(port):
                        await ClosePortAsync(port, stoppingToken);
                        trackedPorts.TryRemove(port, out bool _);
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            foreach (KeyValuePair<ushort, bool> pair in trackedPorts)
            {
                await ClosePortAsync(pair.Key, CancellationToken.None);
            }
            trackedPorts.Clear();
            throw;
        }

        void ListenForOptionsChange()
        {
            IDisposable optionsMonitorDisposable = optionsProvider.OnChange(options =>
            {
                if (options.PortForward)
                {
                    // Close previously tracked ports. TODO: Delay closing port if player connections are still active?
                    foreach (KeyValuePair<ushort, bool> pair in trackedPorts)
                    {
                        if (pair.Key == options.ServerPort)
                        {
                            continue;
                        }
                        portForwardChannel.Writer.TryWrite(new PortForwardAction(pair.Key, false));
                    }
                    // Open the new port.
                    portForwardChannel.Writer.TryWrite(new PortForwardAction(options.ServerPort, true));
                }
                else
                {
                    // Close all ports as port forwarding option is disabled.
                    foreach (KeyValuePair<ushort, bool> pair in trackedPorts)
                    {
                        portForwardChannel.Writer.TryWrite(new PortForwardAction(pair.Key, false));
                    }
                }
            });
            stoppingToken.Register(() => optionsMonitorDisposable?.Dispose());
        }

        async Task QueueInitialPortOpenAsync()
        {
            if (optionsProvider.CurrentValue is { PortForward: true, ServerPort: var port })
            {
                await portForwardChannel.Writer.WriteAsync(new PortForwardAction(port, true), stoppingToken);
            }
        }
    }

    private async Task<bool> OpenPortAsync(ushort port, CancellationToken cancellationToken = default)
    {
        if (await NatHelper.GetPortMappingAsync(port, Protocol.Udp, cancellationToken) != null)
        {
            logger.ZLogInformation($"Port {port:@Port} UDP is already port forwarded");
            return true;
        }

        NatHelper.ResultCodes mappingResult = await NatHelper.AddPortMappingAsync(port, Protocol.Udp, portMappingDescription, cancellationToken);
        if (!cancellationToken.IsCancellationRequested)
        {
            switch (mappingResult)
            {
                case NatHelper.ResultCodes.SUCCESS:
                    logger.ZLogInformation($"Server port {port:@Port} UDP has been automatically opened on your router (port is closed when server closes)");
                    break;
                case NatHelper.ResultCodes.CONFLICT_IN_MAPPING_ENTRY:
                    logger.ZLogWarning($"Port forward for {port:@Port} UDP failed. It appears to already be port forwarded or it conflicts with another port forward rule.");
                    break;
                case NatHelper.ResultCodes.UNKNOWN_ERROR:
                    logger.ZLogWarning($"Failed to port forward {port:@Port} UDP through UPnP. If using a VPN or you've manually port-forwarded, please disregard this warning. To disable this feature you can go into the server settings.");
                    break;
            }
        }

        return mappingResult == NatHelper.ResultCodes.SUCCESS;
    }

    private async Task ClosePortAsync(ushort port, CancellationToken cancellationToken = default)
    {
        if (await NatHelper.DeletePortMappingAsync(port, Protocol.Udp, cancellationToken))
        {
            logger.ZLogInformation($"Removed port forward rule {port:@Port} UDP");
        }
        else
        {
            logger.ZLogInformation($"Failed to remove port forward rule {port:@Port} UDP");
        }
    }

    private record PortForwardAction(ushort Port, bool Open);
}
