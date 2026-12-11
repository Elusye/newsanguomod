using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Models;
using newsanguo.Scripts.Cards;
namespace newsanguo.Scripts.Patches;

/// <summary>只隐藏地域牌的保留关键词行，不改变实际保留规则。</summary>
[HarmonyPatch]
public static class TerritoryDescriptionPatch
{
    private static Func<CardKeyword, string> _originalText = null!;
    public static MethodBase TargetMethod() => AccessTools.GetDeclaredMethods(typeof(CardModel))
        .Single(method => method.Name == "GetDescriptionForPile" && method.GetParameters().Length == 3);
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var replacement = AccessTools.Method(typeof(TerritoryDescriptionPatch), nameof(GetKeywordText));
        int replaced = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.operand is MethodInfo method && method.Name == "GetCardText" &&
                method.GetParameters().Length == 1 && method.GetParameters()[0].ParameterType == typeof(CardKeyword))
            {
                _originalText ??= method.CreateDelegate<Func<CardKeyword, string>>();
                // 原栈已有关键词，再压入卡牌；空文本会被原版结尾过滤掉。
                var loadCard = new CodeInstruction(OpCodes.Ldarg_0);
                loadCard.labels.AddRange(instruction.labels);
                instruction.labels.Clear();
                loadCard.blocks.AddRange(instruction.blocks);
                instruction.blocks.Clear();
                yield return loadCard;
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
                replaced++;
            }
            yield return instruction;
        }
        if (replaced == 0) throw new InvalidOperationException("No card keyword text calls found in description generation.");
    }
    private static string GetKeywordText(CardKeyword keyword, CardModel card) =>
        keyword == CardKeyword.Retain && TerritoryCardTemplate.HasTerritoryKeyword(card)
            ? string.Empty : _originalText(keyword);
}
