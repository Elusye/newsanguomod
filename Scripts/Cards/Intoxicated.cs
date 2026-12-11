using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

using newsanguo.Scripts.Characters;
using newsanguo.Scripts.Powers;

namespace newsanguo.Scripts.Cards;

// 注册卡牌到新三国专属卡池
[RegisterCard(typeof(NewsanguoCardPool))]
public class Intoxicated : NewsanguoCardTemplate
{

    // 卡图资源
    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"res://newsanguo/images/cards/{GetType().Name}.png"
    );

    // 卡牌基础数值：获得 4 点酒力（升级后 7）。
    // 用 PowerVar<DrunkenMightPower>：卡面数字会把“换大盏”等酒力加成算进去，与实际结算一致。
    protected override IEnumerable<DynamicVar> CanonicalVars => [
        new TrialPowerVar<DrunkenMightPower>(4m, 3m, 3m, 2m)
    ];

    // 悬停提示：展示“酒力”说明
    protected override IEnumerable<IHoverTip> AdditionalHoverTips => [
        HoverTipFactory.FromPower<DrunkenMightPower>()
    ];

    // 上一张打出的牌是技能牌时金色高亮（提示会获得一点能量）
    protected override bool ShouldGlowGoldInternal
    {
        get
        {
            if (base.CombatState is null)
            {
                return false;
            }
            CardPlayFinishedEntry? lastPlay = CombatManager.Instance.History.CardPlaysFinished
                .LastOrDefault(entry => entry.CardPlay?.Card?.Owner == base.Owner);
            return lastPlay is not null && lastPlay.CardPlay.Card.Type == CardType.Skill;
        }
    }

    public Intoxicated() : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    // 打出时的效果逻辑
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        TrialCardValues.Refresh(this);
        NewsanguoSfx.Play("event:/newsanguo/sfx/intoxicated");

        // 播放角色施法动画
        await CreatureCmd.TriggerAnim(base.Owner.Creature, "Cast", base.Owner.Character.CastAnimDelay);

        // 本场战斗中打出的上一张牌（此牌尚未结算完成，不会把自己算进去）
        CardPlayFinishedEntry? lastPlay = CombatManager.Instance.History.CardPlaysFinished
            .LastOrDefault(entry => entry.CardPlay?.Card?.Owner == base.Owner);
        bool lastWasSkill = lastPlay is not null && lastPlay.CardPlay.Card.Type == CardType.Skill;

        // 获得酒力（基础 4，升级后 7）
        await PowerCmd.Apply<DrunkenMightPower>(
            choiceContext,
            base.Owner.Creature,
            DynamicVars["DrunkenMightPower"].IntValue,
            base.Owner.Creature,
            this,
            silent: false);

        // 若本场战斗中打出的上一张牌是技能牌，获得一点能量
        if (lastWasSkill)
        {
            await PlayerCmd.GainEnergy(1, base.Owner);
        }
    }

    // 升级后的效果逻辑
    protected override void OnUpgrade()
    {
        // 基础酒力 4 → 7
        DynamicVars["DrunkenMightPower"].UpgradeValueBy(3m);
    }
}
