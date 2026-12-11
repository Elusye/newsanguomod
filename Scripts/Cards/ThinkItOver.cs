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
[RegisterCard(typeof(NewsanguoCardPool))]
public sealed class ThinkItOver : NewsanguoCardTemplate
{
    public override CardAssetProfile AssetProfile => new(PortraitPath: "res://newsanguo/images/cards/ThinkItOver.png");
    protected override IEnumerable<DynamicVar> CanonicalVars => [new DynamicVar("Cards", 2m)];
    public ThinkItOver() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        NewsanguoSfx.Play("event:/newsanguo/sfx/think_it_over");
        var returned = (await CardSelectCmd.FromHand(context, Owner, new CardSelectorPrefs(SelectionScreenPrompt, 0, DynamicVars["Cards"].IntValue), null, this)).ToList();
        if (returned.Count == 0) return;
        await CardPileCmd.Add(returned, PileType.Draw, CardPilePosition.Random);
        var discard = PileType.Discard.GetPile(Owner);
        int count = Math.Min(returned.Count, discard.Cards.Count);
        if (count == 0) return;
        var selected = await CardSelectCmd.FromCombatPile(context, discard, Owner, new CardSelectorPrefs(new LocString("cards", "NEWSANGUO_CARD_SELECT_FROM_DISCARD"), count));
        await CardPileCmd.Add(selected, PileType.Hand);
    }
    protected override void OnUpgrade() => DynamicVars["Cards"].UpgradeValueBy(1m);
}
