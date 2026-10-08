// 核心类型定义 —— 纯逻辑层，不依赖引擎
using System.Collections.Generic;

namespace CardGame.Core
{
    /// <summary>词条（Keyword）</summary>
    public enum Kw
    {
        Guard,        // 守卫：该车道及相邻暴露车道的攻击优先命中它
        Battlecry,    // 战吼：召唤时触发
        Deathrattle,  // 亡语：死亡时触发
        Shield,       // 圣盾：免疫下一次伤害
        Lifesteal,    // 吸血：造成伤害为英雄回血
        Reborn,       // 复生：首次死亡后以 1 血复活
        Windfury,     // 风怒：每回合攻击两次（破阵）
        Fork,         // 分叉攻击：同时命中左右相邻车道（破阵）
    }

    public static class Kws
    {
        public static readonly Kw[] All =
        {
            Kw.Guard, Kw.Battlecry, Kw.Deathrattle, Kw.Shield,
            Kw.Lifesteal, Kw.Reborn, Kw.Windfury, Kw.Fork,
        };

        public static string Name(Kw k)
        {
            switch (k)
            {
                case Kw.Guard: return "守卫";
                case Kw.Battlecry: return "战吼";
                case Kw.Deathrattle: return "亡语";
                case Kw.Shield: return "圣盾";
                case Kw.Lifesteal: return "吸血";
                case Kw.Reborn: return "复生";
                case Kw.Windfury: return "风怒";
                case Kw.Fork: return "分叉攻击";
            }
            return k.ToString();
        }

        public static string Desc(Kw k)
        {
            switch (k)
            {
                case Kw.Guard: return "本车道及相邻暴露车道的攻击优先命中它";
                case Kw.Battlecry: return "召唤时触发一次性效果";
                case Kw.Deathrattle: return "死亡时触发效果";
                case Kw.Shield: return "免疫下一次受到的伤害";
                case Kw.Lifesteal: return "造成伤害时为我方英雄回等量血";
                case Kw.Reborn: return "首次死亡后以 1 点血量复活";
                case Kw.Windfury: return "每回合攻击两次 ★破阵";
                case Kw.Fork: return "同时攻击正对与左右相邻车道 ★破阵";
            }
            return string.Empty;
        }

        // 词条保留优先级（融合超上限时按此从高到低保留）
        public static int Priority(Kw k)
        {
            switch (k)
            {
                case Kw.Fork: return 5;
                case Kw.Windfury: return 5;
                case Kw.Reborn: return 4;
                case Kw.Shield: return 3;
                case Kw.Lifesteal: return 3;
                case Kw.Guard: return 2;
                case Kw.Battlecry: return 1;
                case Kw.Deathrattle: return 1;
            }
            return 0;
        }
    }

    public enum ServiceKind
    {
        None,
        Catalyst,
        InscribeGuard,
        InscribeLifesteal,
        LavaLane,
        HolyBackrow,
    }

    public enum CardType { Minion, Service }

    /// <summary>卡牌定义（配置表条目）</summary>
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
        public int rarity;          // 0 常见 1 罕见 2 稀有
        public string art;          // 资源基础名（Resources/Art 下）
        public string text = string.Empty;
        public string battlecryKey;
        public string deathrattleKey;
        public ServiceKind service = ServiceKind.None;
    }

    /// <summary>卡牌实例：运行期一张具体的卡（可被铭刻/融合改写）</summary>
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
        public ServiceKind service = ServiceKind.None;
        public bool fused;

        public bool IsMinion { get { return type == CardType.Minion; } }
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
        public bool dead;

        public bool Has(Kw k)
        {
            for (int i = 0; i < kws.Length; i++) if (kws[i] == k) return true;
            return false;
        }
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
                case TerrainKind.Lava: return "该车道随从每回合末受到 1 点伤害";
                case TerrainKind.Thorns: return "该车道随从被攻击时对攻击者反伤 1 点";
                case TerrainKind.Holy: return "该排随从每回合末回复 1 点血量";
            }
            return string.Empty;
        }
    }

    /// <summary>场地状态：每方 3 条车道地形 + 2 排地形</summary>
    public class TerrainState
    {
        public TerrainKind?[] lanes = new TerrainKind?[3];
        public TerrainKind?[] rows = new TerrainKind?[2];
    }

    public class WaveUnit
    {
        public string defId;
        public int lane;
        public int row;
    }

    public class Wave
    {
        public int turn;               // turn=0 为开场，其余为敌方第 N 回合增援
        public WaveUnit[] units;
    }

    public class PreTerrain
    {
        public Side side;
        public bool isRow;             // false = lane, true = row
        public int idx;
        public TerrainKind kind;
    }

    public class EncounterDef
    {
        public string id;
        public string name;
        public int heroHp;
        public string heroArt;         // 敌方头像用图
        public bool bossBg;
        public PreTerrain[] preTerrain;
        public Wave[] waves;
        public int[] bossFuseTurns;
    }

    /// <summary>战斗事件（引擎产出，UI 按序播放）</summary>
    public class Ev
    {
        public readonly string t;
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

    public static class Rules
    {
        public const int HeroMaxHp = 30;
        public const int CampHeal = 15;
        public const int HandMax = 8;
        public const int OpeningDraw = 4;
        public const int EnergyBase = 2;          // 每回合能量上限 = min(8, base + 回合数)
        public const int EnergyMax = 8;
        public const int FuseCost = 2;            // 战斗中融合消耗
        public const int FuseKwLimit = 3;         // 融合词条上限
        public const int SuddenDeathRound = 12;   // 超过此回合进入决战期
        public static readonly int[] RewardWeights = { 60, 30, 10 }; // 三选一稀有度权重：常见/罕见/稀有
    }
}
