using System.Collections;
using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Equipment;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Equipment.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel;

public class PlayerModelManager(IEnumerable<IColorSwapManager> colorSwapManagers)
{
    private readonly IEnumerable<IColorSwapManager> colorSwapManagers = colorSwapManagers;
    private GameObject remotePlayerSignalPrefab;

    public IEnumerator PrepareSignalPrefab()
    {
        CoroutineTask<GameObject> signalHandle = AddressablesUtility.InstantiateAsync("WorldEntities/Environment/Generated/Signal.prefab", Multiplayer.Main.transform, awake: false);
        yield return signalHandle;

        GameObject go = signalHandle.GetResult();
        go.name = "RemotePlayerSignalPrototype";
        go.transform.localScale = new Vector3(.5f, .5f, .5f);
        go.transform.localPosition = new Vector3(0, 0.8f, 0);
        go.SetActive(false);

        // SignalPing is not required for player as we don't need to display text or anchor to a specific world position
        // we also take a dependency on the lack of signalping later to differentiate remote player pings from others.
        Object.DestroyImmediate(go.GetComponent<SignalPing>());

        remotePlayerSignalPrefab = go;
    }

    public void BeginApplyPlayerColor(INitroxPlayer player)
    {
        Multiplayer.Main.StartCoroutine(ApplyPlayerColor(player, colorSwapManagers));
    }

    /// <remarks>
    /// This manager is registered as a single shared instance (<c>InstancePerLifetimeScope</c>), so the returned handlers
    /// must be kept by the caller (one list per remote player) instead of being cached here. Storing them on this manager
    /// previously caused every remote player to share the same handler list, so only the most recently (re)spawned
    /// remote player's equipment would ever be updated correctly.
    /// </remarks>
    public List<IEquipmentVisibilityHandler> RegisterEquipmentVisibilityHandler(GameObject playerModel)
    {
        return new List<IEquipmentVisibilityHandler>
        {
            new DiveSuitVisibilityHandler(playerModel),
            new ScubaSuitVisibilityHandler(playerModel),
            new FinsVisibilityHandler(playerModel),
            new RadiationSuitVisibilityHandler(playerModel),
            new ReinforcedSuitVisibilityHandler(playerModel),
            new StillSuitVisibilityHandler(playerModel)
        };
    }

    public static void UpdateEquipmentVisibility(List<IEquipmentVisibilityHandler> equipmentVisibilityHandlers, IReadOnlyList<TechType> currentEquipment)
    {
        foreach (IEquipmentVisibilityHandler equipmentVisibilityHandler in equipmentVisibilityHandlers)
        {
            equipmentVisibilityHandler.UpdateEquipmentVisibility(currentEquipment);
        }
    }

    public void AttachPing(INitroxPlayer player)
    {
        GameObject signalBase = Object.Instantiate(remotePlayerSignalPrefab, player.PlayerModel.transform, false);
        signalBase.name = $"signal_{player.PlayerName}";
        signalBase.SetActive(true);

        PingInstance ping = signalBase.GetComponent<PingInstance>();
        ping.Initialize();
        ping.SetLabel($"Player {player.PlayerName}");
        ping.pingType = PingType.Signal;
        // ping will be moved to the player list tab
        ping.displayPingInManager = false;

        SetInGamePingColor(player, ping);
    }

    private static void SetInGamePingColor(INitroxPlayer player, PingInstance ping)
    {
        uGUI_Pings pings = Object.FindObjectOfType<uGUI_Pings>();

        pings.OnColor(ping.Id, player.PlayerSettings.PlayerColor.ToUnity());
    }

    private static IEnumerator ApplyPlayerColor(INitroxPlayer player, IEnumerable<IColorSwapManager> colorSwapManagers)
    {
        ColorSwapAsyncOperation swapOperation = new(player, colorSwapManagers);

        swapOperation.BeginColorSwap();
        yield return new WaitUntil(swapOperation.IsColorSwapComplete);
        // Don't apply if Player disconnected
        if (player.PlayerModel)
        {
            swapOperation.ApplySwappedColors();
        }
    }
}
