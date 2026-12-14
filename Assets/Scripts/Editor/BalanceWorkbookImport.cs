using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CardGame.Core;

namespace CardGame.EditorTools
{
    internal static partial class BalanceWorkbookImport
    {
        private const int MaxStat = 1_000_000;
        private static readonly string[] CardValues = { "常见", "罕见", "稀有", "史诗" };
        private static readonly IReadOnlyDictionary<string, int> Rarities =
            CardValues.Select((name, index) => (name, index)).ToDictionary(pair => pair.name, pair => pair.index);
        private static readonly IReadOnlyDictionary<string, bool> TerrainScopes = new Dictionary<string, bool>
        {
            ["车道"] = false,
            ["排"] = true,
        };
        private static readonly IReadOnlyDictionary<string, CardType> CardTypes =
            Labels<CardType>("随从", "法术", "场地");
        private static readonly IReadOnlyDictionary<string, Kw> Keywords = Kws.All.ToDictionary(Kws.Name);
        private static readonly IReadOnlyDictionary<string, SpellKind> SpellTypes =
            Labels<SpellKind>("无", "融合催化剂", "铭刻嘲讽", "铭刻吸血", "铭刻圣盾", "铭刻风怒", "熔岩车道", "荆棘车道", "圣光后排");
        private static readonly IReadOnlyDictionary<string, Side> SidesByName = Labels<Side>("玩家", "敌方");
        private static readonly IReadOnlyDictionary<string, TerrainKind> TerrainTypes = Labels<TerrainKind>("熔岩", "荆棘", "圣光");
        private static readonly IReadOnlyDictionary<string, EventEffect> EventTypes =
            Labels<EventEffect>("无", "回血", "扣血", "升级随从", "获得随机卡", "移除随从并换卡", "扣血并升级");

        private static readonly Dictionary<string, string> MapRoles = new Dictionary<string, string>
        {
            ["战斗分支"] = "risk", ["普通战"] = "battle", ["营地"] = "camp",
            ["精英战"] = "elite", ["功能分支"] = "choice", ["宝箱"] = "chest",
        };

        public static ChapterOneMapRules ReadChapterOneMap(BalanceWorkbook book)
        {
            var settings = new Settings(book, "地图规则");
            var rules = new ChapterOneMapRules
            {
                swapBattlePercent = settings.Int("普通战互换概率", 0, 100),
                swapEventPercent = settings.Int("事件互换概率", 0, 100),
                heightVariation = settings.Int("节点上下浮动", 0, 120),
            };
            var routes = new List<ChapterOneMapRules.Route>();
            string[] fields = Enumerable.Range(2, 6).Select(i => $"第{i}层").ToArray();
            foreach (var row in book.Read("路线模板", new[] { "权重" }.Concat(fields).ToArray()))
            {
                var route = new ChapterOneMapRules.Route
                {
                    weight = row.Int("权重", 0),
                    layers = fields.Select(field => Choose(row, field, MapRoles)).ToArray(),
                };
                for (int i = 0; i < fields.Length; i++)
                    if (Array.IndexOf(route.layers, route.layers[i]) != i)
                        throw row.Error(fields[i], "节点重复，每条路线的六种节点各填一次。");
                if (!route.Valid())
                {
                    int risk = Array.IndexOf(route.layers, "risk"), camp = Array.IndexOf(route.layers, "camp");
                    int choice = Array.IndexOf(route.layers, "choice"), elite = Array.IndexOf(route.layers, "elite");
                    if (choice <= risk + 1)
                        throw row.Error(fields[choice], "功能分支要比战斗分支至少晚两层。");
                    if (camp < risk || camp < Array.IndexOf(route.layers, "battle"))
                        throw row.Error(fields[camp], "营地必须排在战斗分支和普通战之后。");
                    throw row.Error(fields[elite], "精英战应在营地之后，最晚排在第6层。");
                }
                routes.Add(route);
            }
            rules.routes = routes.ToArray();
            if (!rules.Valid()) throw new InvalidDataException("「路线模板」至少保留一条权重大于 0 的有效路线。");
            return rules;
        }

        public static GameBalance Read(BalanceWorkbook book)
        {
            PlayerConfig player = ReadPlayer(book, out int rewardChoices);
            BattleConfig battle = ReadBattle(book);
            CardConfig cards = ReadCards(book, player, battle, rewardChoices);
            EnemyConfig enemies = ReadEnemies(book, cards);
            EventConfig events = ReadEvents(book);
            return new GameBalance(player, battle, cards, enemies, events);
        }

        private static PlayerConfig ReadPlayer(BalanceWorkbook book, out int rewardChoices)
        {
            var values = new Settings(book, "玩家");
            rewardChoices = values.Int("战利品候选数", 1, 3);
            return new PlayerConfig
            {
                heroMaxHp = values.Int("英雄初始生命", 1),
                campHeal = values.Int("营地回血", 0),
                deckMax = values.Int("卡组上限", 1, 24),
                upgradeAtk = values.Int("升级增加攻击", 0),
                upgradeHp = values.Int("升级增加生命", 0),
                unlockTotal = values.Int("局外解锁数", 0),
            };
        }

        private static BattleConfig ReadBattle(BalanceWorkbook book)
        {
            var values = new Settings(book, "战斗");
            int hand = values.Int("手牌上限", 1, 24);
            int energy = values.Int("能量上限", 1);
            return new BattleConfig
            {
                handMax = hand,
                openingDraw = values.Int("起手抽牌", 1, hand),
                drawPerTurn = values.Int("每回合抽牌", 0, hand),
                energyBase = values.Int("基础能量", 0, energy),
                energyMax = energy,
                battleFuseCost = values.Int("战斗融合费用", 0, energy),
                battleFuseNeedsCatalyst = values.Bool("融合需要催化剂"),
                battleFuseInheritsKws = values.Bool("融合继承素材词条"),
                fuseKwLimit = values.Int("融合词条上限", 0, Kws.All.Length),
                terrainRounds = values.Int("地形持续回合", 1),
                suddenDeathRound = values.Int("决战期前回合数", 1),
                catalystBonus = values.Int("催化融合攻血加成", 0),
                lavaDamage = values.Int("熔岩伤害", 1),
                thornsDamage = values.Int("荆棘反伤", 1),
                holyHeal = values.Int("圣光治疗", 1),
                rebornHp = values.Int("复生血量", 1),
                battlecryDamage = values.Int("前排战吼伤害", 1),
                deathrattleDraw = values.Int("亡语抽牌", 0, hand),
            };
        }

        private static CardConfig ReadCards(BalanceWorkbook book, PlayerConfig player, BattleConfig battle, int rewardChoices)
        {
            var entries = new Dictionary<string, CardDef>(StringComparer.Ordinal);
            foreach (BalanceRow row in book.Read("卡牌", "ID", "名称", "物种", "类型", "费用", "攻击", "生命",
                         "稀有度", "词条", "法术效果", "战吼效果", "亡语效果", "解锁序号", "美术资源", "描述"))
            {
                CardType type = Choose(row, "类型", CardTypes);
                CardDef card = ReadUnit(row, type, battle.energyMax);
                card.spell = row.Get("法术效果").Length == 0 ? SpellKind.None : Choose(row, "法术效果", SpellTypes);
                bool fieldSpell = card.spell == SpellKind.LavaLane || card.spell == SpellKind.ThornsLane || card.spell == SpellKind.HolyBackrow;
                if (type == CardType.Minion ? card.spell != SpellKind.None : card.spell == SpellKind.None || fieldSpell != (type == CardType.Field))
                    throw row.Error("法术效果", "效果和卡牌类型不匹配。");

                card.battlecryKey = Ability(row, "战吼效果", "前排伤害", "dmg2front", card.kws.Contains(Kw.Battlecry));
                card.deathrattleKey = Ability(row, "亡语效果", "抽牌", "draw1", card.kws.Contains(Kw.Deathrattle));
                card.unlock = row.Int("解锁序号", 0, player.unlockTotal);
                Add(entries, card.id, card, row, "ID");
            }
            RequireAny(entries.Count, "卡牌");

            var deck = new List<string>();
            foreach (BalanceRow row in book.Read("初始卡组", "卡牌ID", "数量"))
            {
                string id = row.Required("卡牌ID");
                Reference(entries, id, row, "卡牌ID");
                int count = row.Int("数量", 1, player.deckMax);
                if (count > player.deckMax - deck.Count)
                    throw row.Error("数量", $"初始卡组总数超过玩家表里的卡组上限 {player.deckMax}。");
                deck.AddRange(Enumerable.Repeat(id, count));
            }
            RequireAny(deck.Count, "初始卡组");
            player.startingDeck = deck.ToArray();

            var rewards = new Dictionary<string, int[]>(StringComparer.Ordinal);
            foreach (BalanceRow row in book.Read("奖励权重", "来源", "常见", "罕见", "稀有", "史诗"))
            {
                string source = row.Required("来源");
                if (source != "普通战" && source != "精英战" && source != "宝箱")
                    throw row.Error("来源", "可选普通战、精英战或宝箱。");
                var weights = CardValues.Select(field => row.Int(field, 0, MaxStat)).ToArray();
                if (!entries.Values.Any(card => card.unlock == 0 && (source != "宝箱" || card.rarity > 0) && weights[card.rarity] > 0))
                    throw row.Error("来源", "该来源的权重需要覆盖至少一张初始已解锁、符合奖励条件的牌。");
                Add(rewards, source, weights, row, "来源");
            }
            return new CardConfig
            {
                entries = entries.Values.ToArray(),
                rewardWeights = Reward(rewards, "普通战"),
                eliteRewardWeights = Reward(rewards, "精英战"),
                chestRewardWeights = Reward(rewards, "宝箱"),
                rewardChoices = rewardChoices,
            };
        }

        private static EnemyConfig ReadEnemies(BalanceWorkbook book, CardConfig cards)
        {
            var playerIds = new HashSet<string>(cards.entries.Select(card => card.id), StringComparer.Ordinal);
            var enemies = new Dictionary<string, CardDef>(StringComparer.Ordinal);
            foreach (BalanceRow row in book.Read("敌人", "ID", "名称", "物种", "费用", "攻击", "生命", "稀有度", "词条", "美术资源", "描述"))
            {
                CardDef enemy = ReadUnit(row, CardType.Minion, MaxStat);
                if (playerIds.Contains(enemy.id)) throw row.Error("ID", "与「卡牌」工作表的 ID 重复。");
                if (enemy.kws.Contains(Kw.Battlecry) || enemy.kws.Contains(Kw.Deathrattle))
                    throw row.Error("词条", "当前敌方机制支持嘲讽、圣盾、吸血、复生、风怒、分叉攻击、飞行。");
                Add(enemies, enemy.id, enemy, row, "ID");
            }
            RequireAny(enemies.Count, "敌人");
            foreach (EncounterDef encounter in ChapterTwo.Current.encounters)
                foreach (Wave wave in encounter.waves)
                    foreach (WaveUnit unit in wave.units)
                        if (!enemies.ContainsKey(unit.defId))
                            throw new InvalidDataException($"「敌人」缺少封灯渡遭遇「{encounter.name}」使用的 ID「{unit.defId}」。");

            return new EnemyConfig { units = enemies.Values.ToArray(), encounters = ReadEncounters(book, enemies, MapData.Nodes, false) };
        }

        private static EncounterDef[] ReadEncounters(BalanceWorkbook book, IReadOnlyDictionary<string, CardDef> enemies,
            IEnumerable<MapNode> nodes, bool chapterTwo)
        {
            var encounters = new Dictionary<string, EncounterDef>(StringComparer.Ordinal);
            foreach (BalanceRow row in book.Read("遭遇战", "ID", "名称", "首领生命", "首领头像", "首领舞台", "精英", "融合回合"))
            {
                string id = Id(row, "ID");
                if (ChapterTwo.Contains(id) != chapterTwo)
                    throw row.Error("ID", chapterTwo ? "封灯渡的遭遇 ID 使用 c2_ 前缀。" : "带 c2_ 前缀的遭遇请写入封灯渡关卡表。");
                var entry = new EncounterDef
                {
                    id = id,
                    name = row.Required("名称"),
                    heroHp = id == ChapterTwo.Lamp ? row.Int("首领生命", 0, 0) : row.Int("首领生命", 1, MaxStat),
                    heroArt = row.Required("首领头像"),
                    bossBg = row.Bool("首领舞台"),
                    isElite = row.Bool("精英"),
                    bossFuseTurns = Turns(row),
                };
                Add(encounters, entry.id, entry, row, "ID");
            }
            foreach (MapNode node in nodes.Where(node => !string.IsNullOrEmpty(node.encId)))
                if (!encounters.ContainsKey(node.encId))
                    throw new InvalidDataException($"「遭遇战」缺少地图节点 {node.id} 使用的 ID「{node.encId}」。");

            var waves = encounters.Keys.ToDictionary(id => id, _ => new SortedDictionary<int, List<WaveUnit>>());
            foreach (BalanceRow row in book.Read("增援", "遭遇ID", "回合", "敌人ID", "车道", "排"))
            {
                string encounter = row.Required("遭遇ID");
                var turns = Reference(waves, encounter, row, "遭遇ID");
                int turn = row.Int("回合", 0, MaxStat);
                string enemy = row.Required("敌人ID");
                Reference(enemies, enemy, row, "敌人ID");
                if (!turns.TryGetValue(turn, out var units)) turns.Add(turn, units = new List<WaveUnit>());
                int lane = row.Int("车道", 1, 3) - 1;
                int rank = row.Int("排", 1, 2) - 1;
                if (units.Any(unit => unit.lane == lane && unit.row == rank))
                    throw row.Error("车道", "同一遭遇、回合和格位重复填了敌人。");
                units.Add(new WaveUnit { defId = enemy, lane = lane, row = rank });
            }

            var terrains = encounters.Keys.ToDictionary(id => id, _ => new List<PreTerrain>());
            foreach (BalanceRow row in book.Read("开场地形", "遭遇ID", "阵营", "范围", "位置", "地形"))
            {
                var fields = Reference(terrains, row.Required("遭遇ID"), row, "遭遇ID");
                var tile = new PreTerrain
                {
                    side = Choose(row, "阵营", SidesByName),
                    isRow = Choose(row, "范围", TerrainScopes),
                    kind = Choose(row, "地形", TerrainTypes),
                };
                tile.idx = row.Int("位置", 1, tile.isRow ? 2 : 3) - 1;
                if (tile.isRow != (tile.kind == TerrainKind.Holy))
                    throw row.Error("范围", "圣光作用于一排，熔岩和荆棘作用于车道。");
                if (fields.Any(field => field.side == tile.side && field.isRow == tile.isRow && field.idx == tile.idx))
                    throw row.Error("位置", "该阵营的地形位置重复。");
                fields.Add(tile);
            }
            foreach (EncounterDef encounter in encounters.Values)
            {
                encounter.waves = waves[encounter.id].Select(pair => new Wave { turn = pair.Key, units = pair.Value.ToArray() }).ToArray();
                encounter.preTerrain = terrains[encounter.id].ToArray();
            }
            return encounters.Values.ToArray();
        }

        private static EventConfig ReadEvents(BalanceWorkbook book)
        {
            var entries = new Dictionary<string, EventDef>(StringComparer.Ordinal);
            foreach (BalanceRow row in book.Read("事件", "ID", "标题", "正文", "美术资源"))
            {
                var entry = new EventDef
                {
                    id = Id(row, "ID"), title = row.Required("标题"),
                    text = row.Required("正文"), art = row.Required("美术资源"),
                };
                Add(entries, entry.id, entry, row, "ID");
            }
            RequireAny(entries.Count, "事件");

            var options = entries.Keys.ToDictionary(id => id, _ => new List<EventOption>());
            foreach (BalanceRow row in book.Read("事件选项", "事件ID", "选项文案", "结果文案", "效果", "数值", "数值2"))
            {
                var list = Reference(options, row.Required("事件ID"), row, "事件ID");
                if (list.Count == 2) throw row.Error("事件ID", "当前事件弹窗最多支持两个选项。");
                list.Add(new EventOption
                {
                    label = row.Required("选项文案"), result = row.Required("结果文案"),
                    effect = Choose(row, "效果", EventTypes),
                    value = row.Int("数值", 0, MaxStat), value2 = row.Int("数值2", 0, MaxStat),
                });
            }
            foreach (EventDef entry in entries.Values)
            {
                if (options[entry.id].Count == 0) throw new InvalidDataException($"「事件选项」缺少事件「{entry.id}」的选项。");
                entry.options = options[entry.id].ToArray();
            }
            return new EventConfig { entries = entries.Values.ToArray() };
        }

        private static CardDef ReadUnit(BalanceRow row, CardType type, int maxCost)
        {
            var keywords = row.List("词条").Select(word => Choose(row, "词条", Keywords, word)).ToArray();
            if (keywords.Distinct().Count() != keywords.Length) throw row.Error("词条", "同一个词条重复填写。");
            if (type != CardType.Minion && keywords.Length > 0) throw row.Error("词条", "只有随从可以配置词条。");
            return new CardDef
            {
                id = Id(row, "ID"), name = row.Required("名称"), species = row.Get("物种"), type = type,
                cost = row.Int("费用", 0, maxCost), atk = row.Int("攻击", 0, type == CardType.Minion ? MaxStat : 0),
                hp = row.Int("生命", type == CardType.Minion ? 1 : 0, type == CardType.Minion ? MaxStat : 0), kws = keywords,
                rarity = Choose(row, "稀有度", Rarities),
                art = row.Required("美术资源"), text = row.Get("描述"),
            };
        }

        private static int[] Turns(BalanceRow row)
        {
            var turns = new HashSet<int>();
            foreach (string item in row.List("融合回合"))
            {
                if (!int.TryParse(item, NumberStyles.None, CultureInfo.InvariantCulture, out int turn) || turn < 1 || turn > MaxStat)
                    throw row.Error("融合回合", "请填写从 1 开始的回合，用逗号分隔。");
                if (!turns.Add(turn)) throw row.Error("融合回合", "回合重复。");
            }
            return turns.OrderBy(turn => turn).ToArray();
        }

        private static string Ability(BalanceRow row, string field, string label, string key, bool hasKeyword)
        {
            string value = row.Get(field);
            if (hasKeyword && value == label) return key;
            if (!hasKeyword && value.Length == 0) return string.Empty;
            throw row.Error(field, hasKeyword ? $"该词条需要填写「{label}」。" : "请先添加相应词条，或留空。");
        }

        private static string Id(BalanceRow row, string field)
        {
            string id = row.Required(field);
            if (id == "fused" || !Regex.IsMatch(id, "^[A-Za-z][A-Za-z0-9_]*$"))
                throw row.Error(field, "ID 需以英文字母开头，只能使用字母、数字和下划线，fused 为保留值。");
            return id;
        }

        private static T Choose<T>(BalanceRow row, string field, IReadOnlyDictionary<string, T> options, string value = null)
        {
            value = value ?? row.Required(field);
            if (options.TryGetValue(value, out T match)) return match;
            throw row.Error(field, $"无法识别「{value}」。可选 {string.Join("、", options.Keys)}。");
        }

        private static IReadOnlyDictionary<string, T> Labels<T>(params string[] labels) where T : Enum =>
            labels.Select((label, index) => (label, value: (T)Enum.ToObject(typeof(T), index)))
                .ToDictionary(pair => pair.label, pair => pair.value);

        private static void Add<T>(Dictionary<string, T> entries, string id, T entry, BalanceRow row, string field)
        {
            if (entries.ContainsKey(id)) throw row.Error(field, $"「{id}」重复。");
            entries.Add(id, entry);
        }

        private static T Reference<T>(IReadOnlyDictionary<string, T> entries, string id, BalanceRow row, string field)
        {
            if (entries.TryGetValue(id, out T value)) return value;
            throw row.Error(field, $"找不到 ID「{id}」。");
        }

        private static int[] Reward(IReadOnlyDictionary<string, int[]> weights, string source) =>
            weights.TryGetValue(source, out int[] values) ? values : throw new InvalidDataException($"「奖励权重」缺少「{source}」。");

        private static void RequireAny(int count, string sheet)
        {
            if (count == 0) throw new InvalidDataException($"「{sheet}」至少需要一条数据。");
        }

        private sealed class Settings
        {
            private readonly string _sheet;
            private readonly Dictionary<string, BalanceRow> _rows = new Dictionary<string, BalanceRow>(StringComparer.Ordinal);

            public Settings(BalanceWorkbook book, string sheet)
            {
                _sheet = sheet;
                foreach (BalanceRow row in book.Read(sheet, "配置项", "数值"))
                    Add(_rows, row.Required("配置项"), row, row, "配置项");
            }

            private BalanceRow Find(string key) => _rows.TryGetValue(key, out BalanceRow row)
                ? row : throw new InvalidDataException($"「{_sheet}」缺少配置项「{key}」。");
            public int Int(string key, int min, int max = MaxStat) => Find(key).Int("数值", min, max);
            public bool Bool(string key) => Find(key).Bool("数值");
            public BalanceRow Row(string key) => Find(key);
        }
    }
}
