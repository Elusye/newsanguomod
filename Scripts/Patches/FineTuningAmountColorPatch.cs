using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using newsanguo.Scripts.Enchantments;
namespace newsanguo.Scripts.Patches;
[HarmonyPatch(typeof(NCard), "UpdateEnchantmentVisuals")]
public static class FineTuningAmountColorPatch
{
    public static void Postfix(NCard __instance)
    {
        if (__instance.Model?.Enchantment is not FineTuning tuning) return;
        var label = __instance.GetNode<MegaLabel>("%Enchantment/Label");
        int amount = tuning.BlockAdjustment;
        if (amount != 0) label.SelfModulate = amount > 0 ? StsColors.green : StsColors.red;
        label.SetTextAutoSize(amount > 0 ? $"+{amount}" : amount.ToString());
    }
}
