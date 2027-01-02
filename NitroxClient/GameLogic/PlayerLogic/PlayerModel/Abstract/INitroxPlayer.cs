using Nitrox.Model.Core;
using Nitrox.Model.Subnautica.MultiplayerSession;
using UnityEngine;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract
{
    public interface INitroxPlayer
    {
        GameObject Body { get; }
        GameObject PlayerModel { get; }
        SessionId SessionId { get; }
        string PlayerName { get; }
        PlayerSettings PlayerSettings { get; }
    }
}
