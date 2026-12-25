using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Vehicles;

public abstract class VehicleMovementReplicator : MovementReplicator
{
    protected static readonly int VIEW_YAW = Animator.StringToHash("view_yaw");
    protected static readonly int VIEW_PITCH = Animator.StringToHash("view_pitch");

    /// <summary>
    ///     Set to true to keep treating packets but stop applying position (e.g. during an animation)
    /// </summary>
    public bool Suppressed { get; set; }

    public abstract void Enter(RemotePlayer remotePlayer);
    public abstract void Exit();

    public override void SetCoordinates(Vector3 position, Quaternion rotation)
    {
        if (!Suppressed)
        {
            base.SetCoordinates(position, rotation);
        }
    }
}
