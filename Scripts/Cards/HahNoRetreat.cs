using MegaCrit.Sts2.Core.CardSelection;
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
public sealed class HahNoRetreat : NewsanguoCardTemplate
{
 public HahNoRetreat() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
 public override CardAssetProfile AssetProfile => new(PortraitPath: "res://newsanguo/images/cards/HahNoRetreat.png");
 protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(2), new CardsVar(2)];
 protected override IEnumerable<IHoverTip> AdditionalHoverTips => [HoverTipFactory.ForEnergy(this), HoverTipFactory.FromKeyword(CardKeyword.Retain)];
 protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
 {
  NewsanguoSfx.Play("event:/newsanguo/sfx/hah_no_retreat");
  await PowerCmd.Apply<EnergyNextTurnPower>(context, Owner.Creature, DynamicVars.Energy.BaseValue, Owner.Creature, this);
  var selected = (await CardSelectCmd.FromHand(context, Owner, new CardSelectorPrefs(SelectionScreenPrompt, 0, DynamicVars.Cards.IntValue), null, this)).ToList();
  foreach(var card in selected) card.AddKeyword(CardKeyword.Retain);
 }
 protected override void OnUpgrade() { DynamicVars.Energy.UpgradeValueBy(1); DynamicVars.Cards.UpgradeValueBy(1); }
}
