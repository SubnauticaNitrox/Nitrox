using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using AssetsTools.NET.Extra;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nitrox.Model.Constants;
using Nitrox.Model.Packets.Core;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Administration.Core;
using Nitrox.Server.Subnautica.Models.AppEvents.Core;
using Nitrox.Server.Subnautica.Models.Commands.ArgConverters.Core;
using Nitrox.Server.Subnautica.Models.Commands.Core;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Bases;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities.Spawning;
using Nitrox.Server.Subnautica.Models.Logging.Redaction.Core;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Models.Packets.Processors;
using Nitrox.Server.Subnautica.Models.PlayerProperties.Core;
using Nitrox.Server.Subnautica.Models.Resources.Core;
using Nitrox.Server.Subnautica.Models.Serialization;
using Nitrox.Server.Subnautica.Models.Serialization.Json;
using Nitrox.Server.Subnautica.Models.Serialization.SaveDataUpgrades;
using Nitrox.Server.Subnautica.Models.Serialization.World;
using Nitrox.Server.Subnautica.Services;
using Nitrox.Server.Subnautica.Services.Core;
using ServiceScan.SourceGenerator;

namespace Nitrox.Server.Subnautica.Extensions;

internal static partial class ServiceCollectionExtensions
{
    private static readonly Lazy<string> newWorldSeed = new(() => StringHelper.GenerateRandomString(10));

    [GenerateServiceRegistrations(AssignableTo = typeof(IRedactor), Lifetime = ServiceLifetime.Singleton)]
    internal static partial IServiceCollection AddRedactors(this IServiceCollection services);

    /// <summary>
    ///     Adds an interface -> service mapping for handling administrative actions.
    /// </summary>
    /// <remarks>
    ///     If multiple instances of the same interface type are registered, then the last registered implementation will be used.
    /// </remarks>
    [ScanForTypes(AssignableTo = typeof(IAdminFeature<>), Handler = nameof(AddOpenGenericAsExistingSingleton))]
    internal static partial IServiceCollection AddAdminFeatures(this IServiceCollection services);

    [GenerateServiceRegistrations(AssignableTo = typeof(IGameResource), Lifetime = ServiceLifetime.Singleton, AsSelf = true, AsImplementedInterfaces = true)]
    private static partial IServiceCollection AddGameResources(this IServiceCollection services);

    [GenerateServiceRegistrations(AssignableTo = typeof(SaveDataUpgrade), Lifetime = ServiceLifetime.Scoped)]
    private static partial IServiceCollection AddSaveUpgraders(this IServiceCollection services);

    [GenerateServiceRegistrations(AssignableTo = typeof(IPacketProcessor), Lifetime = ServiceLifetime.Scoped)]
    private static partial IServiceCollection AddPacketProcessors(this IServiceCollection services);

    [GenerateServiceRegistrations(AssignableTo = typeof(EventTrigger<>), AsSelf = true, AsImplementedInterfaces = false, Lifetime = ServiceLifetime.Singleton)]
    private static partial IServiceCollection AddEventTriggers(this IServiceCollection services);

    [ScanForTypes(AssignableTo = typeof(IEvent<>), Handler = nameof(AddEvent))]
    private static partial IServiceCollection AddEvents(this IServiceCollection services);

    [ScanForTypes(AssignableTo = typeof(ICommandHandlerBase), Handler = nameof(AddCommandHandler))]
    private static partial IServiceCollection AddCommandHandlers(this IServiceCollection services);

    [GenerateServiceRegistrations(AssignableTo = typeof(IArgConverter), Lifetime = ServiceLifetime.Singleton, AsSelf = true, AsImplementedInterfaces = true)]
    private static partial IServiceCollection AddCommandArgConverters(this IServiceCollection services);

    [GenerateServiceRegistrations(AssignableTo = typeof(IPlayerProperty), Lifetime = ServiceLifetime.Scoped, AsSelf = true, AsImplementedInterfaces = true)]
    private static partial IServiceCollection AddPlayerProperties(this IServiceCollection services);

    [GenerateServiceRegistrations(AssignableTo = typeof(JsonConverter), ExcludeAssignableTo = typeof(JsonConverterFactory), Lifetime = ServiceLifetime.Singleton)]
    [GenerateServiceRegistrations(AssignableTo = typeof(JsonConverterFactory), Lifetime = ServiceLifetime.Singleton)]
    private static partial IServiceCollection AddSystemTextJsonConverters(this IServiceCollection services);

    private static void AddOpenGenericAsExistingSingleton<TImplementation, TInterface>(this IServiceCollection services) where TImplementation : class, TInterface =>
        services
            .AddSingleton(typeof(TInterface), provider => provider.GetRequiredService<TImplementation>());

    /// <summary>
    ///     Registers a single command and all of its handlers as can be known by the implemented interfaces.
    /// </summary>
    private static void AddCommandHandler<T>(this IServiceCollection services) where T : class, ICommandHandlerBase
    {
        Type[] handlerTypes = typeof(T).GetInterfaces().Where(t => t != typeof(ICommandHandlerBase) && typeof(ICommandHandlerBase).IsAssignableFrom(t)).ToArray();
        if (handlerTypes.Length < 1)
        {
            return;
        }
        services.AddSingleton<T>();

        foreach (Type handlerType in handlerTypes)
        {
            services.AddSingleton(provider =>
            {
                T owner = provider.GetRequiredService<T>();
                return new CommandHandlerEntry(owner, handlerType);
            });
        }
    }

    extension(IServiceCollection services)
    {
        /// <summary>
        ///     Adds the fallback implementation for the interface if no other implementation is set.
        /// </summary>
        public IServiceCollection AddFallback<TInterface, TFallback>() where TInterface : class where TFallback : class, TInterface
        {
            services.TryAddSingleton<TInterface, TFallback>();
            return services;
        }

        public IServiceCollection AddHostedSingletonService<T>() where T : class, IHostedService => services.AddSingleton<T>().AddHostedService(provider => provider.GetRequiredService<T>());
        public IServiceCollection AddHostedSingletonService<TService, TImplementation>()
            where TImplementation : class, TService, IHostedService
            where TService : class => services.AddSingleton<TService, TImplementation>().AddHostedService(provider => (TImplementation)provider.GetRequiredService(typeof(TService)));

        public IServiceCollection AddNitroxOptions(ServerStartOptions startOptions)
        {
            services.AddOptionsWithValidateOnStart<ServerStartOptions, ServerStartOptions.Validator>()
                    .BindConfiguration("")
                    .Configure(options =>
                    {
                        if (string.IsNullOrWhiteSpace(options.GamePath))
                        {
                            options.GamePath = startOptions.GamePath;
                        }
                        if (string.IsNullOrWhiteSpace(options.NitroxAssetsPath))
                        {
                            options.NitroxAssetsPath = startOptions.NitroxAssetsPath;
                        }
                        if (string.IsNullOrWhiteSpace(options.NitroxAppDataPath))
                        {
                            options.NitroxAppDataPath = startOptions.NitroxAppDataPath;
                        }
                    });
            services.AddOptionsWithValidateOnStart<SubnauticaServerOptions, SubnauticaServerOptions.Validator>()
                    .BindConfiguration(SubnauticaServerOptions.CONFIG_SECTION_PATH)
                    .Configure((SubnauticaServerOptions options, IHostEnvironment environment) =>
                    {
                        options.Seed = options.Seed switch
                        {
                            null or "" when environment.IsDevelopment() => SubnauticaServerConstants.DEFAULT_DEVELOPMENT_SEED,
                            null or "" => newWorldSeed.Value,
                            _ => options.Seed
                        };
                    });
            services.AddHostedSingletonService<PersistNitroxSerializableConfigService>();
            return services;
        }

        /// <summary>
        ///     Provides a console reader, command registration and command handling to facilitate server administration.
        /// </summary>
        public IServiceCollection AddCommands() =>
            services.AddHostedSingletonService<CommandService>()
                    .AddHostedSingletonService<ConsoleInputService>()
                    .AddHostedSingletonService<CommandRegistryService>()
                    .AddSingleton<Func<CommandRegistryService>>(provider => provider.GetRequiredService<CommandRegistryService>)
                    .AddCommandHandlers()
                    .AddCommandArgConverters();

        /// <summary>
        ///     Adds all the services and managers necessary to simulate a Subnautica world.
        /// </summary>
        public IServiceCollection AddWorld()
        {
            // Hack: Save service strongly depends on WorldService so it's a Func<WorldService> to prevent StackOverflow. TODO: Remove need for WorldService; each service should save / load its own data through a common interface.
            services.AddHostedSingletonService<WorldService>()
                    .AddHostedSingletonService<TimeService>()
                    .AddHostedSingletonService<FmodService>()
                    .AddHostedSingletonService<PlayerService>()
                    .AddSingleton<IPlayerPropProvider>(provider => provider.GetRequiredService<PlayerService>())
                    .AddPlayerProperties()
                    .AddSingleton<Func<WorldService>>(provider => provider.GetRequiredService<WorldService>)
                    .AddSingleton<JoiningManager>()
                    .AddSingleton<BuildingManager>()
                    .AddSingleton<SleepManager>()
                    .AddSingleton<StoryManager>()
                    .AddSingleton<StoryScheduler>()
                    .AddSingleton<SimulationOwnershipData>()
                    .AddSingleton<WorldEntityManager>()
                    .AddSingleton<EntitySimulation>()
                    .AddSingleton<EscapePodManager>()
                    .AddSingleton<PdaManager>()
                    .AddSingleton<BatchEntitySpawner>()
                    .AddSingleton<EntityRegistry>()
                    .AddSingleton<SessionSettings>()
                    .AddSingleton<SubnauticaUweWorldEntityFactory>()
                    .AddSingleton<IEntityBootstrapperManager, SubnauticaEntityBootstrapperManager>()
                    .AddSingleton<EntitySpawnPointFactory, SubnauticaEntitySpawnPointFactory>();

            return services;
        }

        /// <summary>
        ///     Provides packet type registration, processing and a listener for these packets on a configured UDP port.
        /// </summary>
        public IServiceCollection AddPackets()
        {
            services.AddHostedSingletonService<LiteNetLibServerService>()
                    .AddHostedSingletonService<PacketSerializationService>()
                    .AddHostedSingletonService<PacketRegistryService>()
                    .AddPacketProcessors()
                    .TryAddSingletonLazyArrayProvider<IPacketProcessor>()
                    .AddSingleton<DefaultServerPacketProcessor>()
                    .AddSingleton<IPacketSender>(provider => provider.GetRequiredService<LiteNetLibServerService>());
            return services;
        }

        /// <summary>
        ///     Provides an API for local processes on the current machine to communicate and manage this server.
        /// </summary>
        public IServiceCollection AddLocalServerManagement() =>
            services
                .AddHostedSingletonService<ServersManagementService>()
                .AddHostedSingletonService<IProgressReporter, ServerLoadingProgressService>();

        public IServiceCollection AddSubnauticaResources() =>
            services
                .AddHostedSingletonService<SubnauticaResourceLoaderService>()
                .AddGameResources()
                .AddSingleton<BatchCellsParser>()
                .AddTransient<SubnauticaAssetsManager>()
                .AddSingleton<IUwePrefabFactory, SubnauticaUwePrefabFactory>()
                .AddTransient<IMonoBehaviourTemplateGenerator, ThreadSafeMonoCecilTempGenerator>();

        public IServiceCollection AddSaving() =>
            services
                .AddSaveUpgraders()
                .AddHostedSingletonService<SaveService>()
                .AddHostedSingletonService<AutoSaveService>()
                .AddSystemTextJsonConverters()
                .AddSingleton(provider =>
                {
                    JsonSerializerOptions options = new()
                    {
                        IgnoreReadOnlyProperties = true,
                        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
                        WriteIndented = false
                    };
                    options.Converters.Insert(0, new JsonStringEnumConverter());
                    bool atLeastOneConverter = false;
                    foreach (JsonConverter jsonConverter in provider.GetRequiredService<IEnumerable<JsonConverter>>())
                    {
                        atLeastOneConverter = true;
                        options.Converters.Insert(0, jsonConverter);
                    }
                    if (!atLeastOneConverter)
                    {
                        throw new InvalidOperationException("No json converters are registered!");
                    }
                    foreach (JsonConverterFactory jsonFactory in provider.GetRequiredService<IEnumerable<JsonConverterFactory>>())
                    {
                        options.Converters.Insert(0, jsonFactory);
                    }
                    options.TypeInfoResolver = new NitroxJsonTypeInfoResolver();
                    return options;
                });

        public IServiceCollection AddAppEvents() =>
            services
                .AddEvents()
                .AddEventTriggers();

        private IServiceCollection TryAddSingletonLazyArrayProvider<T>()
        {
            services.TryAddSingleton<Func<T[]>>(provider => () => provider.GetRequiredService<IEnumerable<T>>().ToArray());
            return services;
        }

        private IServiceCollection AddEvent<TImplementation, TEventArgs>() =>
            services
                .TryAddSingletonLazyArrayProvider<IEvent<TEventArgs>>()
                .AddSingleton(provider => (IEvent<TEventArgs>)provider.GetRequiredService<TImplementation>());
    }
}
