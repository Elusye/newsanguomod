using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using newsanguo.Scripts.Cards;
using newsanguo.Scripts.Settings;
namespace newsanguo.Scripts.Events;
[RegisterActEvent(typeof(Underdocks))]
[RegisterActEvent(typeof(Overgrowth))]
public sealed class CaoCampExpress : ModEventTemplate
{
    public override bool IsAllowed(IRunState runState) => NewsanguoEventSettings.IsEnabled(runState) &&
        runState.Act is Underdocks or Overgrowth && runState.ActFloor > runState.Map.GetRowCount() / 2;
    public override EventAssetProfile AssetProfile => new(InitialPortraitPath: "res://newsanguo/images/events/CaoCampExpress.png");
    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        new EventOption(this, Deliver, InitialOptionKey("DELIVER"), HoverTipFactory.FromCardWithCardHoverTips<YoungVenison>()),
        new EventOption(this, TakeGold, InitialOptionKey("GOLD"))
    ];
    private async Task Deliver()
    {
        var player = Owner!;
        var card = player.RunState.CreateCard<YoungVenison>(player);
        CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(card, PileType.Deck));
        SetEventFinished(PageDescription("DELIVER"));
    }
    private async Task TakeGold()
    {
        await PlayerCmd.GainGold(75, Owner!);
        SetEventFinished(PageDescription("GOLD"));
    }
}
