using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

[TestClass]
public class EntitySpawnedByClientProcessorTest
{
    private static readonly NitroxTechType copper = new("Copper");
    private const string COPPER_CLASS_ID = "63e251a6-fb65-454b-84b0-4493e19f73cd";

    private EntityRegistry entityRegistry;
    private WorldEntityManager worldEntityManager;
    private EntitySpawnedByClientProcessor processor;
    private AuthProcessorContext context;

    [TestInitialize]
    public void Setup()
    {
        IPacketSender packetSender = Substitute.For<IPacketSender>();
        entityRegistry = new EntityRegistry(NullLogger<EntityRegistry>.Instance);
        PlayerManager playerManager = new(null, null, null, NullLogger<PlayerManager>.Instance);
        worldEntityManager = new WorldEntityManager(packetSender, entityRegistry, null, playerManager, null, NullLogger<WorldEntityManager>.Instance);
        processor = new EntitySpawnedByClientProcessor(playerManager, entityRegistry, worldEntityManager, null);
        context = new AuthProcessorContext(null, packetSender);
    }

    private WorldEntity CopperOnTheGround(NitroxId id, NitroxVector3 position)
    {
        WorldEntity copperChunk = new(position, NitroxQuaternion.Identity, NitroxVector3.One, copper, 0, COPPER_CLASS_ID, false, id, null);
        entityRegistry.AddOrUpdate(copperChunk);
        worldEntityManager.TrackEntityInTheWorld(copperChunk);
        return copperChunk;
    }

    private bool IsInItsCell(WorldEntity worldEntity) => worldEntityManager.GetEntities(worldEntity.AbsoluteEntityCell).Any(entity => entity.Id == worldEntity.Id);

    [TestMethod]
    public async Task ItemPutStraightIntoAContainer_LeavesTheGround()
    {
        NitroxId copperId = new();
        WorldEntity copperChunk = CopperOnTheGround(copperId, new NitroxVector3(-102.6f, -5.6f, -172.8f));
        IsInItsCell(copperChunk).Should().BeTrue();

        InventoryItemEntity copperInLocker = new(copperId, COPPER_CLASS_ID, copper, null, new NitroxId(), []);
        await processor.Process(context, new EntitySpawnedByClient(copperInLocker, true, false));

        IsInItsCell(copperChunk).Should().BeFalse("the server would otherwise spawn it again on the ground for whoever loads this cell");
        entityRegistry.GetEntityById(copperId).Value.Should().BeSameAs(copperInLocker);
    }

    [TestMethod]
    public async Task WorldEntityRespawnedElsewhere_LeavesItsOldCell()
    {
        NitroxId copperId = new();
        WorldEntity copperChunk = CopperOnTheGround(copperId, new NitroxVector3(-192.6f, -27.2f, 2.9f));

        WorldEntity movedCopper = new(new NitroxVector3(-102.6f, -5.6f, -172.8f), NitroxQuaternion.Identity, NitroxVector3.One, copper, 0, COPPER_CLASS_ID, false, copperId, null);
        copperChunk.AbsoluteEntityCell.Should().NotBe(movedCopper.AbsoluteEntityCell);
        await processor.Process(context, new EntitySpawnedByClient(movedCopper, false, false));

        IsInItsCell(copperChunk).Should().BeFalse();
        IsInItsCell(movedCopper).Should().BeTrue();
    }
}
