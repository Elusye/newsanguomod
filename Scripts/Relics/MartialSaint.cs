using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using newsanguo.Scripts.Cards;
using newsanguo.Scripts.Enchantments;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using newsanguo.Scripts.Characters;
namespace newsanguo.Scripts.Relics;
[RegisterRelic(typeof(NewsanguoRelicPool))]
public sealed class MartialSaint : ModRelicTemplate
{
    public override RelicRarity Rarity => RelicRarity.Event;
    public override RelicAssetProfile AssetProfile => new(
        IconPath: "res://newsanguo/images/relics/MartialSaint.png",
        IconOutlinePath: "res://newsanguo/images/relics/MartialSaintOutline.png",
        BigIconPath: "res://newsanguo/images/relics/MartialSaintBig.png");
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => HoverTipFactory.FromEnchantment<MellowWine>();
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player != Owner || !player.Creature.IsAlive || player.Creature.CombatState is not { } combat) return;
        var hand = PileType.Hand.GetPile(player);
        if (hand.Cards.Count == 0) return;
        var selected = (await CardSelectCmd.FromHand(context, player,
            new CardSelectorPrefs(new LocString("relics", "NEWSANGUO_RELIC_MARTIAL_SAINT.selectionPrompt"), 0, hand.Cards.Count),
            filter: null, source: this)).ToList();
        if (selected.Count > 0) Flash();
        foreach (var card in selected)
        {
            if (card.Pile?.Type != PileType.Hand) continue;
            var strike = combat.CreateCard<Soldier>(player);
            CardCmd.Upgrade(strike);
            CardCmd.Enchant<MellowWine>(strike, 1m);
            await CardCmd.Transform(card, strike);
        }
    }
}
