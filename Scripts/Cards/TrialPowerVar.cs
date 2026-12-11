using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using newsanguo.Scripts.Settings;

namespace newsanguo.Scripts.Cards;

// 保存已应用差值，克隆/升级/预览重复刷新不会累加削减。
internal sealed class TrialPowerVar<T> : PowerVar<T> where T : PowerModel
{
    private readonly decimal _normalBase, _normalUpgrade, _trialBase, _trialUpgrade;
    private decimal _appliedDelta;
    public TrialPowerVar(decimal normalBase, decimal normalUpgrade, decimal trialBase, decimal trialUpgrade)
        : base(normalBase)
    {
        _normalBase = normalBase; _normalUpgrade = normalUpgrade;
        _trialBase = trialBase; _trialUpgrade = trialUpgrade;
    }
    public void Refresh()
    {
        decimal delta = BalanceAdjustments.WineTrialEnabled
            ? _trialBase - _normalBase + ((_owner as CardModel)?.CurrentUpgradeLevel ?? 0) * (_trialUpgrade - _normalUpgrade)
            : 0m;
        if (delta == _appliedDelta) return;
        BaseValue += delta - _appliedDelta;
        _appliedDelta = delta;
    }
    public override void SetOwner(AbstractModel owner) { base.SetOwner(owner); Refresh(); }
    public override void UpdateCardPreview(CardModel card, CardPreviewMode mode, Creature? target, bool runGlobalHooks)
    {
        Refresh();
        base.UpdateCardPreview(card, mode, target, runGlobalHooks);
    }
}
internal static class TrialCardValues
{
    public static void Refresh(CardModel card)
    {
        foreach (var value in card.DynamicVars.Values)
        {
            if (value is TrialPowerVar<newsanguo.Scripts.Powers.DrunkenMightPower> wine) wine.Refresh();
            if (value is TrialPowerVar<newsanguo.Scripts.Powers.ToABiggerGobletPower> goblet) goblet.Refresh();
            if (value is TrialPowerVar<newsanguo.Scripts.Powers.FeelNoAcidPower> acid) acid.Refresh();
            if (value is TrialPowerVar<newsanguo.Scripts.Powers.WellFedWellClothedPower> fed) fed.Refresh();
        }
    }
}
