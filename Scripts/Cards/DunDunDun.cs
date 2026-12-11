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
public sealed class DunDunDun : NewsanguoCardTemplate
{
 public DunDunDun() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
 public override CardAssetProfile AssetProfile => new(PortraitPath: "res://newsanguo/images/cards/DunDunDun.png");
 public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust, ..base.CanonicalKeywords];
 protected override IEnumerable<IHoverTip> AdditionalHoverTips => [HoverTipFactory.FromPower<WeakPower>(), HoverTipFactory.FromPower<VulnerablePower>()];
 protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
 {
  NewsanguoSfx.Play("event:/newsanguo/sfx/dun_dun_dun");
  for(int phase=0;phase<2;phase++) for(int i=0;i<3;i++)
  {
   if(!Owner.Creature.IsAlive || MegaCrit.Sts2.Core.Combat.CombatManager.Instance.IsOverOrEnding) return;
   var targets = CombatState!.GetOpponentsOf(Owner.Creature).Where(c=>c.IsAlive).Append(Owner.Creature).ToList();
   var target = targets[Owner.RunState.Rng.CombatCardSelection.NextInt(targets.Count)];
   if(phase==0) await PowerCmd.Apply<WeakPower>(context,target,1m,Owner.Creature,this);
   else await PowerCmd.Apply<VulnerablePower>(context,target,1m,Owner.Creature,this);
  }
 }
 protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}
