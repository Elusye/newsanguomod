using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using newsanguo.Scripts.Characters;
namespace newsanguo.Scripts.Cards;
[RegisterCard(typeof(RetiredCardPool))]
public class ProxyStrike : NewsanguoCardTemplate
{
    public override bool CanBeGeneratedByModifiers => Pool is not RetiredCardPool;
    public override bool CanBeGeneratedInCombat => Pool is not RetiredCardPool;
    // 仅兼容旧存档，不再参与伤害计算。
    [SavedProperty] public int IncreasedDamage { get; set; }
    public override CardAssetProfile AssetProfile => new(PortraitPath: $"res://newsanguo/images/cards/{GetType().Name}.png");
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DamageVar(25m, ValueProp.Move)];
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    public ProxyStrike() : base(3, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy) { }
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        ArgumentNullException.ThrowIfNull(play.Target);
        NewsanguoSfx.Play("event:/newsanguo/sfx/proxy_strike");
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, play)
            .Targeting(play.Target).WithHitFx("vfx/vfx_attack_slash").Execute(context);
        CardModel[] pool = [ModelDb.Card<DragonOmen>(), ModelDb.Card<BowangSlopeParadox>(),
            ModelDb.Card<ShowHimOut>(), ModelDb.Card<WineIsTheOldHero>(), ModelDb.Card<CrossTheRiverToo>(),
            ModelDb.Card<ToABiggerGoblet>(), ModelDb.Card<WheresWine>(), ModelDb.Card<HumanPrinter>(), ModelDb.Card<Megalovania>()];
        var cards = CardFactory.GetDistinctForCombat(Owner, pool, 3, Owner.RunState.Rng.CombatCardGeneration).ToList();
        foreach (var card in cards)
        {
            if (IsUpgraded) CardCmd.Upgrade(card);
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
        }
    }
    protected override void OnUpgrade() => DynamicVars.Damage.UpgradeValueBy(5m);
}
