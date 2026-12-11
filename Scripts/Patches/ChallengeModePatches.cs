using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Runs;
using newsanguo.Scripts.Cards;
using newsanguo.Scripts.Combat;
using newsanguo.Scripts.Interop;
using newsanguo.Scripts.Powers;
using newsanguo.Scripts.Settings;

namespace newsanguo.Scripts.Patches;

[HarmonyPatch(typeof(NCharacterSelectScreen), "AfterInitialized")]
public static class ChallengeSelectionPatch
{
    public static void Postfix(NCharacterSelectScreen __instance)
    {
        var panel = __instance.GetNode<Control>("%AscensionPanel");
        if (__instance.HasNode("NewsanguoSelectOptions"))
            return;

        bool chinese = LocManager.Instance.Language.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        var selector = new OptionButton
        {
            Name = "NewsanguoChallenge", ZIndex = 1,
            Visible = true
        };
        string[] labels = chinese
            ? ["天意爷的试炼：关闭", "天意爷的试炼1：酒力削减"]
            : ["Heaven's Trials: Off", "Trial 1: Reduced Wine"];
        foreach (string label in labels)
            selector.AddItem(label);

        selector.TooltipText = chinese
            ? "试炼独立生效。\n试炼1（基础/升级）：\n共饮一杯：3/4酒力\n一醉方休：每次3/5酒力\n有本事你就砍了去！：6/8酒力\n真的是要醉啦！：4/6酒力\n陶醉：3/5酒力\n帅台设宴：3/4酒力\n走，喝酒去！：2/3酒力两次，1/2层换大盏\n不缺吃穿：每回合2/3酒力\n咱家不怕酸！：失去酒力后获得1/2酒力\n换大盏：1/2层\n未列出的数值不变。"
            : "Trials are independent.\nTrial 1: Reduce Wine and Bigger Goblet amounts on specified cards only.\nDrink Till Drunk: 3/5 Wine per gain.";

        if (__instance.Lobby.NetService.Type == NetGameType.Client)
        {
            selector.Clear();
            selector.AddItem(chinese ? "天意爷的试炼：由房主选择" : "Heaven's Trials: Set by Host");
            selector.Disabled = true;
        }
        else
        {
            selector.Selected = Math.Clamp(BalanceAdjustments.SelectedChallengeLevel, 0, 1);
            selector.ItemSelected += index => BalanceAdjustments.SelectedChallengeLevel = (int)index;
        }

        var settings = new Button
        {
            Name = "NewsanguoSettings",
            Text = chinese ? "新三国设置" : "Newsanguo Settings",
            TooltipText = chinese ? "打开新三国的音效音量设置" : "Open Newsanguo's sound volume settings"
        };
        settings.Pressed += () =>
        {
            var result = NewsanguoSfxVolumeSettings.OpenVolumeSettings();
            if (!result.Success)
                GD.PushWarning($"[newsanguo] Could not open sound settings: {result.Message}");
        };

        var ascensionDescription = panel.GetNode<RichTextLabel>("HBoxContainer/AscensionDescription/Description");
        var font = ascensionDescription.GetThemeFont("normal_font");
        const int fontSize = 22;
        selector.AddThemeFontOverride("font", font);
        selector.AddThemeFontSizeOverride("font_size", fontSize);
        var popup = selector.GetPopup();
        popup.AddThemeFontOverride("font", font);
        popup.AddThemeFontSizeOverride("font_size", fontSize);
        settings.AddThemeFontOverride("font", font);
        settings.AddThemeFontSizeOverride("font_size", fontSize);

        var options = new HBoxContainer { Name = "NewsanguoSelectOptions", ZIndex = 1 };
        options.AddThemeConstantOverride("separation", 10);
        options.AddChild(selector);
        options.AddChild(settings);
        __instance.AddChild(options);
        void Reposition()
        {
            if (!GodotObject.IsInstanceValid(options))
                return;

            var rect = panel.GetGlobalRect();
            options.GlobalPosition = new Vector2(
                rect.Position.X + (rect.Size.X - options.Size.X) / 2,
                rect.Position.Y - options.Size.Y - 8);
        }

        panel.ItemRectChanged += Reposition;
        options.Resized += Reposition;
        Callable.From(Reposition).CallDeferred();
    }
}
