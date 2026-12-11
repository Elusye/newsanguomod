using HarmonyLib;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using newsanguo.Scripts.Events;
namespace newsanguo.Scripts.Patches;
[HarmonyPatch(typeof(RunManager), "RollRoomTypeFor")]
public static class GuanYuDeliveryRoomPatch
{
    public static bool Prefix(RunManager __instance, MapPointType pointType, ref RoomType __result)
    {
        if (pointType != MapPointType.Unknown || (__instance.DebugOnlyGetState() is not { } run || !GuanYusMight.ShouldForce(run))) return true;
        __result = RoomType.Event;
        return false;
    }
}
[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyNextEvent))]
public static class GuanYuDeliveryEventPatch
{
    public static void Postfix(IRunState runState, ref EventModel __result)
    {
        if (GuanYusMight.ShouldForce(runState)) __result = ModelDb.Event<GuanYusMight>();
    }
}
