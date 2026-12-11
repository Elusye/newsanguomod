using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using newsanguo.Scripts.Characters;
namespace newsanguo.Scripts.Cards;

/// <summary>预览并打出弃牌堆最后一张原牌，结算后将其消耗。</summary>
[RegisterCard(typeof(NewsanguoCardPool))]
public class NoReturn : NewsanguoCardTemplate
{
    private CardModel? _lockedTarget;
    private bool _useFallback;
    private CardModel? DisplayTarget => _lockedTarget ?? (_useFallback ? ModelDb.Card<SunBen>() : null);
    private CardModel? _resolvingCard;
    private string? _playedTargetName;
    public override CardAssetProfile AssetProfile => new(
        PortraitPath: "res://newsanguo/images/cards/NoReturn.png");
    public NoReturn() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self) { }

    private bool IsEligible(CardModel card) => card != this && card is not SoImpressive && card.Owner == Owner &&
        card.Pile?.Type == PileType.Discard && !card.Keywords.Contains(CardKeyword.Unplayable) &&
        !TerritoryCardTemplate.HasTerritoryKeyword(card);
    private bool HasTarget => IsMutable && IsInCombat && CombatState is not null &&
        (Pile?.Type == PileType.Play && _playedTargetName is not null ||
         _useFallback || _lockedTarget is not null && IsEligible(_lockedTarget));
    private string TargetName => Pile?.Type == PileType.Play && _playedTargetName is not null
        ? _playedTargetName : DisplayTarget?.Title ?? ModelDb.Card<SunBen>().Title;
    public override string Title
    {
        get
        {
            if (!HasTarget || Pile?.Type is not (PileType.Hand or PileType.Play)) return base.Title;
            var title = new LocString("cards", "NEWSANGUO_CARD_NO_RETURN.combatTitle");
            title.Add("TargetCard", TargetName);
            return title.GetFormattedText() + (IsUpgraded ? "+" : "");
        }
    }
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        description.Add("TargetCard", HasTarget ? TargetName :
            new LocString("cards", "NEWSANGUO_CARD_NO_RETURN.anyCard").GetFormattedText());
    }
    protected override IEnumerable<IHoverTip> AdditionalHoverTips
    {
        get
        {
            yield return HoverTipFactory.FromKeyword(CardKeyword.Exhaust);
            yield return BracketCardReference.HoverTip();
            // 只读取已记录的目标，不在悬浮预览时改变战斗状态。
            if (HasTarget && Pile?.Type is PileType.Hand or PileType.Play && DisplayTarget is { } target)
                yield return HoverTipFactory.FromCard(target);
        }
    }

    private void RefreshTarget()
    {
        if (!IsMutable || !IsInCombat || CombatState is null ||
            Pile?.Type is not (PileType.Hand or PileType.Play) || CombatManager.Instance.IsOverOrEnding)
            return;
        // 从弃牌堆末尾开始，仅跳过“好厉害呀！”，避免动态名称和复制来源互相引用。
        var lastCard = PileType.Discard.GetPile(Owner).Cards.LastOrDefault(card => card is not SoImpressive);
        _useFallback = lastCard is null || BracketCardReference.IsBracketCard(lastCard);
        _lockedTarget = !_useFallback && lastCard is not null && IsEligible(lastCard) ? lastCard : null;
        if (Pile.Type == PileType.Hand)
            NCard.FindOnTable(this)?.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
    }
    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (Pile?.Type == PileType.Hand && card.Owner == Owner) RefreshTarget();
        return Task.CompletedTask;
    }
    public override Task AfterCardEnteredCombat(CardModel card)
    {
        if (card == this) RefreshTarget();
        return Task.CompletedTask;
    }
    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Card == this)
        {
            RefreshTarget();
            _playedTargetName = _useFallback || _lockedTarget is not null && IsEligible(_lockedTarget)
                ? DisplayTarget?.Title : null;
        }
        return Task.CompletedTask;
    }
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        CardModel? target = _useFallback
            ? CombatState!.CreateCard<SunBen>(Owner).CreateDupe(Owner)
            : _lockedTarget is not null && IsEligible(_lockedTarget) ? _lockedTarget : null;
        if (target is not null)
        {
            using var playback = NewsanguoSfx.CapturePlayback();
            _resolvingCard = target;
            try { await CardCmd.AutoPlay(context, target, null); }
            finally { _resolvingCard = null; }
            await playback.WaitAsync(leadSeconds: 0.5);
        }
        NewsanguoSfx.Play("event:/newsanguo/sfx/no_return");
    }
    public override CardLocation ModifyCardPlayResultLocation(CardModel card, bool isAutoPlay,
        ResourceInfo resources, CardLocation location) => card == _resolvingCard
        ? new CardLocation(Owner, PileType.Exhaust, CardPilePosition.Bottom) : location;
    protected override void OnUpgrade() => EnergyCost.UpgradeBy(-1);
}
