using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Broadcasts the destruction of the items a bioreactor has used up.
/// </summary>
public sealed partial class BaseBioReactor_OnRemoveItem_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BaseBioReactor t) => t.OnRemoveItem(default));

    public static void Postfix(BaseBioReactor __instance, InventoryItem item)
    {
        // BaseBioReactor.ProducePower lists what it uses up, other removals (e.g. taking the reactor apart) are not ours to send
        if (__instance.toRemove.Contains(item.item) && item.item.TryGetIdOrWarn(out NitroxId itemId))
        {
            Resolve<IPacketSender>().Send(new EntityDestroyed(itemId));
        }
    }
}
