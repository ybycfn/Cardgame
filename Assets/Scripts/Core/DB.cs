// 内容查询、卡牌实例以及融合和奖励逻辑。
using System.Collections.Generic;
using System.Linq;

namespace CardGame.Core
{
    public static class DB
    {
        public static IReadOnlyDictionary<string, CardDef> Cards => GameBalance.Current.CardsById;
        public static IReadOnlyList<string> CardOrder => GameBalance.Current.CardOrder;
        public static IReadOnlyDictionary<string, CardDef> Enemies => GameBalance.Current.EnemiesById;
        public static IReadOnlyDictionary<string, EncounterDef> Encounters => GameBalance.Current.EncountersById;
        public static IReadOnlyList<EventDef> Events => GameBalance.Current.Events.entries;
        public static string[] StartingDeck => GameBalance.Current.Player.startingDeck;

        public static EventDef RandomEvent(System.Random rng, List<string> exclude)
        {
            List<EventDef> pool = new List<EventDef>();
            foreach (EventDef e in Events) if (exclude == null || !exclude.Contains(e.id)) pool.Add(e);
            if (pool.Count == 0) pool = new List<EventDef>(Events);
            return pool[rng.Next(pool.Count)];
        }

        public static CardDef AnyDef(string id)
        {
            if (Cards.TryGetValue(id, out CardDef c)) return c;
            if (Enemies.TryGetValue(id, out CardDef e)) return e;
            return null;
        }

        // ---------------- 卡牌实例工厂与融合规则 ----------------
        private static int _iid = 1;

        public static int NextIid() { return _iid++; }

        public static void BumpIid(int atLeast)
        {
            if (atLeast >= _iid) _iid = atLeast + 1;
        }

        public static CardInst MakeInst(string defId)
        {
            CardDef d = AnyDef(defId);
            if (d == null) return null;
            return new CardInst
            {
                iid = NextIid(),
                defId = d.id,
                type = d.type,
                name = d.name,
                species = string.IsNullOrEmpty(d.species) ? d.name.Substring(0, 1) : d.species,
                cost = d.cost,
                atk = d.atk,
                hp = d.hp,
                kws = (d.kws ?? new Kw[0]).ToArray(),
                rarity = d.rarity,
                artIds = new[] { d.art },
                text = d.text ?? string.Empty,
                battlecryKey = d.battlecryKey,
                deathrattleKey = d.deathrattleKey,
                spell = d.spell,
                fused = false,
                level = 0,
            };
        }

        // 词条并集，超上限按优先级保留
        public static Kw[] MergeKws(IEnumerable<Kw> a, IEnumerable<Kw> b)
        {
            List<Kw> set = new List<Kw>();
            foreach (Kw k in a) if (!set.Contains(k)) set.Add(k);
            foreach (Kw k in b) if (!set.Contains(k)) set.Add(k);
            return set.OrderByDescending(k => Kws.Priority(k)).Take(Rules.FuseKwLimit).ToArray();
        }

        public static string FuseName(string spA, string spB)
        {
            string s = spA + spB;
            if (s.Length > 3) s = s.Substring(0, 3);
            return s;
        }

        /// <summary>全局融合（营地 / 祭坛）：数值相加、继承词条、卡组净 -1。bonus: 催化剂 +1/+1</summary>
        public static CardInst FuseCards(CardInst a, CardInst b, int bonus)
        {
            Kw[] kws = MergeKws(a.kws, b.kws);
            string name = FuseName(a.species, b.species);
            return new CardInst
            {
                iid = NextIid(),
                defId = "fused",
                type = CardType.Minion,
                name = name,
                species = name,
                cost = System.Math.Min(Rules.EnergyMax, System.Math.Max(a.cost, b.cost) + 1),
                atk = a.atk + b.atk + bonus,
                hp = a.hp + b.hp + bonus,
                kws = kws,
                rarity = System.Math.Max(a.rarity, b.rarity),
                artIds = new[] { a.artIds[0], b.artIds[0] },
                text = "融合体：" + a.name + " × " + b.name,
                battlecryKey = string.IsNullOrEmpty(a.battlecryKey) ? b.battlecryKey : a.battlecryKey,
                deathrattleKey = string.IsNullOrEmpty(a.deathrattleKey) ? b.deathrattleKey : a.deathrattleKey,
                fused = true,
                level = System.Math.Max(a.level, b.level),
            };
        }

        public static readonly System.Random Rng = new System.Random();

        /// <summary>奖励池：已解锁的卡（排除解锁位高于进度的卡）</summary>
        public static List<string> RewardPool(int unlocks)
        {
            List<string> pool = new List<string>();
            foreach (string id in CardOrder)
            {
                if (Cards[id].unlock <= unlocks) pool.Add(id);
            }
            return pool;
        }

        /// <summary>按稀有度加权随机抽 n 张不重复奖励</summary>
        public static List<CardDef> RollRewards(int n)
        {
            return RollRewards(n, Rules.RewardWeights, -1);
        }

        /// <summary>按指定权重抽 n 张；minRarity >= 0 时只抽该稀有度及以上。</summary>
        public static List<CardDef> RollRewards(int n, int[] weights, int minRarity)
        {
            List<string> pool = RewardPool(Meta.Unlocks);
            List<CardDef> picks = new List<CardDef>();
            while (picks.Count < n && pool.Count > 0)
            {
                long total = 0;
                int[] ws = new int[pool.Count];
                for (int i = 0; i < pool.Count; i++)
                {
                    CardDef d = Cards[pool[i]];
                    ws[i] = d.rarity < minRarity ? 0 : weights[System.Math.Min(d.rarity, weights.Length - 1)];
                    total += ws[i];
                }
                if (total <= 0) break;
                double r = Rng.NextDouble() * total;
                int idx = 0;
                for (int i = 0; i < ws.Length; i++)
                {
                    r -= ws[i];
                    if (r < 0) { idx = i; break; }
                }
                picks.Add(Cards[pool[idx]]);
                pool.RemoveAt(idx);
            }
            return picks;
        }

        /// <summary>宝箱：直接给 1 张稀有度 ≥ 罕见的卡</summary>
        public static CardDef RollChestCard()
        {
            List<CardDef> picks = RollRewards(1, GameBalance.Current.Cards.chestRewardWeights, 1);
            return picks.Count > 0 ? picks[0] : null;
        }
    }
}
