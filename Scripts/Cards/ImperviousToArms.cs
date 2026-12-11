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
using newsanguo.Scripts.Combat;

namespace newsanguo.Scripts.Cards;

[RegisterCard(typeof(NewsanguoCardPool))]
public sealed class ImperviousToArms : NewsanguoCardTemplate
{
    public override bool LosesHeavensForce => true;
    public override bool IsHeavensCard => true;
    public override CardAssetProfile AssetProfile => new(
        PortraitPath: "res://newsanguo/images/cards/ImperviousToArms.png");
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, ..base.CanonicalKeywords];
    protected override IEnumerable<DynamicVar> CanonicalVars => [
        new HeavensForceVar(3m), new PowerVar<IntangiblePower>(1m)
    ];
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [
        HeavensForce.HoverTip(), HoverTipFactory.FromPower<IntangiblePower>()
    ];

    public ImperviousToArms() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        NewsanguoSfx.Play("event:/newsanguo/sfx/impervious_to_arms");
        await HeavensForce.Add(choiceContext, Owner, -DynamicVars["HeavensForcePower"].IntValue, this);
        await PowerCmd.Apply<IntangiblePower>(choiceContext, Owner.Creature,
            DynamicVars["IntangiblePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade() => RemoveKeyword(CardKeyword.Ethereal);
    protected override void AfterDowngraded() => AddKeyword(CardKeyword.Ethereal);
}
