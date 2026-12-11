using MegaCrit.Sts2.Core.Saves.Runs;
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
public sealed class SleepingDragonZhuge : NewsanguoCardTemplate
{
 public override bool IsTigerDragonCard => true;
 private int _timesPlayed;
 [SavedProperty] public int TimesPlayed
 {
  get=>_timesPlayed;
  set { AssertMutable(); _timesPlayed=Math.Max(0,value); DynamicVars["DragonOmenPower"].BaseValue=Math.Max(0,16+8*CurrentUpgradeLevel-4*_timesPlayed); }
 }
 public SleepingDragonZhuge() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy) { }
 public override CardAssetProfile AssetProfile => new(PortraitPath: "res://newsanguo/images/cards/SleepingDragonZhuge.png");
 internal string PlaySoundPath => TimesPlayed >= 3 ? "event:/newsanguo/sfx/baby_dragon_strategist" : "event:/newsanguo/sfx/sleeping_dragon_zhuge";
 public override string PortraitPath => TimesPlayed>=3 ? "res://newsanguo/images/cards/BabyDragonStrategist.png" : base.PortraitPath;
 public override string Title => TimesPlayed>=3 ? new MegaCrit.Sts2.Core.Localization.LocString("cards","NEWSANGUO_CARD_SLEEPING_DRAGON_ZHUGE.transformedTitle").GetFormattedText()+(IsUpgraded?"+":"") : base.Title;
 protected override IEnumerable<DynamicVar> CanonicalVars => [new PowerVar<DragonOmenPower>(16m)];
 protected override IEnumerable<IHoverTip> AdditionalHoverTips => [HoverTipFactory.FromPower<DragonOmenPower>()];
 protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
 {
  ArgumentNullException.ThrowIfNull(play.Target);
  NewsanguoSfx.Play(PlaySoundPath);
  await PowerCmd.Apply<DragonOmenPower>(context,play.Target,DynamicVars["DragonOmenPower"].BaseValue,Owner.Creature,this);
  TimesPlayed++;
 }
 protected override void OnUpgrade()
 {
  var value = DynamicVars["DragonOmenPower"];
  value.UpgradeValueBy(Math.Max(0,16+8*CurrentUpgradeLevel-4*TimesPlayed)-value.BaseValue);
 }
 protected override void AfterDowngraded() => DynamicVars["DragonOmenPower"].BaseValue=Math.Max(0,16+8*CurrentUpgradeLevel-4*TimesPlayed);
}
