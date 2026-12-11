using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
namespace newsanguo.Scripts.Cards;
[RegisterCard(typeof(TokenCardPool))]
public sealed class YoungVenison : NewsanguoCardTemplate
{
    public const int InitialDurability = 8;
    [SavedProperty] public int Durability { get; set; } = InitialDurability;
    public int CurrentDurability => (DeckVersion as YoungVenison)?.Durability ?? Durability;
    public override int MaxUpgradeLevel => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];
    public override CardAssetProfile AssetProfile => new(PortraitPath: "res://newsanguo/images/cards/YoungVenisonDurability8.png");
    public override string PortraitPath =>
        $"res://newsanguo/images/cards/YoungVenisonDurability{Math.Clamp(CurrentDurability, 0, InitialDurability)}.png";
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
        [new HoverTip(new LocString("static_hover_tips", "NEWSANGUO_DURABILITY.title"),
            new LocString("static_hover_tips", "NEWSANGUO_DURABILITY.description"))];
    public YoungVenison() : base(-1, CardType.Quest, CardRarity.Quest, TargetType.None) { }
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        description.Add("Durability", CurrentDurability);
    }
}
