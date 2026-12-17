using System.Reflection;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// FPSInputModule skips mouse processing on the frame following a input group change. If the mouse button is released
/// during that frame, the release is never seen and the pointer stays registered as dragging the input field: moving
/// the mouse then keeps changing the text selection, and the next typed character replaces the selected text.
/// Ignoring drag events while no mouse button is held makes such a stale drag harmless.
/// </summary>
public sealed partial class InputField_OnDrag_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((InputField t) => t.OnDrag(default(PointerEventData)));

    public static bool Prefix() => UnityEngine.Input.GetMouseButton(0);
}
