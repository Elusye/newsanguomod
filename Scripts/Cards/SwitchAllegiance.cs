using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using newsanguo.Scripts.Characters;

namespace newsanguo.Scripts.Cards;

[RegisterCard(typeof(ShuHanCardPool))]
public class SwitchAllegiance : NewsanguoCardTemplate
{
    public SwitchAllegiance() : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self) { }
    public override CardAssetProfile AssetProfile => new(
        PortraitPath: "res://newsanguo/images/cards/SwitchAllegiance.png");
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [HoverTipFactory.FromKeyword(CardKeyword.Exhaust)];

    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        NewsanguoSfx.Play("event:/newsanguo/sfx/switch_allegiance");
        var selected = PileType.Hand.GetPile(Owner).Cards.ToList();
        int exhausted = 0;
        foreach (var card in selected)
        {
            if (card.Pile?.Type != PileType.Hand) continue;
            await CardCmd.Exhaust(context, card);
            exhausted++;
        }
        if (exhausted == 0) return;
        var pool = ModelDb.CardPool<NewsanguoCardPool>()
            .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint);
        var generated = CardFactory.GetForCombat(Owner, pool, exhausted,
            Owner.RunState.Rng.CombatCardGeneration).ToList();
        foreach (var card in generated)
        {
            if (IsUpgraded) CardCmd.Upgrade(card);
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
        }
    }
}
