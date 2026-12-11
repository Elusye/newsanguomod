using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2RitsuLib.Combat.SecondaryResources;
using newsanguo.Scripts.Cards;

namespace newsanguo.Scripts.Combat;

// 仅展示现有扣除数值，不注册次级资源支付，防止重复扣除天意。
internal static class HeavensForceCardCostUi
{
    public static void Register(ModSecondaryResourceRegistry resources)
    {
        resources.RegisterCardUi("heavens_force_card_cost", parent =>
        {
            var slot = new Control { Name = "HeavensForceCardCost", Size = new Vector2(52, 52),
                MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
            var icon = new TextureRect { Name = "Icon", Texture = GD.Load<Texture2D>(
                "res://newsanguo/images/secondary_resource/HeavensForce.png"),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore };
            // 先解除纹理原始最小尺寸约束，再设置Size；否则赋值时会被64×64原图撑大。
            icon.Size = new Vector2(52, 52);
            // 克隆原版费用数字，继承其字体、描边、阴影与字号配置。
            var label = (MegaLabel)parent.GetNode<MegaLabel>("%EnergyLabel").Duplicate();
            label.Name = "Amount";
            label.UniqueNameInOwner = false;
            label.ZIndex = 0;
            label.Visible = true;
            label.Position = Vector2.Zero;
            label.Scale = Vector2.One;
            label.Rotation = 0;
            label.Size = new Vector2(52, 52);
            label.MouseFilter = Control.MouseFilterEnum.Ignore;
            label.MinFontSize = 18;
            label.MaxFontSize = 26;
            label.AddThemeFontSizeOverride("font_size", 26);
            slot.AddChild(icon);
            slot.AddChild(label);
            label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            label.GrowHorizontal = Control.GrowDirection.Both;
            label.GrowVertical = Control.GrowDirection.Both;
            return slot;
        }, ctx =>
        {
            var slot = ctx.Node;
            if (ctx.Card is not NewsanguoCardTemplate { LosesHeavensForce: true } card)
            { slot.Visible = false; return; }
            var value = card.DynamicVars.Values.FirstOrDefault(v => v.Name == "HeavensLost")
                ?? card.DynamicVars.Values.FirstOrDefault(v => v.Name == "HeavensForcePower");
            if (value is null) { slot.Visible = false; return; }
            var energyIcon = ctx.Parent.GetNodeOrNull<Control>("%EnergyIcon");
            if (energyIcon is null) { slot.Visible = false; return; }
            slot.Position = energyIcon.Position + new Vector2(-14, 40);
            slot.Visible = true;
            int amount = card.IsFreeHeavensForce ? 0 : Math.Max(0, value.IntValue);
            var label = slot.GetNode<MegaLabel>("Amount");
            label.SetTextAutoSize(amount.ToString());
            bool reduced = card.IsFreeHeavensForce || value.WasJustUpgraded;
            label.AddThemeColorOverride("font_color", reduced ? StsColors.green : StsColors.cream);
            label.AddThemeColorOverride("font_outline_color", reduced
                ? StsColors.energyGreenOutline : new Color("293B46"));
        });
    }
}
