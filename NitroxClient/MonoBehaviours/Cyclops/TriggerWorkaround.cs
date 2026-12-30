using System;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Cyclops;

/// <summary>
/// With the changes to the Player's colliders, the cyclops doesn't detect the player entering or leaving to triggers
/// The easiest workaround is to replace proximity detection by distance checks.
/// </summary>
/// <remarks>
/// Works for <see cref="CyclopsLightingPanel"/> and <see cref="CyclopsSubNameScreen"/>.
/// </remarks>
public class TriggerWorkaround : MonoBehaviour
{
    private const float CHECK_INTERVAL = 0.1f;
    private const string ANIMATOR_PARAM = "PanelActive";

    private float detectionRangeSqr;
    private bool initialized;
    private bool playerIn;

    private NitroxCyclops cyclops;
    private Animator animator;
    private Action onEnterCallback;
    private string onExitInvokeCallback;
    private MonoBehaviour targetBehaviour;
    private Func<bool> canEnterPredicate;
    private Transform cachedTransform;
    private Transform playerTransform;

    public void Initialize(NitroxCyclops cyclops, Animator animator, Action onEnterCallback, string onExitInvokeCallback, MonoBehaviour targetBehaviour, float detectionRange, Func<bool> canEnterPredicate = null)
    {
        this.cyclops = cyclops;
        this.animator = animator;
        this.onEnterCallback = onEnterCallback;
        this.onExitInvokeCallback = onExitInvokeCallback;
        this.targetBehaviour = targetBehaviour;
        this.canEnterPredicate = canEnterPredicate;
        detectionRangeSqr = detectionRange * detectionRange;
        cachedTransform = transform;
        playerTransform = Player.main.transform;
        initialized = true;
    }

    public void OnEnable()
    {
        if (initialized && !IsInvoking(nameof(CheckProximity)))
        {
            InvokeRepeating(nameof(CheckProximity), 0f, CHECK_INTERVAL);
        }
    }

    public void OnDisable()
    {
        CancelInvoke(nameof(CheckProximity));
        ExitPanel();
    }

    /// <summary>
    /// Code adapted from <see cref="CyclopsSubNameScreen.OnTriggerEnter"/> and <see cref="CyclopsSubNameScreen.OnTriggerExit"/>
    /// </summary>
    private void CheckProximity()
    {
        // Virtual is not null only when the local player is aboard
        if (cyclops.Virtual && (playerTransform.position - cachedTransform.position).sqrMagnitude < detectionRangeSqr)
        {
            if (!playerIn && (canEnterPredicate == null || canEnterPredicate()))
            {
                playerIn = true;
                animator.SetBool(ANIMATOR_PARAM, true);
                onEnterCallback();
                targetBehaviour.CancelInvoke(onExitInvokeCallback);
            }
            return;
        }

        ExitPanel();
    }

    private void ExitPanel()
    {
        if (!playerIn)
        {
            return;
        }

        playerIn = false;
        if (animator && animator.isActiveAndEnabled)
        {
            animator.SetBool(ANIMATOR_PARAM, false);
        }
        if (targetBehaviour)
        {
            targetBehaviour.Invoke(onExitInvokeCallback, 0.5f);
        }
    }
}
