// 核心类型定义 —— 纯逻辑层，不依赖引擎
using System.Collections.Generic;

namespace CardGame.Core
{
    /// <summary>词条（Keyword）</summary>
    public enum Kw
    {
        Taunt,        // 嘲讽：该车道及相邻暴露车道的攻击优先命中它
        Battlecry,    // 战吼：召唤时触发
        Deathrattle,  // 亡语：死亡时触发
        Shield,       // 圣盾：免疫下一次伤害
        Lifesteal,    // 吸血：造成伤害为英雄回血
        Reborn,       // 复生：首次死亡后以 1 血复活
        Windfury,     // 风怒：每回合攻击两次（破阵）
        Fork,         // 分叉攻击：同时命中左右相邻车道（破阵）
        Flying,       // 飞行：越前排直击后排，无后排则直击英雄（破阵）
    }

    public static class Kws
    {
        public static readonly Kw[] All =
        {
            Kw.Taunt, Kw.Battlecry, Kw.Deathrattle, Kw.Shield,
            Kw.Lifesteal, Kw.Reborn, Kw.Windfury, Kw.Fork, Kw.Flying,
        };

        public static string Name(Kw k)
        {
            switch (k)
            {
                case Kw.Taunt: return "嘲讽";
                case Kw.Battlecry: return "战吼";
                case Kw.Deathrattle: return "亡语";
                case Kw.Shield: return "圣盾";
                case Kw.Lifesteal: return "吸血";
                case Kw.Reborn: return "复生";
                case Kw.Windfury: return "风怒";
                case Kw.Fork: return "分叉攻击";
                case Kw.Flying: return "飞行";
            }
            return k.ToString();
        }

        public static string Desc(Kw k)
        {
            switch (k)
            {
                case Kw.Taunt: return "本车道及相邻暴露车道的攻击优先命中它";
                case Kw.Battlecry: return "召唤时触发一次性效果";
                case Kw.Deathrattle: return "死亡时触发效果";
                case Kw.Shield: return "免疫下一次受到的伤害";
                case Kw.Lifesteal: return "造成伤害时为我方英雄回等量血";
                case Kw.Reborn: return $"首次死亡后以最多 {Rules.RebornHp} 点血量复活";
                case Kw.Windfury: return "每回合攻击两次 ★破阵";
                case Kw.Fork: return "同时攻击正对与左右相邻车道 ★破阵";
                case Kw.Flying: return "无视敌方前排，直击后排；无后排则直击英雄 ★破阵";
            }
            return string.Empty;
        }

        /// <summary>是否属于「破阵」词条（可越前排打到后排 / 英雄）。</summary>
        public static bool IsBreakthrough(Kw k)
        {
            return k == Kw.Windfury || k == Kw.Fork || k == Kw.Flying;
        }

        // 词条保留优先级（融合超上限时按此从高到低保留）
        public static int Priority(Kw k)
        {
            switch (k)
            {
                case Kw.Fork: return 5;
                case Kw.Windfury: return 5;
                case Kw.Flying: return 5;
                case Kw.Reborn: return 4;
                case Kw.Shield: return 3;
                case Kw.Lifesteal: return 3;
                case Kw.Taunt: return 2;
                case Kw.Battlecry: return 1;
                case Kw.Deathrattle: return 1;
            }
            return 0;
        }
    }

    /// <summary>法术牌的指向方式</summary>
    public enum TargetMode { None, OwnUnit, EnemyLane, OwnLane }

    public enum SpellKind
    {
        None,
        Catalyst,          // 本场战斗融合免费且产物 +1/+1
        InscribeTaunt,     // 指定我方随从获得嘲讽
        InscribeLifesteal, // 指定我方随从获得吸血
        InscribeShield,    // 指定我方随从获得圣盾
        InscribeWindfury,  // 指定我方随从获得风怒
        LavaLane,          // 指定一条敌方车道变为熔岩
        ThornsLane,        // 指定一条我方车道变为荆棘
        HolyBackrow,       // 我方后排变为圣光
    }

    public static class Spells
    {
        public static TargetMode TargetOf(SpellKind s)
        {
            switch (s)
            {
                case SpellKind.InscribeTaunt:
                case SpellKind.InscribeLifesteal:
                case SpellKind.InscribeShield:
                case SpellKind.InscribeWindfury:
                    return TargetMode.OwnUnit;
                case SpellKind.LavaLane: return TargetMode.EnemyLane;
                case SpellKind.ThornsLane: return TargetMode.OwnLane;
            }
            return TargetMode.None;
        }

        /// <summary>铭刻类法术对应的词条</summary>
        public static bool TryKw(SpellKind s, out Kw kw)
        {
            switch (s)
            {
                case SpellKind.InscribeTaunt: kw = Kw.Taunt; return true;
                case SpellKind.InscribeLifesteal: kw = Kw.Lifesteal; return true;
                case SpellKind.InscribeShield: kw = Kw.Shield; return true;
                case SpellKind.InscribeWindfury: kw = Kw.Windfury; return true;
            }
            kw = Kw.Taunt; return false;
        }
    }

    /// <summary>随从牌 / 法术牌 / 场地牌</summary>
    public enum CardType { Minion, Spell, Field }

    /// <summary>卡牌定义（配置表条目）</summary>
    [System.Serializable]
    public class CardDef
    {
        public string id;
        public string name;
        public string species;      // 物种字，用于融合命名（如 狼+龟=狼龟）
        public CardType type;
        public int cost;
        public int atk;
        public int hp;
        public Kw[] kws = new Kw[0];
        public int rarity;          // 0 常见 1 罕见 2 稀有 3 史诗
        public string art;          // 美术资源名（见 ArtIds）
        public string text = string.Empty;
        public string battlecryKey;
        public string deathrattleKey;
        public SpellKind spell = SpellKind.None;
        public int unlock;          // 0 = 默认可用；n > 0 = 需局外解锁第 n 个
    }

    /// <summary>卡牌实例：运行期一张具体的卡（可被铭刻 / 升级 / 融合改写）</summary>
    [System.Serializable]
    public class CardInst
    {
        public int iid;
        public string defId;
        public CardType type;
        public string name;
        public string species;
        public int cost;
        public int atk;
        public int hp;
        public Kw[] kws = new Kw[0];
        public int rarity;
        public string[] artIds = new string[0];   // 1 张为普通卡；2 张为融合卡（拼接展示）
        public string text = string.Empty;
        public string battlecryKey;
        public string deathrattleKey;
        public SpellKind spell = SpellKind.None;
        public bool fused;                        // 是否为融合产物（不能再作为融合素材）
        public int level;                         // 升级层数（每层 +1/+1，可叠加）

        public bool IsMinion { get { return type == CardType.Minion; } }
        public bool CanBeMaterial { get { return type == CardType.Minion; } }
    }

    public enum Side { Player = 0, Enemy = 1 }

    public static class Sides
    {
        public static Side Other(this Side s) { return s == Side.Player ? Side.Enemy : Side.Player; }
    }

    public class Unit
    {
        public int uid;
        public Side side;
        public int lane;            // 0 左 1 中 2 右
        public int row;             // 0 前排 1 后排
        public string name;
        public string species;
        public int atk;
        public int hp;
        public int maxHp;
        public Kw[] kws = new Kw[0];
        public bool shieldOn;
        public bool rebornUsed;
        public int cardIid = -1;    // 我方单位关联的卡牌实例（-1 表示无）
        public string[] artIds = new string[0];
        public string battlecryKey;
        public string deathrattleKey;
        public bool fused;          // 已作为融合主体，不能再当素材
        public bool dead;

        public bool Has(Kw k)
        {
            for (int i = 0; i < kws.Length; i++) if (kws[i] == k) return true;
            return false;
        }

        /// <summary>能否作为融合素材：还没当过融合主体</summary>
        public bool CanBeMaterial { get { return !fused; } }
    }

    public enum TerrainKind { Lava, Thorns, Holy }

    public static class Terrains
    {
        public static string Name(TerrainKind k)
        {
            switch (k)
            {
                case TerrainKind.Lava: return "熔岩";
                case TerrainKind.Thorns: return "荆棘";
                case TerrainKind.Holy: return "圣光";
            }
            return string.Empty;
        }

        public static string Desc(TerrainKind k)
        {
            switch (k)
            {
                case TerrainKind.Lava: return $"该车道随从每回合末受到 {Rules.LavaDamage} 点伤害";
                case TerrainKind.Thorns: return $"该车道随从被攻击时对攻击者反伤 {Rules.ThornsDamage} 点";
                case TerrainKind.Holy: return $"该排随从每回合末回复 {Rules.HolyHeal} 点血量";
            }
            return string.Empty;
        }
    }

    /// <summary>一个地形槽位：地形种类 + 剩余回合（到 0 自动消失）</summary>
    public class TerrainSlot
    {
        public bool has;
        public TerrainKind kind;
        public int rounds;

        public void Set(TerrainKind k, int rounds)
        {
            has = true; kind = k; this.rounds = rounds;
        }

        public void Clear() { has = false; rounds = 0; }
    }

    /// <summary>战场地形：每方 3 条车道 + 2 排</summary>
    public class TerrainState
    {
        public TerrainSlot[] lanes = { new TerrainSlot(), new TerrainSlot(), new TerrainSlot() };
        public TerrainSlot[] rows = { new TerrainSlot(), new TerrainSlot() };

        public TerrainSlot Lane(int i) { return lanes[i]; }
        public TerrainSlot Row(int i) { return rows[i]; }
    }

    [System.Serializable]
    public class WaveUnit
    {
        public string defId;
        public int lane;
        public int row;
    }

    [System.Serializable]
    public class Wave
    {
        public int turn;               // turn=0 为开场，其余为敌方第 N 回合增援
        public WaveUnit[] units;
    }

    [System.Serializable]
    public class PreTerrain
    {
        public Side side;
        public bool isRow;             // false = lane, true = row
        public int idx;
        public TerrainKind kind;
    }

    [System.Serializable]
    public class EncounterDef
    {
        public string id;
        public string name;
        public int heroHp;
        public string heroArt;         // 敌方头像用图
        public bool bossBg;
        public bool isElite;
        public PreTerrain[] preTerrain;
        public Wave[] waves;
        public int[] bossFuseTurns;
    }

    /// <summary>事件效果</summary>
    public enum EventEffect
    {
        None,
        HealHero,        // 回血 value
        LoseHeroHp,      // 失去生命 value
        UpgradeN,        // 免费升级 value 张牌
        GainRandomCard,  // 随机获得 value 张卡
        RemoveCard,      // 移除 1 张卡
        LoseHpUpgrade,   // 失去 value 点生命并升级 value2 张牌
        FreeFuse,        // 免费全局融合一次
    }

    [System.Serializable]
    public class EventOption
    {
        public string label;
        public string result;        // 结果描述（写死在配置里，避免 UI 拼装逻辑）
        public EventEffect effect = EventEffect.None;
        public int value;
        public int value2;

        public string Format(string template) => (template ?? string.Empty)
            .Replace("{数值}", value.ToString()).Replace("{数值2}", value2.ToString());
    }

    [System.Serializable]
    public class EventDef
    {
        public string id;
        public string title;
        public string art;
        public string text;
        public EventOption[] options;
    }

    /// <summary>战斗事件（引擎产出，UI 按序播放）</summary>
    public class Ev
    {
        public readonly string t;
        public BattleSnapshot State { get; internal set; }
        private readonly Dictionary<string, object> _d = new Dictionary<string, object>();

        public Ev(string t) { this.t = t; }

        public Ev Set(string key, object value) { _d[key] = value; return this; }

        public bool Has(string key) { return _d.ContainsKey(key); }

        public int I(string key)
        {
            object v;
            if (!_d.TryGetValue(key, out v) || v == null) return 0;
            return System.Convert.ToInt32(v);
        }

        public bool B(string key)
        {
            object v;
            if (!_d.TryGetValue(key, out v) || v == null) return false;
            if (v is bool) return (bool)v;
            return System.Convert.ToInt32(v) != 0;
        }

        public string S(string key)
        {
            object v;
            if (!_d.TryGetValue(key, out v) || v == null) return string.Empty;
            return v.ToString();
        }

        public T G<T>(string key, T fallback)
        {
            object v;
            if (!_d.TryGetValue(key, out v) || v == null) return fallback;
            if (v is T) return (T)v;
            return fallback;
        }
    }

}
