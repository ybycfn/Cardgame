// 节点内容逻辑：事件 / 宝箱 / 祭坛 / 奖励池。
// 纯逻辑层，UI 只负责展示与点击。
using System.Collections.Generic;

namespace CardGame.Core
{
    public static class Content
    {
        // ---------------- 事件 ----------------

        /// <summary>抽一个本局还没出现过的事件</summary>
        public static EventDef PickEvent(Run run)
        {
            return DB.RandomEvent(DB.Rng, run.usedEvents);
        }

        /// <summary>
        /// 执行事件选项，返回结果文案。
        /// 说明：原型阶段「升级 N 张牌」「移除一张牌」不弹二次选择框，
        /// 自动作用于当前最弱 / 最低等级的牌，保证流程不被打断。
        /// </summary>
        public static string ApplyEvent(Run run, EventDef def, int optionIndex)
        {
            if (def == null || def.options == null || optionIndex < 0 || optionIndex >= def.options.Length)
                return string.Empty;
            if (run.usedEvents != null && !run.usedEvents.Contains(def.id)) run.usedEvents.Add(def.id);

            EventOption opt = def.options[optionIndex];
            List<string> extra = new List<string>();

            switch (opt.effect)
            {
                case EventEffect.HealHero:
                    run.heroHp = System.Math.Min(run.heroMax, run.heroHp + opt.value);
                    break;

                case EventEffect.LoseHeroHp:
                    // 事件不会直接致死，至少留 1 点血
                    run.heroHp = System.Math.Max(1, run.heroHp - opt.value);
                    break;

                case EventEffect.LoseHpUpgrade:
                {
                    run.heroHp = System.Math.Max(1, run.heroHp - opt.value);
                    List<CardInst> picked = WeakestMinions(run, opt.value2);
                    foreach (CardInst c in picked)
                    {
                        run.UpgradeCard(c.iid);
                        extra.Add(c.name);
                    }
                    break;
                }

                case EventEffect.UpgradeN:
                {
                    List<CardInst> picked = WeakestMinions(run, opt.value);
                    foreach (CardInst c in picked)
                    {
                        run.UpgradeCard(c.iid);
                        extra.Add(c.name);
                    }
                    break;
                }

                case EventEffect.GainRandomCard:
                {
                    List<CardDef> cards = DB.RollRewards(opt.value);
                    foreach (CardDef d in cards)
                    {
                        if (run.AddCard(d.id)) extra.Add(d.name);
                    }
                    break;
                }

                case EventEffect.RemoveCard:
                {
                    CardInst victim = WeakestMinions(run, 1).Count > 0 ? WeakestMinions(run, 1)[0] : null;
                    if (victim != null)
                    {
                        run.RemoveCard(victim.iid);
                        extra.Add("失去「" + victim.name + "」");
                    }
                    List<CardDef> cards = DB.RollRewards(1);
                    foreach (CardDef d in cards)
                    {
                        if (run.AddCard(d.id)) extra.Add("获得「" + d.name + "」");
                    }
                    break;
                }
            }

            string result = opt.Format(opt.result);
            if (extra.Count > 0) result += "\n（" + string.Join("；", extra.ToArray()) + "）";
            return result;
        }

        /// <summary>取最弱的 n 个随从（按 攻+血 升序）</summary>
        public static List<CardInst> WeakestMinions(Run run, int n)
        {
            List<CardInst> list = run.UpgradableMinions();
            list.Sort((a, b) => (a.atk + a.hp).CompareTo(b.atk + b.hp));
            if (list.Count > n) list.RemoveRange(n, list.Count - n);
            return list;
        }

        // ---------------- 宝箱 ----------------

        /// <summary>宝箱：直接给 1 张高品质新牌（稀有度 ≥ 罕见）。卡组满则返回 null。</summary>
        public static CardDef OpenChest(Run run)
        {
            CardDef d = DB.RollChestCard();
            if (d == null) return null;
            if (!run.AddCard(d.id)) return null;
            return d;
        }

        // ---------------- 奖励池 ----------------

        public static List<CardDef> NormalRewards() { return DB.RollRewards(Rules.RewardChoices); }

        public static List<CardDef> EliteRewards() { return DB.RollRewards(Rules.RewardChoices, Rules.EliteRewardWeights, -1); }

        // ---------------- 祭坛 ----------------

        /// <summary>祭坛：强制免费全局融合（数值 + 词条永久继承，卡组净 -1）</summary>
        public static CardInst AltarFuse(Run run, int iidA, int iidB)
        {
            return run.AltarFuse(iidA, iidB);
        }
    }
}
