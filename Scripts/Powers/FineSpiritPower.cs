using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
namespace newsanguo.Scripts.Powers;
[RegisterPower]
public sealed class FineSpiritPower : ModPowerTemplate
{
    private int _earned;
    private bool _counting = true;
    private readonly Dictionary<CardPlay, int> _stacksBeforePlay = new();
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldReceiveCombatHooks => true;
    public override PowerAssetProfile AssetProfile => new(IconPath: "res://newsanguo/images/powers/FineSpiritPower.png", BigIconPath: "res://newsanguo/images/powers/FineSpiritPowerBig.png");
    public override Task BeforeCardPlayed(CardPlay play)
    { if (_counting && play.Player.Creature == Owner) _stacksBeforePlay[play] = Amount; return Task.CompletedTask; }
    public override Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    { if (_counting && play.Player.Creature == Owner && _stacksBeforePlay.Remove(play, out int stacks)) _earned += stacks; return Task.CompletedTask; }
    public override Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    { if (side == Owner.Side) _counting = false; return Task.CompletedTask; }
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player.Creature != Owner) return;
        int amount = _earned;
        await PowerCmd.Remove(this);
        if (amount > 0 && Owner.IsAlive) await PowerCmd.Apply<NearAndFarStrengthPower>(context, Owner, amount, Owner, null);
    }
}
