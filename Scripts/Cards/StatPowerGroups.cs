using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models.Powers;
using newsanguo.Scripts.Powers;
namespace newsanguo.Scripts.Cards;
internal static class StatPowerGroups
{
    internal static decimal Strength(Creature owner) => owner.GetPowerAmount<StrengthPower>() + owner.GetPowerAmount<DrunkenMightPower>() + owner.GetPowerAmount<VigorPower>();
    internal static decimal Dexterity(Creature owner) => owner.GetPowerAmount<DexterityPower>() + owner.GetPowerAmount<FineArmorPower>() + owner.GetPowerAmount<StretchPower>();
    internal static IHoverTip StrengthTip() => new HoverTip(new LocString("card_keywords", "NEWSANGUO_STRENGTH_GROUP.title"), new LocString("card_keywords", "NEWSANGUO_STRENGTH_GROUP.description"));
    internal static IHoverTip DexterityTip() => new HoverTip(new LocString("card_keywords", "NEWSANGUO_DEXTERITY_GROUP.title"), new LocString("card_keywords", "NEWSANGUO_DEXTERITY_GROUP.description"));
}
