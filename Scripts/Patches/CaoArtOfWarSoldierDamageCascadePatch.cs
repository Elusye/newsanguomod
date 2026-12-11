using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using newsanguo.Scripts.Monsters;
using newsanguo.Scripts.Powers;

namespace newsanguo.Scripts.Patches;

[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyPreBlockDamageTarget))]
public static class QingzhouSoldierPreBlockTargetPatch
{
    public static void Postfix(Creature originalTarget, ValueProp props, ref Creature? __result)
    {
        if (CaoArtOfWarSoldierDamageCascadePatch.FindingFallbackPet) return;
        if (CaoArtOfWarSoldierDamageCascadePatch.Recalculating)
        {
            __result = null;
            return;
        }
        if (originalTarget.IsAlive && props.IsPoweredAttack())
            __result = CaoArtOfWarPower.GetLivingSoldiersInSummonOrder(originalTarget).FirstOrDefault() ?? __result;
    }
}

// 0.114：只在试算阶段构建额外结果，实际扣血和回调在结算阶段执行。
[HarmonyPatch(typeof(CreatureCmd), "GetDamageResults")]
public static class CaoArtOfWarSoldierDamageCascadePatch
{
    [ThreadStatic] internal static bool Recalculating;
    [ThreadStatic] internal static bool FindingFallbackPet;
    private static readonly ConditionalWeakTable<DamageResult, List<DamageResult>> ExtraResults = new();
    private static readonly MethodInfo Calculate = AccessTools.Method(typeof(CreatureCmd), "GetDamageResults");

    public static void Postfix(IRunState runState, ICombatState? combatState, Creature target,
        ValueProp props, Creature? dealer, CardModel? cardSource, object[] __args, ref DamageResults __result)
    {
        if (Recalculating || __result.preBlockRedirect is not { } first ||
            first.Receiver.Monster is not QingzhouSoldier || first.Receiver.PetOwner?.Creature != target ||
            first.OverkillDamage <= 0) return;

        int remaining = first.OverkillDamage;
        List<DamageResult> extras = [];
        foreach (var soldier in CaoArtOfWarPower.GetLivingSoldiersInSummonOrder(target))
        {
            if (remaining <= 0) break;
            if (soldier == first.Receiver || !soldier.IsAlive) continue;
            var loss = soldier.LoseHpInternal(remaining, dryRun: true);
            extras.Add(new DamageResult(soldier, props)
            {
                OriginalTarget = target,
                IntendedHpLoss = remaining,
                UnblockedDamage = loss.hpLost,
                WasTargetKilled = loss.killed,
                OverkillDamage = loss.overkillAmount
            });
            remaining = loss.overkillAmount;
        }
        // 青州兵链耗尽后，继续询问原版钩子（瓦皮等），不能直接跳到玩家格挡。
        // 此查询跳过本模组的青州兵重定向，避免试算时仍存活的兵被再次选中。
        if (remaining > 0)
        {
            Creature? fallback;
            FindingFallbackPet = true;
            try { fallback = Hook.ModifyPreBlockDamageTarget(combatState, target, remaining, props, dealer); }
            finally { FindingFallbackPet = false; }
            if (fallback is { IsAlive: true } && fallback != target && fallback.Monster is not QingzhouSoldier)
            {
                var loss = fallback.LoseHpInternal(remaining, dryRun: true);
                extras.Add(new DamageResult(fallback, props)
                {
                    OriginalTarget = target,
                    IntendedHpLoss = remaining,
                    UnblockedDamage = loss.hpLost,
                    WasTargetKilled = loss.killed,
                    OverkillDamage = loss.overkillAmount
                });
                remaining = loss.overkillAmount;
            }
        }
        if (extras.Count == 0) return;

        // 青州兵、原版前置宠物和 BeforeWuppy 限额已结算，只重算格挡／奥斯提部分。
        Recalculating = true;
        DamageResults rest;
        try
        {
            // 0.115 将末尾 CardPlay 改为 DamagePreviewTiming；保留原始参数，
            // 仅替换剩余伤害，避免绑定旧参数导致整个补丁挂载失败。
            object[] arguments = (object[])__args.Clone();
            int damageIndex = Array.FindIndex(Calculate.GetParameters(), parameter => parameter.Name == "damage");
            arguments[damageIndex] = (decimal)remaining;
            rest = (DamageResults)Calculate.Invoke(null, arguments)!;
        }
        finally { Recalculating = false; }
        rest.preBlockRedirect = first;
        rest.beforeWuppyHpLossModifiers = __result.beforeWuppyHpLossModifiers;
        ExtraResults.Add(first, extras);
        Godot.GD.Print($"[newsanguo][QingzhouDamage] prepared key={RuntimeHelpers.GetHashCode(first)} first={first.Receiver.CombatId} extra={extras.Count} hpLoss={string.Join(",", extras.Select(e => $"{e.Receiver.CombatId}:{e.Receiver.CurrentHp}->{e.UnblockedDamage}"))}");
        __result = rest;
    }

    internal static IReadOnlyList<DamageResult> Extras(DamageResults results) =>
        results.preBlockRedirect is { } first && ExtraResults.TryGetValue(first, out var extras)
            ? extras : Array.Empty<DamageResult>();
}

[HarmonyPatch(typeof(DamageResults), nameof(DamageResults.AllResults))]
public static class QingzhouSoldierExtraDamageResultsPatch
{
    public static void Postfix(DamageResults __instance, ref IEnumerable<DamageResult> __result)
    {
        var extras = CaoArtOfWarSoldierDamageCascadePatch.Extras(__instance);
        if (extras.Count > 0) __result = __result.Concat(extras);
    }
}

[HarmonyPatch]
public static class QingzhouSoldierApplyExtraDamagePatch
{
    // 动画模组可能先编译 Damage 的调用方，导致小型 async 入口已被内联。
    // 挂到实际执行体，而不是只构造状态机的入口；仅首次进入时扣血。
    private static readonly MethodInfo Entry = AccessTools.Method(typeof(CreatureCmd), "ApplyDamageResults");
    private static readonly Type StateMachine = Entry.GetCustomAttribute<AsyncStateMachineAttribute>()!.StateMachineType;
    private static readonly FieldInfo State = AccessTools.Field(StateMachine, "<>1__state");
    private static readonly FieldInfo Results = AccessTools.Field(StateMachine, "results");
    public static MethodBase TargetMethod() => AccessTools.Method(StateMachine, "MoveNext");

    public static void Prefix(object __instance)
    {
        if ((int)State.GetValue(__instance)! != -1) return;
        DamageResults results = (DamageResults)Results.GetValue(__instance)!;
        var extras = CaoArtOfWarSoldierDamageCascadePatch.Extras(results);
        if (results.preBlockRedirect?.Receiver.Monster is QingzhouSoldier)
        {
            var first = results.preBlockRedirect;
            var patchInfo = Harmony.GetPatchInfo(TargetMethod());
            Godot.GD.Print($"[newsanguo][QingzhouDamage] apply key={RuntimeHelpers.GetHashCode(first)} first={first.Receiver.CombatId} extra={extras.Count} prefixOwners={string.Join(",", patchInfo?.Prefixes.Select(p => p.owner) ?? Array.Empty<string>())}");
        }
        foreach (var extra in extras)
        {
            int before = extra.Receiver.CurrentHp;
            extra.Receiver.LoseHpInternal(extra.UnblockedDamage);
            Godot.GD.Print($"[newsanguo][QingzhouDamage] applied soldier={extra.Receiver.CombatId} hp={before}->{extra.Receiver.CurrentHp} expectedLoss={extra.UnblockedDamage}");
        }
    }
}
