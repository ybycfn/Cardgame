using System;
using System.Collections.Generic;

namespace CardGame.Core
{
    public enum ChapterEvent { None, Cradle, Altar, Echo }

    public static class ChapterEvents
    {
        // 第一版临时消耗与回报。
        public const int TwinsCost = 4, FireCost = 6, Gold = 20, Warmth = 3, WatchmanDamage = 3;
        public const string Sister = "falcon", Brother = "beetle", Companion = "dragon";
        public const string Inscription = "insShield", Catalyst = "catalyst", Hearth = "holyCard", Relic = "lavaCard";
        public const string Elite = "elite";

        public static string Label(ChapterEvent story) => story switch
        {
            ChapterEvent.Cradle => "事件·摇篮",
            ChapterEvent.Altar => "事件·饥饿的献火台",
            ChapterEvent.Echo => "事件·不眠者的回声",
            _ => "事件"
        };

        // 旧地图快照没有 story 字段，按原来的两个位置补齐。
        public static ChapterEvent StoryOf(MapNode node) =>
            node.story == ChapterEvent.None ? MapData.NodeBy(node.id).story : node.story;

        public static bool TryResolve(Run run, ChapterEvent story, out string message,
            string card = null, string second = null, int cost = 0, CardInst sacrifice = null)
        {
            run.usedEvents ??= new List<string>();
            if (run.usedEvents.Contains(story.ToString()))
            {
                message = "本次事件已经结算。";
                return false;
            }
            if (sacrifice != null && (!sacrifice.IsMinion || !run.deck.Contains(sacrifice)))
            {
                message = "这只余灵已不在卡组中。";
                return false;
            }
            if (cost > 0 && run.heroHp <= cost)
            {
                message = $"需要 {cost} 点心火，且至少要保留 1 点。";
                return false;
            }

            var rewards = new List<string>();
            if (card != null) rewards.Add(card);
            if (second != null) rewards.Add(second);
            if (rewards.Exists(id => !DB.Cards.ContainsKey(id)))
            {
                message = "奖励牌配置缺失。";
                return false;
            }
            if (run.deck.Count - (sacrifice == null ? 0 : 1) + rewards.Count > Rules.DeckMax)
            {
                message = $"卡组位置不足，最多可携带 {Rules.DeckMax} 张牌。";
                return false;
            }

            // 全部检查通过后才扣费；卡组已满时可一换一。
            var lines = new List<string>();
            if (sacrifice != null)
            {
                run.RemoveCard(sacrifice.iid);
                lines.Add($"献出「{sacrifice.name}」");
            }
            if (cost > 0)
            {
                run.heroHp -= cost;
                lines.Add($"消耗 {cost} 点心火");
            }
            foreach (string id in rewards)
            {
                run.AddCard(id);
                lines.Add($"获得「{DB.Cards[id].name}」");
            }
            if (story == ChapterEvent.Echo && card == Hearth)
            {
                run.warmth += Warmth;
                run.watchmanOpeningDamage = WatchmanDamage;
                lines.Add($"余温 +{Warmth}，下一场守夜人开局失去 {WatchmanDamage} 点心火");
            }
            if (story == ChapterEvent.Echo && card == Relic)
            {
                run.gold += Gold;
                lines.Add($"金币 +{Gold}");
            }
            run.usedEvents.Add(story.ToString());
            message = string.Join("，", lines);
            return true;
        }
    }
}
