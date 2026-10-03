// 核心类型定义 —— 纯逻辑层，不依赖引擎

export enum Kw {
    Guard = 'guard',           // 守卫：该车道及相邻暴露车道的攻击优先命中它
    Battlecry = 'battlecry',   // 战吼：召唤时触发
    Deathrattle = 'deathrattle', // 亡语：死亡时触发
    Shield = 'shield',         // 圣盾：免疫下一次伤害
    Lifesteal = 'lifesteal',   // 吸血：造成伤害为英雄回血
    Reborn = 'reborn',         // 复生：首次死亡后以 1 血复活
    Windfury = 'windfury',     // 风怒：每回合攻击两次（破阵）
    Fork = 'fork',             // 分叉攻击：同时命中左右相邻车道（破阵）
}

export const KW_NAME: Record<string, string> = {
    guard: '守卫', battlecry: '战吼', deathrattle: '亡语', shield: '圣盾',
    lifesteal: '吸血', reborn: '复生', windfury: '风怒', fork: '分叉攻击',
};

export const KW_DESC: Record<string, string> = {
    guard: '本车道及相邻暴露车道的攻击优先命中它',
    battlecry: '召唤时触发一次性效果',
    deathrattle: '死亡时触发效果',
    shield: '免疫下一次受到的伤害',
    lifesteal: '造成伤害时为我方英雄回等量血',
    reborn: '首次死亡后以 1 点血量复活',
    windfury: '每回合攻击两次 ★破阵',
    fork: '同时攻击正对与左右相邻车道 ★破阵',
};

// 词条保留优先级（融合超上限时按此从高到低保留）
export const KW_PRIORITY: Record<string, number> = {
    fork: 5, windfury: 5, reborn: 4, shield: 3, lifesteal: 3,
    guard: 2, battlecry: 1, deathrattle: 1,
};

export type ServiceKind = 'catalyst' | 'inscribe_guard' | 'inscribe_lifesteal' | 'lava_lane' | 'holy_backrow';

export interface CardDef {
    id: string;
    name: string;
    species?: string;          // 物种字，用于融合命名（如 狼+龟=狼龟）
    type: 'minion' | 'service';
    cost: number;
    atk?: number;
    hp?: number;
    kws?: Kw[];
    rarity: 0 | 1 | 2;         // 0常见 1罕见 2稀有
    art: string;               // 资源基础名（resources/art 下）
    text?: string;
    battlecryKey?: string;     // 战吼效果键
    deathrattleKey?: string;   // 亡语效果键
    service?: ServiceKind;
}

// 卡牌实例：运行期一张具体的卡（可被铭刻/融合改写）
export interface CardInst {
    iid: number;
    defId: string;
    type: 'minion' | 'service';
    name: string;
    species: string;
    cost: number;
    atk: number;
    hp: number;
    kws: Kw[];
    rarity: number;
    artIds: string[];          // 1 张为普通卡；2 张为融合卡（拼接展示）
    text: string;
    battlecryKey?: string;
    deathrattleKey?: string;
    service?: ServiceKind;
    fused: boolean;
}

export type Side = 0 | 1;      // 0 我方 1 敌方

export interface Unit {
    uid: number;
    side: Side;
    lane: number;              // 0左 1中 2右
    row: number;               // 0前排 1后排
    name: string;
    species: string;
    atk: number;
    hp: number;
    maxHp: number;
    kws: Kw[];
    shieldOn: boolean;
    rebornUsed: boolean;
    cardIid: number | null;    // 我方单位关联的卡牌实例
    artIds: string[];
    battlecryKey?: string;
    deathrattleKey?: string;
    dead: boolean;
}

export type TerrainKind = 'lava' | 'thorns' | 'holy';

export const TERRAIN_NAME: Record<string, string> = { lava: '熔岩', thorns: '荆棘', holy: '圣光' };
export const TERRAIN_DESC: Record<string, string> = {
    lava: '该车道随从每回合末受到 1 点伤害',
    thorns: '该车道随从被攻击时对攻击者反伤 1 点',
    holy: '该排随从每回合末回复 1 点血量',
};

// 场地状态：每方 3 条车道地形 + 2 排地形
export interface TerrainState {
    lanes: (TerrainKind | null)[];
    rows: (TerrainKind | null)[];
}

export interface WaveUnit { defId: string; lane: number; row: number; }

export interface EncounterDef {
    id: string;
    name: string;
    heroHp: number;
    heroArt: string;           // 敌方头像用图
    bg: 'normal' | 'boss';
    preTerrain?: { side: Side; zone: 'lane' | 'row'; idx: number; kind: TerrainKind }[];
    waves: { turn: number; units: WaveUnit[] }[];   // turn=0 为开场，其余为敌方第 N 回合增援
    bossFuseTurns?: number[];
}

// 战斗事件（引擎产出，UI 按序播放）
export interface Ev {
    t: string;
    [k: string]: any;
}

export const RULES = {
    heroMaxHp: 30,
    campHeal: 15,
    handMax: 8,
    openingDraw: 4,
    energyBase: 2,             // 每回合能量上限 = min(8, base + 回合数)
    energyMax: 8,
    fuseCost: 2,               // 战斗中融合消耗
    fuseKwLimit: 3,            // 融合词条上限
    suddenDeathRound: 12,      // 超过此回合进入决战期
    rewardWeights: [60, 30, 10], // 三选一稀有度权重：常见/罕见/稀有
};
