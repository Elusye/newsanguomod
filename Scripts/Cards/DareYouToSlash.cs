using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using newsanguo.Scripts.Characters;
using newsanguo.Scripts.Powers;

namespace newsanguo.Scripts.Cards;

[RegisterCard(typeof(ShuHanCardPool))]
public class DareYouToSlash : NewsanguoCardTemplate
{
    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"res://newsanguo/images/cards/{GetType().Name}.png");
    protected override IEnumerable<DynamicVar> CanonicalVars => [
        new PowerVar<TaintedPower>(2m), new TrialPowerVar<DrunkenMightPower>(8m, 3m, 6m, 2m)
    ];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [
        HoverTipFactory.FromPower<TaintedPower>(), HoverTipFactory.FromPower<DrunkenMightPower>()
    ];

    public DareYouToSlash() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        TrialCardValues.Refresh(this);
        NewsanguoSfx.Play("event:/newsanguo/sfx/dare_you_to_slash");
        await PowerCmd.Apply<TaintedPower>(choiceContext, Owner.Creature,
            DynamicVars["TaintedPower"].IntValue, Owner.Creature, this);
        await PowerCmd.Apply<DrunkenMightPower>(choiceContext, Owner.Creature,
            DynamicVars["DrunkenMightPower"].IntValue, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars["DrunkenMightPower"].UpgradeValueBy(3);
}
