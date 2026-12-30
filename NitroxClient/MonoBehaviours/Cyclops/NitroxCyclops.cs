using System.Collections.Generic;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.MonoBehaviours.Vehicles;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Cyclops;

/// <summary>
/// Script responsible for managing all player movement-related interactions.
/// </summary>
public class NitroxCyclops : MonoBehaviour
{
    public VirtualCyclops Virtual;
    private SubRoot subRoot;
    private Rigidbody rigidbody;
    private WorldForces worldForces;
    private Stabilizer stabilizer;
    private CyclopsNoiseManager cyclopsNoiseManager;

    public readonly Dictionary<INitroxPlayer, CyclopsPawn> Pawns = [];

    public static readonly Dictionary<NitroxCyclops, float> ScaledNoiseByCyclops = [];

    private TriggerWorkaround[] triggerWorkarounds = [];

    public void Awake()
    {
        cyclopsNoiseManager = GetComponent<CyclopsNoiseManager>();
        rigidbody = GetComponent<Rigidbody>();
        stabilizer = GetComponent<Stabilizer>();
        subRoot = GetComponent<SubRoot>();
        worldForces = GetComponent<WorldForces>();
    }

    public void Start()
    {
        bool isReceiving = TryGetComponent(out CyclopsMovementReplicator _);
        UWE.Utils.SetIsKinematicAndUpdateInterpolation(rigidbody, isReceiving, true);

        WorkaroundColliders();

        ScaledNoiseByCyclops[this] = 0f;
    }

    public void Update()
    {
        MaintainPawns();

        // Calculation from AttackCyclops.UpdateAggression
        ScaledNoiseByCyclops[this] = Mathf.Lerp(0f, 150f, cyclopsNoiseManager.GetNoisePercent());
    }

    public void OnDestroy()
    {
        ScaledNoiseByCyclops.Remove(this);
    }

    /// <summary>
    /// Triggers required on-remove callbacks on children player objects, including the local player.
    /// </summary>
    public void RemoveAllPlayers()
    {
        // This will call OnLocalPlayerExit
        if (Player.main.currentSub == subRoot)
        {
            Player.main.SetCurrentSub(null);
        }

        foreach (RemotePlayerIdentifier remotePlayerIdentifier in GetComponentsInChildren<RemotePlayerIdentifier>(true))
        {
            remotePlayerIdentifier.RemotePlayer.ResetStates();
            OnPlayerExit(remotePlayerIdentifier.RemotePlayer);
        }
    }

    /// <summary>
    /// Parents local player to the cyclops and registers it in the current cyclops.
    /// </summary>
    public void OnLocalPlayerEnter()
    {
        Virtual = VirtualCyclops.Instance;
        Virtual.SetCurrentCyclops(this);

        Player.mainObject.transform.parent = subRoot.transform;
        CyclopsPawn pawn = AddPawnForPlayer(this.Resolve<ILocalNitroxPlayer>());
        CyclopsMotor cyclopsMotor = CyclopsMotor.Main;
        cyclopsMotor.SetCyclops(this, subRoot, pawn);
        cyclopsMotor.ToggleCyclopsMotor(true);

        foreach (TriggerWorkaround workaround in triggerWorkarounds)
        {
            workaround.enabled = true;
        }
    }

    /// <summary>
    /// Unregisters the local player from the current cyclops. Ensures the player is not weirdly rotated when it leaves the cyclops.
    /// </summary>
    public void OnLocalPlayerExit()
    {
        RemovePawnForPlayer(this.Resolve<ILocalNitroxPlayer>());
        Player.main.transform.parent = null;
        Player.main.transform.rotation = Quaternion.Euler(0f, Player.main.transform.eulerAngles.y, 0f);
        CyclopsMotor cyclopsMotor = CyclopsMotor.Main;
        cyclopsMotor.ToggleCyclopsMotor(false);
        cyclopsMotor.Pawn = null;

        if (Virtual)
        {
            Virtual.SetCurrentCyclops(null);
        }

        foreach (TriggerWorkaround workaround in triggerWorkarounds)
        {
            workaround.enabled = false;
        }
    }

    /// <summary>
    /// Registers a remote player for it to get a pawn in the current cyclops.
    /// </summary>
    public void OnPlayerEnter(RemotePlayer remotePlayer)
    {
        remotePlayer.Pawn = AddPawnForPlayer(remotePlayer);
    }

    /// <summary>
    /// Unregisters a remote player from the current cyclops.
    /// </summary>
    public void OnPlayerExit(RemotePlayer remotePlayer)
    {
        RemovePawnForPlayer(remotePlayer);
        remotePlayer.Pawn = null;
    }

    public void MaintainPawns()
    {
        foreach (CyclopsPawn pawn in Pawns.Values)
        {
            if (pawn.MaintainPredicate())
            {
                pawn.MaintainPosition();
            }
        }
    }

    public CyclopsPawn AddPawnForPlayer(INitroxPlayer player)
    {
        if (!Pawns.TryGetValue(player, out CyclopsPawn pawn))
        {
            pawn = new(player, this);
            Pawns.Add(player, pawn);
        }
        return pawn;
    }

    public void RemovePawnForPlayer(INitroxPlayer player)
    {
        if (Pawns.TryGetValue(player, out CyclopsPawn pawn))
        {
            pawn.Terminate();
        }
        Pawns.Remove(player);
    }

    public void SetBroadcasting()
    {
        UWE.Utils.SetIsKinematicAndUpdateInterpolation(rigidbody, false, true);
        worldForces.enabled = true;
        stabilizer.stabilizerEnabled = true;
    }

    public void SetReceiving()
    {
        UWE.Utils.SetIsKinematicAndUpdateInterpolation(rigidbody, true, true);
        worldForces.enabled = false;
        stabilizer.stabilizerEnabled = false;
    }

    public void SetVehicleCollisionsIgnored(Vehicle vehicle, bool ignored)
    {
        if (!vehicle)
        {
            return;
        }

        Collider[] cyclopsColliders = GetComponentsInChildren<Collider>(false);
        Collider[] vehicleColliders = vehicle.GetComponentsInChildren<Collider>(false);

        foreach (Collider cyclopsCollider in cyclopsColliders)
        {
            // Keep trigger colliders (e.g. LaunchbayAreaEnter/Exit) active so the bay doors still react to remote vehicles
            if (!cyclopsCollider.enabled || cyclopsCollider.isTrigger)
            {
                continue;
            }
            foreach (Collider vehicleCollider in vehicleColliders)
            {
                if (!vehicleCollider.enabled || vehicleCollider.isTrigger)
                {
                    continue;
                }
                Physics.IgnoreCollision(cyclopsCollider, vehicleCollider, ignored);
            }
        }
    }

    private void WorkaroundColliders()
    {
        LiveMixin liveMixin = GetComponent<LiveMixin>();
        float playerRadius = Player.main.playerController.controllerRadius;

        CyclopsSubNameScreen cyclopsSubNameScreen = transform.GetComponentInChildren<CyclopsSubNameScreen>(true);
        TriggerWorkaround subNameTriggerWorkaround = cyclopsSubNameScreen.gameObject.AddComponent<TriggerWorkaround>();
        subNameTriggerWorkaround.enabled = false;
        subNameTriggerWorkaround.Initialize(this, cyclopsSubNameScreen.animator, cyclopsSubNameScreen.ContentOn, nameof(CyclopsSubNameScreen.ContentOff), cyclopsSubNameScreen, 3.0f + playerRadius, liveMixin.IsAlive);

        CyclopsLightingPanel cyclopsLightingPanel = transform.GetComponentInChildren<CyclopsLightingPanel>(true);
        TriggerWorkaround lightingTriggerWorkaround = cyclopsLightingPanel.gameObject.AddComponent<TriggerWorkaround>();
        lightingTriggerWorkaround.enabled = false;
        lightingTriggerWorkaround.Initialize(this, cyclopsLightingPanel.uiPanel, cyclopsLightingPanel.ButtonsOn, nameof(CyclopsLightingPanel.ButtonsOff), cyclopsLightingPanel, 3.217f + playerRadius);

        triggerWorkarounds = [subNameTriggerWorkaround, lightingTriggerWorkaround];
        if (subRoot.playerInside)
        {
            foreach (TriggerWorkaround workaround in triggerWorkarounds)
            {
                workaround.enabled = true;
            }
        }
    }
}
