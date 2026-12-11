using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using newsanguo.Scripts.Cards;
using newsanguo.Scripts.Relics;
namespace newsanguo.Scripts.Events;
[RegisterActEvent(typeof(Hive))]
public sealed class GuanYusMight : ModEventTemplate
{
    private const int GoldPerDurability = 30;
    private YoungVenison? Delivery => Owner?.Deck.Cards.OfType<YoungVenison>().FirstOrDefault(c => c.Durability > 0);
    internal static bool ShouldForce(IRunState run) => run is RunState live && run.Act is Hive &&
        !live.VisitedEventIds.Contains(MegaCrit.Sts2.Core.Models.ModelDb.Event<GuanYusMight>().Id) &&
        run.Players.Any(p => p.Deck.Cards.OfType<YoungVenison>().Any(c => c.Durability > 0));
    public override bool IsAllowed(IRunState runState) => ShouldForce(runState);
    public override EventAssetProfile AssetProfile => new(InitialPortraitPath: "res://newsanguo/images/events/GuanYusMight.png");
    protected override IEnumerable<DynamicVar> CanonicalVars => [new GoldVar(0)];
    public override void CalculateVars() => DynamicVars.Gold.BaseValue = (Delivery?.Durability ?? 0) * GoldPerDurability;
    protected override IReadOnlyList<EventOption> GenerateInitialOptions() => Delivery is null
        ? [new EventOption(this, Leave, InitialOptionKey("LEAVE"))]
        : [new EventOption(this, Learn, InitialOptionKey("LEARN"), HoverTipFactory.FromRelic<MartialSaint>()),
           new EventOption(this, Rewards, InitialOptionKey("REWARDS"))];
    private Task Leave() { SetEventFinished(PageDescription("LEAVE")); return Task.CompletedTask; }
    private async Task Learn()
    {
        if (Delivery is not { } meat) return;
        await CardPileCmd.RemoveFromDeck(meat);
        await RelicCmd.Obtain<MartialSaint>(Owner!);
        SetEventFinished(PageDescription("LEARN"));
    }
    private async Task Rewards()
    {
        if (Delivery is not { } meat) return;
        int gold = meat.Durability * GoldPerDurability;
        await CardPileCmd.RemoveFromDeck(meat);
        for (int i = 0; i < 2; i++)
            await RelicCmd.Obtain(RelicFactory.PullNextRelicForRewardFromFront(Owner!).ToMutable(), Owner!);
        await PlayerCmd.GainGold(gold, Owner!);
        SetEventFinished(PageDescription("REWARDS"));
    }
}
