using System;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.MultiplayerSession;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class PlayerJoinedMultiplayerSession(PlayerContext playerContext, PlayerEntity playerEntity) : Packet
{
    public PlayerContext PlayerContext { get; } = playerContext;
    public PlayerEntity PlayerEntity { get; } = playerEntity;
}
