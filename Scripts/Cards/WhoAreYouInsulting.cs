using MegaCrit.Sts2.Core.Extensions;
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
public sealed class WhoAreYouInsulting : NewsanguoCardTemplate
{
    public override bool GainsBlock => true;
    private CardModel? _target;
    private bool _drawing;
    private bool _matched;
    private string? _targetTitle;
    private bool Eligible(CardModel card) => !BracketCardReference.IsBracketCard(card);
    private void Refresh()
    {
        if (_drawing || !IsMutable || !IsInCombat || Pile?.Type != PileType.Hand) return;
        var eligible = PileType.Draw.GetPile(Owner).Cards.Where(Eligible).ToList();
        if (_target is not null && eligible.Contains(_target)) return;
        _target = eligible.Count == 0 ? null : Owner.RunState.Rng.CombatCardSelection.NextItem(eligible);
    }
    private string TargetTitle => _targetTitle ?? _target?.Title ?? ModelDb.Card<SunBen>().Title;
    public override string Title
    {
        get
        {
            if (!IsMutable || !IsInCombat) return base.Title;
            var text = new LocString("cards", "NEWSANGUO_CARD_WHO_ARE_YOU_INSULTING.combatTitle");
            text.Add("TargetCard", TargetTitle);
            return text.GetFormattedText() + (IsUpgraded ? "+" : "");
        }
    }
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        description.Add("TargetCard", TargetTitle);
        description.Add("HasTarget", _target is not null);
    }
    protected override IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> AdditionalHoverTips => [
        new MegaCrit.Sts2.Core.HoverTips.HoverTip(new LocString("card_keywords", "NEWSANGUO_BRACKETS.title"), new LocString("card_keywords", "NEWSANGUO_BRACKETS.description"))];
    public override CardAssetProfile AssetProfile => new(PortraitPath: "res://newsanguo/images/cards/WhoAreYouInsulting.png");
    protected override IEnumerable<DynamicVar> CanonicalVars => [new EnergyVar(2), new BlockVar(5m, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move)];
    public WhoAreYouInsulting() : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self) { }
    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    { if (card.Owner == Owner) Refresh(); return Task.CompletedTask; }
    public override Task AfterCardEnteredCombat(CardModel card) { if (card == this) Refresh(); return Task.CompletedTask; }
    public override Task AfterCardDrawn(PlayerChoiceContext context, CardModel card, bool fromHandDraw)
    { if (_drawing && card.Owner == Owner && card.Id == (_target ?? ModelDb.Card<SunBen>()).Id) _matched = true; return Task.CompletedTask; }
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var intro = NewsanguoSfx.Play("event:/newsanguo/sfx/who_are_you_insulting_intro");
        _targetTitle = _target?.Title;
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play, fast: false);
        await NewsanguoSfx.WaitFinishedAsync(intro);
        var targetSound = BracketCardAudio.Get(_target);
        var voice = targetSound is null ? null : NewsanguoSfx.Play(targetSound);
        if (voice is null) voice = NewsanguoSfx.Play("event:/newsanguo/sfx/who_are_you_insulting_liubei");
        await NewsanguoSfx.WaitFinishedAsync(voice);
        _drawing = true; _matched = false;
        try { await CardPileCmd.Draw(context, 2m, Owner); }
        finally { _drawing = false; }
        if (_matched) await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await NewsanguoSfx.PlayAndWaitAsync(_matched
            ? "event:/newsanguo/sfx/who_are_you_insulting_yes"
            : "event:/newsanguo/sfx/who_are_you_insulting_no");
        _target = null; _targetTitle = null;
    }
    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars.Energy.UpgradeValueBy(1m);
    }
}
