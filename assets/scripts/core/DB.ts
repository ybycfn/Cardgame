// 配置表：卡牌 / 敌人 / 遭遇战 / 融合规则
import { CardDef, CardInst, EncounterDef, Kw, KW_PRIORITY, RULES } from './Types';

// ---------------- 我方卡牌 ----------------
export const CARDS: Record<string, CardDef> = {
    // 随从（数值走粗档 1/2/3/5/8）
    squirrel: { id: 'squirrel', name: '松鼠斥候', species: '鼠', type: 'minion', cost: 1, atk: 1, hp: 2, kws: [], rarity: 0, art: '我方_01_松鼠斥候', text: '身板小巧的斥候，优质融合原料。' },
    crow: { id: 'crow', name: '腐尸鸦', species: '鸦', type: 'minion', cost: 2, atk: 2, hp: 1, kws: [Kw.Deathrattle], deathrattleKey: 'draw1', rarity: 0, art: '我方_02_腐尸鸦', text: '亡语：抽 1 张牌。' },
    turtle: { id: 'turtle', name: '石甲龟', species: '龟', type: 'minion', cost: 2, atk: 1, hp: 5, kws: [Kw.Guard], rarity: 0, art: '我方_03_石甲龟', text: '沉默可靠的老伙计。' },
    wolf: { id: 'wolf', name: '野狼', species: '狼', type: 'minion', cost: 2, atk: 3, hp: 2, kws: [], rarity: 0, art: '我方_04_野狼', text: '锋利，但也脆弱。' },
    beetle: { id: 'beetle', name: '圣盾甲虫', species: '虫', type: 'minion', cost: 2, atk: 2, hp: 2, kws: [Kw.Shield], rarity: 1, art: '我方_05_圣盾甲虫', text: '金色甲壳会挡下第一击。' },
    falcon: { id: 'falcon', name: '疾风隼', species: '隼', type: 'minion', cost: 3, atk: 2, hp: 3, kws: [Kw.Windfury], rarity: 2, art: '我方_06_疾风隼', text: '快得能在同一瞬间出手两次。' },
    bat: { id: 'bat', name: '吸血蝠', species: '蝠', type: 'minion', cost: 3, atk: 2, hp: 2, kws: [Kw.Lifesteal], rarity: 1, art: '我方_07_吸血蝠', text: '它吸到的每一滴血都归你。' },
    bear: { id: 'bear', name: '荆棘熊', species: '熊', type: 'minion', cost: 3, atk: 3, hp: 5, kws: [Kw.Guard], rarity: 0, art: '我方_08_荆棘熊', text: '背上的荆棘让它天生适合站在前面。' },
    snake: { id: 'snake', name: '双头蛇', species: '蛇', type: 'minion', cost: 5, atk: 3, hp: 5, kws: [Kw.Fork], rarity: 2, art: '我方_09_双头蛇', text: '两颗头，三条车道。' },
    dragon: { id: 'dragon', name: '幼龙', species: '龙', type: 'minion', cost: 5, atk: 5, hp: 5, kws: [Kw.Battlecry], battlecryKey: 'dmg2front', rarity: 2, art: '我方_10_幼龙', text: '战吼：对正对车道的敌方前排造成 2 点伤害。' },
    // 服务牌
    catalyst: { id: 'catalyst', name: '融合催化剂', type: 'service', service: 'catalyst', cost: 1, rarity: 1, art: '服务牌_17_融合催化剂', text: '本场战斗下一次融合免费，且产物 +1/+1。' },
    insGuard: { id: 'insGuard', name: '铭刻·守卫', type: 'service', service: 'inscribe_guard', cost: 1, rarity: 0, art: '服务牌_18_铭刻守卫', text: '指定我方随从获得【守卫】（本局永久）。' },
    insLife: { id: 'insLife', name: '铭刻·吸血', type: 'service', service: 'inscribe_lifesteal', cost: 2, rarity: 1, art: '服务牌_19_铭刻吸血', text: '指定我方随从获得【吸血】（本局永久）。' },
    lavaCard: { id: 'lavaCard', name: '熔岩倾泻', type: 'service', service: 'lava_lane', cost: 2, rarity: 1, art: '服务牌_20_熔岩倾泻', text: '指定一条敌方车道变为【熔岩】。' },
    holyCard: { id: 'holyCard', name: '圣光洗礼', type: 'service', service: 'holy_backrow', cost: 2, rarity: 0, art: '服务牌_21_圣光洗礼', text: '我方后排变为【圣光】。' },
};

// 初始卡组（8 张）
export const STARTING_DECK = ['squirrel', 'squirrel', 'turtle', 'wolf', 'crow', 'beetle', 'insGuard', 'catalyst'];

// 三选一奖励池：全部 15 张按稀有度加权
export const REWARD_POOL = Object.keys(CARDS);

// ---------------- 敌方单位 ----------------
export const ENEMIES: Record<string, CardDef> = {
    e_goblin: { id: 'e_goblin', name: '哥布林杂兵', species: '哥', type: 'minion', cost: 1, atk: 1, hp: 2, kws: [], rarity: 0, art: '敌方_11_哥布林杂兵' },
    e_stone: { id: 'e_stone', name: '石像守卫', species: '像', type: 'minion', cost: 2, atk: 1, hp: 5, kws: [Kw.Guard], rarity: 0, art: '敌方_12_石像守卫' },
    e_wolf: { id: 'e_wolf', name: '野狼', species: '狼', type: 'minion', cost: 2, atk: 3, hp: 2, kws: [], rarity: 0, art: '我方_04_野狼' },
    e_stormwolf: { id: 'e_stormwolf', name: '疾风狼', species: '风', type: 'minion', cost: 3, atk: 2, hp: 2, kws: [Kw.Windfury], rarity: 2, art: '敌方_13_疾风狼' },
    e_spider: { id: 'e_spider', name: '毒蛛', species: '蛛', type: 'minion', cost: 2, atk: 2, hp: 3, kws: [], rarity: 0, art: '敌方_14_毒蛛' },
    e_imp: { id: 'e_imp', name: '恶魔爪牙', species: '魔', type: 'minion', cost: 2, atk: 2, hp: 2, kws: [], rarity: 0, art: '敌方_15_恶魔爪牙' },
    e_bear: { id: 'e_bear', name: '荆棘熊', species: '熊', type: 'minion', cost: 3, atk: 3, hp: 5, kws: [Kw.Guard], rarity: 0, art: '我方_08_荆棘熊' },
    e_bossguard: { id: 'e_bossguard', name: '融核石像', species: '核', type: 'minion', cost: 3, atk: 3, hp: 5, kws: [Kw.Guard, Kw.Reborn], rarity: 2, art: '敌方_12_石像守卫' },
};

export function anyDef(id: string): CardDef {
    return CARDS[id] || ENEMIES[id];
}

// ---------------- 遭遇战 ----------------
// lane: 0左 1中 2右; row: 0前 1后（均为该方视角）
export const ENCOUNTERS: Record<string, EncounterDef> = {
    b1: {
        id: 'b1', name: '哥布林巡逻队', heroHp: 10, heroArt: '敌方_11_哥布林杂兵', bg: 'normal',
        waves: [
            { turn: 0, units: [{ defId: 'e_goblin', lane: 1, row: 0 }] },
            { turn: 2, units: [{ defId: 'e_goblin', lane: 0, row: 0 }] },
            { turn: 3, units: [{ defId: 'e_goblin', lane: 2, row: 0 }] },
        ],
    },
    b2: {
        id: 'b2', name: '石像守卫', heroHp: 15, heroArt: '敌方_12_石像守卫', bg: 'normal',
        waves: [
            { turn: 0, units: [{ defId: 'e_stone', lane: 1, row: 0 }, { defId: 'e_wolf', lane: 0, row: 0 }] },
            { turn: 3, units: [{ defId: 'e_wolf', lane: 2, row: 0 }] },
        ],
    },
    b3a: {
        id: 'b3a', name: '狼群', heroHp: 15, heroArt: '敌方_13_疾风狼', bg: 'normal',
        waves: [
            { turn: 0, units: [{ defId: 'e_wolf', lane: 0, row: 0 }, { defId: 'e_wolf', lane: 1, row: 0 }, { defId: 'e_wolf', lane: 2, row: 0 }] },
            { turn: 4, units: [{ defId: 'e_stormwolf', lane: 1, row: 1 }] },
        ],
    },
    b3b: {
        id: 'b3b', name: '毒巢', heroHp: 15, heroArt: '敌方_14_毒蛛', bg: 'normal',
        preTerrain: [{ side: 0, zone: 'lane', idx: 1, kind: 'lava' }],
        waves: [
            { turn: 0, units: [{ defId: 'e_spider', lane: 0, row: 0 }, { defId: 'e_spider', lane: 2, row: 0 }] },
            { turn: 3, units: [{ defId: 'e_bear', lane: 1, row: 0 }] },
        ],
    },
    boss: {
        id: 'boss', name: 'BOSS·融合暴君', heroHp: 25, heroArt: '敌方_16_BOSS_融合暴君', bg: 'boss',
        bossFuseTurns: [3, 6, 9],
        waves: [
            { turn: 0, units: [{ defId: 'e_bossguard', lane: 1, row: 0 }, { defId: 'e_imp', lane: 0, row: 0 }, { defId: 'e_imp', lane: 2, row: 0 }] },
            { turn: 2, units: [{ defId: 'e_imp', lane: 1, row: 1 }] },
            { turn: 5, units: [{ defId: 'e_imp', lane: 0, row: 0 }] },
            { turn: 8, units: [{ defId: 'e_imp', lane: 2, row: 0 }] },
        ],
    },
};

// ---------------- 卡牌实例工厂与融合规则 ----------------
let _iid = 1;
export function nextIid(): number { return _iid++; }

export function makeInst(defId: string): CardInst {
    const d = anyDef(defId);
    return {
        iid: nextIid(), defId: d.id, type: d.type, name: d.name, species: d.species || d.name[0],
        cost: d.cost, atk: d.atk || 0, hp: d.hp || 0, kws: (d.kws || []).slice(),
        rarity: d.rarity, artIds: [d.art], text: d.text || '',
        battlecryKey: d.battlecryKey, deathrattleKey: d.deathrattleKey, service: d.service,
        fused: false,
    };
}

// 词条并集，超上限按优先级保留
export function mergeKws(a: Kw[], b: Kw[]): Kw[] {
    const set: Kw[] = [];
    for (const k of a.concat(b)) if (set.indexOf(k) < 0) set.push(k);
    set.sort((x, y) => (KW_PRIORITY[y] || 0) - (KW_PRIORITY[x] || 0));
    return set.slice(0, RULES.fuseKwLimit);
}

export function fuseName(spA: string, spB: string): string {
    let s = (spA + spB);
    if (s.length > 3) s = s.slice(0, 3);
    return s;
}

// 融合两张卡（营地融合 / 战斗融合的卡组侧产物）。bonus: 催化剂 +1/+1
export function fuseCards(a: CardInst, b: CardInst, bonus: number): CardInst {
    const kws = mergeKws(a.kws, b.kws);
    const name = fuseName(a.species, b.species);
    return {
        iid: nextIid(), defId: 'fused', type: 'minion', name, species: name,
        cost: Math.min(RULES.energyMax, Math.max(a.cost, b.cost) + 1),
        atk: a.atk + b.atk + bonus, hp: a.hp + b.hp + bonus,
        kws, rarity: Math.max(a.rarity, b.rarity) as 0 | 1 | 2,
        artIds: [a.artIds[0], b.artIds[b.artIds.length > 1 ? 1 : 0]],
        text: `融合体：${a.name} × ${b.name}`,
        battlecryKey: a.battlecryKey || b.battlecryKey,
        deathrattleKey: a.deathrattleKey || b.deathrattleKey,
        fused: true,
    };
}

// 按稀有度加权随机抽 n 张不重复奖励
export function rollRewards(n: number): CardDef[] {
    const pool = REWARD_POOL.slice();
    const picks: CardDef[] = [];
    while (picks.length < n && pool.length > 0) {
        let total = 0;
        const ws = pool.map(id => { const w = RULES.rewardWeights[CARDS[id].rarity]; total += w; return w; });
        let r = Math.random() * total;
        let idx = 0;
        for (let i = 0; i < ws.length; i++) { r -= ws[i]; if (r <= 0) { idx = i; break; } }
        picks.push(CARDS[pool[idx]]);
        pool.splice(idx, 1);
    }
    return picks;
}
