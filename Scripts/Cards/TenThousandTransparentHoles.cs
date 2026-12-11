using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

using newsanguo.Scripts.Characters;

namespace newsanguo.Scripts.Cards;

// 注册卡牌到新三国专属卡池
[RegisterCard(typeof(ShuHanCardPool))]
public class TenThousandTransparentHoles : NewsanguoCardTemplate
{

    // X 费卡（同原版旋风斩/天际钻头）：打出时自动花费全部剩余能量
    protected override bool HasEnergyCostX => true;

    // 卡图资源
    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"res://newsanguo/images/cards/{GetType().Name}.png"
    );

    // 每段造成 2 点伤害，基础攻击 4X 次，升级后 5X 次。
    protected override IEnumerable<DynamicVar> CanonicalVars => [
        new DamageVar(2m, ValueProp.Move),
        new DynamicVar("HitsPerEnergy", 4m),
        new TotalDamagePreviewVar()
    ];

    // 自带“消耗”关键词（合并 base 以保留模板附加的模组关键词）
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust, .. base.CanonicalKeywords];

    public TenThousandTransparentHoles() : base(0, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override void OnUpgrade() => DynamicVars["HitsPerEnergy"].UpgradeValueBy(1m);

    // 打出时的效果逻辑
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, "cardPlay.Target");

        // 播放出牌音效
        NewsanguoSfx.Play("event:/newsanguo/sfx/ten_thousand_transparent_holes");

        // X 由游戏的 X 费结算提供。
        int x = ResolveEnergyXValue();
        int hits = x * DynamicVars["HitsPerEnergy"].IntValue;
        if (hits <= 0)
        {
            return;
        }

        // 每段播放原版“穿刺”的金色刺击。
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitCount(hits)
            .WithHitVfxNode((Creature t) => NStabVfx.Create(t, facingEnemies: true, VfxColor.Gold))
            .Execute(choiceContext);
    }
}

// Estimate raw attack damage using the same per-hit preview shown on the card.
internal sealed class TotalDamagePreviewVar : DynamicVar
{
    public TotalDamagePreviewVar() : base("TotalDamage", 0m) { }

    public override void UpdateCardPreview(MegaCrit.Sts2.Core.Models.CardModel card,
        CardPreviewMode previewMode, Creature? target, bool runGlobalHooks)
    {
        base.UpdateCardPreview(card, previewMode, target, runGlobalHooks);
        if (!card.IsInCombat || card.Owner?.PlayerCombatState is not { } state)
        {
            PreviewValue = 0m;
            return;
        }
        int x = MegaCrit.Sts2.Core.Hooks.Hook.ModifyXValue(card.CombatState, card, state.Energy);
        card.DynamicVars.Damage.UpdateCardPreview(card, previewMode, target, runGlobalHooks);
        PreviewValue = Math.Max(0m, card.DynamicVars.Damage.PreviewValue)
            * Math.Max(0, x) * card.DynamicVars["HitsPerEnergy"].IntValue;
    }
}
