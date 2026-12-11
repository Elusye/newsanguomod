using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
namespace newsanguo.Scripts.Cards;
internal static class BracketCardReference
{
    internal static bool IsBracketCard(CardModel card) => card is NoReturn or SoImpressive or WhoAreYouInsulting || card.Title.Contains('【') || card.Title.Contains('[');
    internal static IHoverTip HoverTip() => new HoverTip(new LocString("card_keywords", "NEWSANGUO_BRACKETS.title"), new LocString("card_keywords", "NEWSANGUO_BRACKETS.description"));
}
