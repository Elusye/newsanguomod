using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

using newsanguo.Scripts.Characters;

namespace newsanguo.Scripts.Cards;

// 军杖：衍生攻击牌，造成 2（3）点伤害 2 次，消耗
// 注册卡牌到衍生卡池
[RegisterCard(typeof(TokenCardPool))]
public class MilitaryCudgel : NewsanguoCardTemplate
{

    // 卡图资源
    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"res://newsanguo/images/cards/{GetType().Name}.png"
    );

    // 卡牌基础数值：每次打击伤害 2（升级 3）
    protected override IEnumerable<DynamicVar> CanonicalVars => [
        new DamageVar(2m, ValueProp.Move)
    ];

    // 卡牌自带“消耗”关键词
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public MilitaryCudgel() : base(0, CardType.Attack, CardRarity.Token, TargetType.AnyEnemy)
    {
    }

    // 打出时的效果逻辑
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target, "cardPlay.Target");

        // 播放出牌音效
        NewsanguoSfx.Play("event:/newsanguo/sfx/military_cudgel");

        // 造成 2（3）点伤害 2 次
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitCount(2)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    // 升级后的效果逻辑
    protected override void OnUpgrade()
    {
        // 每次打击伤害从 2 提高到 3
        DynamicVars.Damage.UpgradeValueBy(1m);
    }

    // 生成 1 张军杖并加入手牌（供其它卡牌调用，参考原版 Shiv.CreateInHand）
    public static Task<CardModel?> CreateInHand(Player owner, ICombatState combatState)
    {
        return CreateInPile(owner, combatState, PileType.Hand);
    }

    // 生成 1 张军杖并放入指定战斗牌堆。
    // 跨 Mod 联动请走 NewsanguoPublicApi.AddTokenToHand（那里会校验去向是否合法）。
    public static async Task<CardModel?> CreateInPile(Player owner, ICombatState combatState, PileType destination)
    {
        // 战斗已结束或正在结束时不再生成，避免收尾阶段状态错乱
        if (CombatManager.Instance.IsOverOrEnding)
        {
            return null;
        }

        CardModel cudgel = combatState.CreateCard<MilitaryCudgel>(owner);
        var result = await CardPileCmd.AddGeneratedCardsToCombat([cudgel], destination, owner);
        if (destination != PileType.Hand)
            CardCmd.PreviewCardPileAdd(result);
        return cudgel;
    }
}
