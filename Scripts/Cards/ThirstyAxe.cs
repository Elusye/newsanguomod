using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using newsanguo.Scripts.Characters;
using newsanguo.Scripts.Powers;
namespace newsanguo.Scripts.Cards;

[RegisterCard(typeof(ShuHanCardPool))]
public class ThirstyAxe : NewsanguoCardTemplate
{
    public ThirstyAxe() : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy) { }
    public override CardAssetProfile AssetProfile => new(
        PortraitPath: "res://newsanguo/images/cards/ThirstyAxe.png");
    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(14m, ValueProp.Move), new DynamicVar("WineMultiplier", 3m)];
    public decimal WineMultiplier => DynamicVars["WineMultiplier"].BaseValue;
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [StatPowerGroups.StrengthTip()];
    // 酒力本身已有本牌倍率，只为原版力量和活力补足剩余倍数。
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (cardSource != this || dealer != Owner.Creature || !props.IsPoweredAttack()) return 0m;
        decimal bonus = 0m;
        if (dealer.GetPower<StrengthPower>() is { } strength)
            bonus += strength.ModifyDamageAdditive(target, amount, props, dealer, cardSource, cardPlay);
        if (dealer.GetPower<VigorPower>() is { } vigor)
            bonus += vigor.ModifyDamageAdditive(target, amount, props, dealer, cardSource, cardPlay);
        return bonus * (WineMultiplier - 1m);
    }
    protected override void OnUpgrade() => DynamicVars["WineMultiplier"].UpgradeValueBy(2m);
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target);
        NewsanguoSfx.Play("event:/newsanguo/sfx/thirsty_axe");
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .Targeting(play.Target).Execute(context);
    }
}
