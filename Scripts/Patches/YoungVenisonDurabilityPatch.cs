using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using newsanguo.Scripts.Cards;
namespace newsanguo.Scripts.Patches;
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterDamageReceived))]
public static class YoungVenisonDurabilityPatch
{
    public static void Postfix(Creature target, DamageResult result, ref Task __result)
    {
        if (target.Player is not null && result.UnblockedDamage > 0)
            __result = Reduce(__result, target);
    }
    private static async Task Reduce(Task original, Creature target)
    {
        await original;
        foreach (var card in target.Player!.Deck.Cards.OfType<YoungVenison>().ToArray())
        {
            card.Durability = Math.Max(0, card.Durability - 1);
        }
    }
}

// 战斗结算完成后再修改永久牌组，避免在受伤回调中移除任务牌。
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCombatEnd))]
public static class YoungVenisonCombatEndPatch
{
    public static void Postfix(MegaCrit.Sts2.Core.Runs.IRunState runState, ref Task __result)
        => __result = Cleanup(__result, runState);
    private static async Task Cleanup(Task original, MegaCrit.Sts2.Core.Runs.IRunState runState)
    {
        await original;
        foreach (var player in runState.Players)
            foreach (var card in player.Deck.Cards.OfType<YoungVenison>().Where(card => card.Durability <= 0).ToArray())
                await CardPileCmd.RemoveFromDeck(card);
    }
}
