// 配置表：卡牌 / 敌人 / 遭遇战 / 融合规则
using System.Collections.Generic;
using System.Linq;

namespace CardGame.Core
{
    public static class DB
    {
        // ---------------- 我方卡牌（随从数值走粗档 1/2/3/5/8） ----------------
        public static readonly Dictionary<string, CardDef> Cards = new Dictionary<string, CardDef>();
        public static readonly List<string> CardOrder = new List<string>();

        // ---------------- 敌方单位 ----------------
        public static readonly Dictionary<string, CardDef> Enemies = new Dictionary<string, CardDef>();

        // 初始卡组（8 张）
        public static readonly string[] StartingDeck =
        {
            "squirrel", "squirrel", "turtle", "wolf", "crow", "beetle", "insGuard", "catalyst",
        };

        // ---------------- 遭遇战 ----------------
        public static readonly Dictionary<string, EncounterDef> Encounters =
            new Dictionary<string, EncounterDef>();

        static DB()
        {
            Add("squirrel", new CardDef
            {
                id = "squirrel", name = "松鼠斥候", species = "鼠", type = CardType.Minion, cost = 1,
                atk = 1, hp = 2, rarity = 0, art = "我方_01_松鼠斥候",
                text = "身板小巧的斥候，优质融合原料。",
            });
            Add("crow", new CardDef
            {
                id = "crow", name = "腐尸鸦", species = "鸦", type = CardType.Minion, cost = 2,
                atk = 2, hp = 1, kws = new[] { Kw.Deathrattle }, deathrattleKey = "draw1", rarity = 0,
                art = "我方_02_腐尸鸦", text = "亡语：抽 1 张牌。",
            });
            Add("turtle", new CardDef
            {
                id = "turtle", name = "石甲龟", species = "龟", type = CardType.Minion, cost = 2,
                atk = 1, hp = 5, kws = new[] { Kw.Guard }, rarity = 0, art = "我方_03_石甲龟",
                text = "沉默可靠的老伙计。",
            });
            Add("wolf", new CardDef
            {
                id = "wolf", name = "野狼", species = "狼", type = CardType.Minion, cost = 2,
                atk = 3, hp = 2, rarity = 0, art = "我方_04_野狼", text = "锋利，但也脆弱。",
            });
            Add("beetle", new CardDef
            {
                id = "beetle", name = "圣盾甲虫", species = "虫", type = CardType.Minion, cost = 2,
                atk = 2, hp = 2, kws = new[] { Kw.Shield }, rarity = 1, art = "我方_05_圣盾甲虫",
                text = "金色甲壳会挡下第一击。",
            });
            Add("falcon", new CardDef
            {
                id = "falcon", name = "疾风隼", species = "隼", type = CardType.Minion, cost = 3,
                atk = 2, hp = 3, kws = new[] { Kw.Windfury }, rarity = 2, art = "我方_06_疾风隼",
                text = "快得能在同一瞬间出手两次。",
            });
            Add("bat", new CardDef
            {
                id = "bat", name = "吸血蝠", species = "蝠", type = CardType.Minion, cost = 3,
                atk = 2, hp = 2, kws = new[] { Kw.Lifesteal }, rarity = 1, art = "我方_07_吸血蝠",
                text = "它吸到的每一滴血都归你。",
            });
            Add("bear", new CardDef
            {
                id = "bear", name = "荆棘熊", species = "熊", type = CardType.Minion, cost = 3,
                atk = 3, hp = 5, kws = new[] { Kw.Guard }, rarity = 0, art = "我方_08_荆棘熊",
                text = "背上的荆棘让它天生适合站在前面。",
            });
            Add("snake", new CardDef
            {
                id = "snake", name = "双头蛇", species = "蛇", type = CardType.Minion, cost = 5,
                atk = 3, hp = 5, kws = new[] { Kw.Fork }, rarity = 2, art = "我方_09_双头蛇",
                text = "两颗头，三条车道。",
            });
            Add("dragon", new CardDef
            {
                id = "dragon", name = "幼龙", species = "龙", type = CardType.Minion, cost = 5,
                atk = 5, hp = 5, kws = new[] { Kw.Battlecry }, battlecryKey = "dmg2front", rarity = 2,
                art = "我方_10_幼龙", text = "战吼：对正对车道的敌方前排造成 2 点伤害。",
            });
            // 服务牌
            Add("catalyst", new CardDef
            {
                id = "catalyst", name = "融合催化剂", type = CardType.Service, service = ServiceKind.Catalyst,
                cost = 1, rarity = 1, art = "服务牌_17_融合催化剂",
                text = "本场战斗下一次融合免费，且产物 +1/+1。",
            });
            Add("insGuard", new CardDef
            {
                id = "insGuard", name = "铭刻·守卫", type = CardType.Service, service = ServiceKind.InscribeGuard,
                cost = 1, rarity = 0, art = "服务牌_18_铭刻守卫",
                text = "指定我方随从获得【守卫】（本局永久）。",
            });
            Add("insLife", new CardDef
            {
                id = "insLife", name = "铭刻·吸血", type = CardType.Service, service = ServiceKind.InscribeLifesteal,
                cost = 2, rarity = 1, art = "服务牌_19_铭刻吸血",
                text = "指定我方随从获得【吸血】（本局永久）。",
            });
            Add("lavaCard", new CardDef
            {
                id = "lavaCard", name = "熔岩倾泻", type = CardType.Service, service = ServiceKind.LavaLane,
                cost = 2, rarity = 1, art = "服务牌_20_熔岩倾泻", text = "指定一条敌方车道变为【熔岩】。",
            });
            Add("holyCard", new CardDef
            {
                id = "holyCard", name = "圣光洗礼", type = CardType.Service, service = ServiceKind.HolyBackrow,
                cost = 2, rarity = 0, art = "服务牌_21_圣光洗礼", text = "我方后排变为【圣光】。",
            });

            // ---------------- 敌方单位 ----------------
            Enemies["e_goblin"] = new CardDef
            {
                id = "e_goblin", name = "哥布林杂兵", species = "哥", type = CardType.Minion, cost = 1,
                atk = 1, hp = 2, rarity = 0, art = "敌方_11_哥布林杂兵",
            };
            Enemies["e_stone"] = new CardDef
            {
                id = "e_stone", name = "石像守卫", species = "像", type = CardType.Minion, cost = 2,
                atk = 1, hp = 5, kws = new[] { Kw.Guard }, rarity = 0, art = "敌方_12_石像守卫",
            };
            Enemies["e_wolf"] = new CardDef
            {
                id = "e_wolf", name = "野狼", species = "狼", type = CardType.Minion, cost = 2,
                atk = 3, hp = 2, rarity = 0, art = "我方_04_野狼",
            };
            Enemies["e_stormwolf"] = new CardDef
            {
                id = "e_stormwolf", name = "疾风狼", species = "风", type = CardType.Minion, cost = 3,
                atk = 2, hp = 2, kws = new[] { Kw.Windfury }, rarity = 2, art = "敌方_13_疾风狼",
            };
            Enemies["e_spider"] = new CardDef
            {
                id = "e_spider", name = "毒蛛", species = "蛛", type = CardType.Minion, cost = 2,
                atk = 2, hp = 3, rarity = 0, art = "敌方_14_毒蛛",
            };
            Enemies["e_imp"] = new CardDef
            {
                id = "e_imp", name = "恶魔爪牙", species = "魔", type = CardType.Minion, cost = 2,
                atk = 2, hp = 2, rarity = 0, art = "敌方_15_恶魔爪牙",
            };
            Enemies["e_bear"] = new CardDef
            {
                id = "e_bear", name = "荆棘熊", species = "熊", type = CardType.Minion, cost = 3,
                atk = 3, hp = 5, kws = new[] { Kw.Guard }, rarity = 0, art = "我方_08_荆棘熊",
            };
            Enemies["e_bossguard"] = new CardDef
            {
                id = "e_bossguard", name = "融核石像", species = "核", type = CardType.Minion, cost = 3,
                atk = 3, hp = 5, kws = new[] { Kw.Guard, Kw.Reborn }, rarity = 2, art = "敌方_12_石像守卫",
            };

            BuildEncounters();
        }

        private static void Add(string id, CardDef def)
        {
            Cards[id] = def;
            CardOrder.Add(id);
        }

        private static Wave W(int turn, params (string defId, int lane, int row)[] units)
        {
            Wave w = new Wave { turn = turn, units = new WaveUnit[units.Length] };
            for (int i = 0; i < units.Length; i++)
            {
                w.units[i] = new WaveUnit { defId = units[i].defId, lane = units[i].lane, row = units[i].row };
            }
            return w;
        }

        // lane: 0左 1中 2右; row: 0前 1后（均为该方视角）
        private static void BuildEncounters()
        {
            Encounters["b1"] = new EncounterDef
            {
                id = "b1", name = "哥布林巡逻队", heroHp = 10, heroArt = "敌方_11_哥布林杂兵", bossBg = false,
                waves = new[]
                {
                    W(0, ("e_goblin", 1, 0)),
                    W(2, ("e_goblin", 0, 0)),
                    W(3, ("e_goblin", 2, 0)),
                },
            };
            Encounters["b2"] = new EncounterDef
            {
                id = "b2", name = "石像守卫", heroHp = 15, heroArt = "敌方_12_石像守卫", bossBg = false,
                waves = new[]
                {
                    W(0, ("e_stone", 1, 0), ("e_wolf", 0, 0)),
                    W(3, ("e_wolf", 2, 0)),
                },
            };
            Encounters["b3a"] = new EncounterDef
            {
                id = "b3a", name = "狼群", heroHp = 15, heroArt = "敌方_13_疾风狼", bossBg = false,
                waves = new[]
                {
                    W(0, ("e_wolf", 0, 0), ("e_wolf", 1, 0), ("e_wolf", 2, 0)),
                    W(4, ("e_stormwolf", 1, 1)),
                },
            };
            Encounters["b3b"] = new EncounterDef
            {
                id = "b3b", name = "毒巢", heroHp = 15, heroArt = "敌方_14_毒蛛", bossBg = false,
                preTerrain = new[] { new PreTerrain { side = Side.Player, isRow = false, idx = 1, kind = TerrainKind.Lava } },
                waves = new[]
                {
                    W(0, ("e_spider", 0, 0), ("e_spider", 2, 0)),
                    W(3, ("e_bear", 1, 0)),
                },
            };
            Encounters["boss"] = new EncounterDef
            {
                id = "boss", name = "BOSS·融合暴君", heroHp = 25, heroArt = "敌方_16_BOSS_融合暴君", bossBg = true,
                bossFuseTurns = new[] { 3, 6, 9 },
                waves = new[]
                {
                    W(0, ("e_bossguard", 1, 0), ("e_imp", 0, 0), ("e_imp", 2, 0)),
                    W(2, ("e_imp", 1, 1)),
                    W(5, ("e_imp", 0, 0)),
                    W(8, ("e_imp", 2, 0)),
                },
            };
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
                service = d.service,
                fused = false,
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

        /// <summary>融合两张卡（营地融合 / 战斗融合的卡组侧产物）。bonus: 催化剂 +1/+1</summary>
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
                artIds = new[] { a.artIds[0], b.artIds[b.artIds.Length > 1 ? 1 : 0] },
                text = "融合体：" + a.name + " × " + b.name,
                battlecryKey = string.IsNullOrEmpty(a.battlecryKey) ? b.battlecryKey : a.battlecryKey,
                deathrattleKey = string.IsNullOrEmpty(a.deathrattleKey) ? b.deathrattleKey : a.deathrattleKey,
                fused = true,
            };
        }

        public static readonly System.Random Rng = new System.Random();

        /// <summary>按稀有度加权随机抽 n 张不重复奖励</summary>
        public static List<CardDef> RollRewards(int n)
        {
            List<string> pool = CardOrder.ToList();
            List<CardDef> picks = new List<CardDef>();
            while (picks.Count < n && pool.Count > 0)
            {
                int total = 0;
                int[] ws = new int[pool.Count];
                for (int i = 0; i < pool.Count; i++)
                {
                    ws[i] = Rules.RewardWeights[Cards[pool[i]].rarity];
                    total += ws[i];
                }
                double r = Rng.NextDouble() * total;
                int idx = 0;
                for (int i = 0; i < ws.Length; i++)
                {
                    r -= ws[i];
                    if (r <= 0) { idx = i; break; }
                }
                picks.Add(Cards[pool[idx]]);
                pool.RemoveAt(idx);
            }
            return picks;
        }
    }
}
