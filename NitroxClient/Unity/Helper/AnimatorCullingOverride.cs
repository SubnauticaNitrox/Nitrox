using System.Runtime.CompilerServices;
using UnityEngine;

namespace NitroxClient.Unity.Helper;

/// <summary>
/// Ref-counted override that forces <see cref="AnimatorCullingMode.AlwaysAnimate"/> on an <see cref="Animator"/>
/// and restores its original culling mode when the last active cinematic or docking sequence ends.
/// </summary>
public static class AnimatorCullingOverride
{
    private static readonly ConditionalWeakTable<Animator, CullingState> states = new();

    public static void Acquire(Animator animator)
    {
        if (!animator)
        {
            return;
        }

        if (!states.TryGetValue(animator, out CullingState state))
        {
            state = new CullingState(animator.cullingMode);
            states.Add(animator, state);
        }

        state.RefCount++;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    public static void Restore(Animator animator)
    {
        if (!animator || !states.TryGetValue(animator, out CullingState state))
        {
            return;
        }

        state.RefCount--;
        if (state.RefCount <= 0)
        {
            animator.cullingMode = state.OriginalMode;
            states.Remove(animator);
        }
        else
        {
            // Keep AlwaysAnimate active in case vanilla code (e.g. PlayerCinematicController.EndCinematicMode)
            // just reset cullingMode to CullCompletely while another cinematic still holds a reference.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }

    private sealed class CullingState(AnimatorCullingMode originalMode)
    {
        public AnimatorCullingMode OriginalMode { get; } = originalMode;
        public int RefCount { get; set; }
    }
}
