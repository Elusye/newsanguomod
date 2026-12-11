using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Localization;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using newsanguo.Scripts.Characters;
using newsanguo.Scripts.Powers;

namespace newsanguo.Scripts.Cards;
[RegisterCard(typeof(ShuHanCardPool))]
public sealed class FineSpirit : NewsanguoCardTemplate
{
    public override CardAssetProfile AssetProfile => new(PortraitPath: "res://newsanguo/images/cards/FineSpirit.png");
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Strength", 4m)];
    public FineSpirit() : base(0, CardType.Skill, CardRarity.Common, TargetType.Self) { }
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        NewsanguoSfx.Play("event:/newsanguo/sfx/fine_spirit");
        await PowerCmd.Apply<NearAndFarStrengthPower>(context, Owner.Creature, DynamicVars["Strength"].IntValue, Owner.Creature, this);
        await PowerCmd.Apply<FineSpiritPower>(context, Owner.Creature, 1m, Owner.Creature, this);
    }
    protected override void OnUpgrade() => DynamicVars["Strength"].UpgradeValueBy(2m);
}
