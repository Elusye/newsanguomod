using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using newsanguo.Scripts.Characters;
using newsanguo.Scripts.Powers;
namespace newsanguo.Scripts.Cards;
[RegisterCard(typeof(ShuHanCardPool))]
public sealed class DrinkTillDrunk : NewsanguoCardTemplate
{
 protected override bool HasEnergyCostX => true;
 public DrinkTillDrunk() : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
 public override CardAssetProfile AssetProfile => new(PortraitPath: "res://newsanguo/images/cards/DrinkTillDrunk.png");
 protected override IEnumerable<DynamicVar> CanonicalVars => [new TrialPowerVar<DrunkenMightPower>(5m, 2m, 3m, 2m)];
 protected override IEnumerable<IHoverTip> AdditionalHoverTips => [HoverTipFactory.FromPower<DrunkenMightPower>()];
 protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
 {
  TrialCardValues.Refresh(this);
  NewsanguoSfx.Play("event:/newsanguo/sfx/drink_till_drunk");
  int count=ResolveEnergyXValue();
  for(int i=0;i<count;i++) await PowerCmd.Apply<DrunkenMightPower>(context,Owner.Creature,DynamicVars["DrunkenMightPower"].BaseValue,Owner.Creature,this);
 }
 protected override void OnUpgrade() => DynamicVars["DrunkenMightPower"].UpgradeValueBy(2m);
}
