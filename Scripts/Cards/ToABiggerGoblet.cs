using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using newsanguo.Scripts.Powers;
using newsanguo.Scripts.Characters;
using newsanguo.Scripts.Interop;

namespace newsanguo.Scripts.Cards;

// 注册卡牌到新三国专属卡池
[RegisterCard(typeof(RetiredCardPool))]
public class ToABiggerGoblet : NewsanguoCardTemplate
{
    public override bool CanBeGeneratedByModifiers => Pool is not RetiredCardPool;
    public override bool CanBeGeneratedInCombat => Pool is not RetiredCardPool;


    // 卡图资源
    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"res://newsanguo/images/cards/{GetType().Name}.png"
    );

    // 卡牌基础数值：换大盏层数
    protected override IEnumerable<DynamicVar> CanonicalVars => [
        new TrialPowerVar<ToABiggerGobletPower>(2m, 1m, 1m, 1m)
    ];

    // 鼠标悬停时显示酒力提示
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        ..SunqianUniverseVigorInterop.ActiveResourceHoverTips(this),
        ..SunqianUniverseVigorInterop.InteractionHoverTips(gainsResource: true)
    ];

    public ToABiggerGoblet() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        SunqianUniverseVigorInterop.AddActiveResourceName(description, this);
    }

    // 打出时的效果逻辑
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        TrialCardValues.Refresh(this);
        // 播放出牌音效
        NewsanguoSfx.Play("event:/newsanguo/sfx/to_a_bigger_goblet");

        // 获得换大盏能力
        int powerAmount = DynamicVars["ToABiggerGobletPower"].IntValue;
        await PowerCmd.Apply<ToABiggerGobletPower>(
            choiceContext,
            base.Owner.Creature,
            powerAmount,
            base.Owner.Creature,
            this,
            silent: false);
    }

    // 升级后的效果逻辑
    protected override void OnUpgrade()
    {
        // 换大盏层数从 2 提高到 3 (2+1)
        DynamicVars["ToABiggerGobletPower"].UpgradeValueBy(1);
    }
}
