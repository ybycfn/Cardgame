// 战斗引擎 —— 纯逻辑，产出事件队列供 UI 播放
import { CardInst, EncounterDef, Ev, Kw, RULES, Side, TerrainKind, TerrainState, Unit } from './Types';
import { anyDef, fuseCards, fuseName, mergeKws } from './DB';

export interface RunLike {
    deck: CardInst[];
    heroHp: number;
    heroMax: number;
}

let _uid = 1;

export class Battle {
    run: RunLike;
    enc: EncounterDef;
    round = 1;                 // 玩家回合数
    energy = 0;
    energyCap = 0;
    enemyHeroHp: number;
    units: Unit[] = [];
    terrain: TerrainState[] = [
        { lanes: [null, null, null], rows: [null, null] },
        { lanes: [null, null, null], rows: [null, null] },
    ];
    drawPile: CardInst[] = [];
    hand: CardInst[] = [];
    discard: CardInst[] = [];
    catalystActive = false;
    enemyTurnNo = 0;
    over: 'win' | 'lose' | null = null;
    evs: Ev[] = [];

    constructor(run: RunLike, enc: EncounterDef) {
        this.run = run;
        this.enc = enc;
        this.enemyHeroHp = enc.heroHp;
        // 预铺地形
        for (const p of enc.preTerrain || []) {
            this.setTerrain(p.side, p.zone, p.idx, p.kind);
        }
        // 开场敌方阵容
        this.deployWave(0);
        // 玩家牌库
        this.drawPile = shuffle(run.deck.slice());
        this.energyCap = Math.min(RULES.energyMax, RULES.energyBase + this.round);
        this.energy = this.energyCap;
        for (let i = 0; i < RULES.openingDraw; i++) this.draw();
        this.emit({ t: 'turnStart', round: this.round, energy: this.energy, cap: this.energyCap });
    }

    emit(e: Ev) { this.evs.push(e); }
    takeEvents(): Ev[] { const e = this.evs; this.evs = []; return e; }

    // ---------- 查询 ----------
    unitAt(side: Side, lane: number, row: number): Unit | null {
        for (const u of this.units) if (!u.dead && u.side === side && u.lane === lane && u.row === row) return u;
        return null;
    }
    unitBy(uid: number): Unit | null {
        for (const u of this.units) if (u.uid === uid && !u.dead) return u;
        return null;
    }
    alive(side: Side): Unit[] {
        return this.units.filter(u => !u.dead && u.side === side)
            .sort((a, b) => a.lane - b.lane || a.row - b.row);
    }
    instOf(u: Unit): CardInst | null {
        if (u.cardIid == null) return null;
        for (const c of this.run.deck) if (c.iid === u.cardIid) return c;
        return null;
    }

    getIntent() {
        const next = this.enemyTurnNo + 1;
        const deploys: { name: string; lane: number; row: number; art: string }[] = [];
        for (const w of this.enc.waves) {
            if (w.turn === next) for (const wu of w.units) {
                const d = anyDef(wu.defId);
                deploys.push({ name: d.name, lane: wu.lane, row: wu.row, art: d.art });
            }
        }
        const willFuse = !!(this.enc.bossFuseTurns && this.enc.bossFuseTurns.indexOf(next) >= 0) && this.alive(1).length >= 2;
        return { deploys, willFuse, attackers: this.alive(1).length };
    }

    // ---------- 玩家操作 ----------
    canPlayMinion(c: CardInst): boolean {
        return !this.over && c.type === 'minion' && this.energy >= c.cost;
    }
    playMinion(iid: number, lane: number, row: number): boolean {
        if (this.over) return false;
        const idx = this.hand.findIndex(c => c.iid === iid);
        if (idx < 0) return false;
        const c = this.hand[idx];
        if (c.type !== 'minion' || this.energy < c.cost) return false;
        if (this.unitAt(0, lane, row)) return false;
        this.hand.splice(idx, 1);
        this.energy -= c.cost;
        const u = this.spawnUnit(0, lane, row, c.name, c.species, c.atk, c.hp, c.kws.slice(), c.artIds.slice(), c.iid, c.battlecryKey, c.deathrattleKey);
        this.emit({ t: 'energy', energy: this.energy, cap: this.energyCap });
        // 战吼
        if (c.battlecryKey === 'dmg2front') {
            const t = this.unitAt(1, lane, 0);
            if (t) {
                this.emit({ t: 'bcry', uid: u.uid, targetUid: t.uid });
                this.damageUnit(u, t, 2, 'bcry');
            }
        }
        this.checkEnd();
        return true;
    }

    canPlayService(c: CardInst): boolean {
        return !this.over && c.type === 'service' && this.energy >= c.cost;
    }
    // target: inscribe→{uid} / lava→{lane} / 其他无目标
    playService(iid: number, target?: { uid?: number; lane?: number }): boolean {
        if (this.over) return false;
        const idx = this.hand.findIndex(c => c.iid === iid);
        if (idx < 0) return false;
        const c = this.hand[idx];
        if (c.type !== 'service' || this.energy < c.cost) return false;
        switch (c.service) {
            case 'catalyst':
                this.catalystActive = true;
                this.emit({ t: 'catalyst' });
                break;
            case 'inscribe_guard':
            case 'inscribe_lifesteal': {
                const u = target && target.uid != null ? this.unitBy(target.uid) : null;
                if (!u || u.side !== 0) return false;
                const kw = c.service === 'inscribe_guard' ? Kw.Guard : Kw.Lifesteal;
                if (u.kws.indexOf(kw) < 0) u.kws.push(kw);
                const inst = this.instOf(u);
                if (inst && inst.kws.indexOf(kw) < 0) inst.kws.push(kw);
                this.emit({ t: 'inscribe', uid: u.uid, kw });
                break;
            }
            case 'lava_lane': {
                const lane = target ? target.lane : undefined;
                if (lane == null || lane < 0 || lane > 2) return false;
                this.setTerrain(1, 'lane', lane, 'lava');
                break;
            }
            case 'holy_backrow':
                this.setTerrain(0, 'row', 1, 'holy');
                break;
            default:
                return false;
        }
        this.hand.splice(idx, 1);
        this.discard.push(c);
        this.energy -= c.cost;
        this.emit({ t: 'energy', energy: this.energy, cap: this.energyCap });
        return true;
    }

    fuseCost(): number { return this.catalystActive ? 0 : RULES.fuseCost; }

    canFuse(uidA: number, uidB: number): boolean {
        if (this.over) return false;
        const a = this.unitBy(uidA), b = this.unitBy(uidB);
        if (!a || !b || a.side !== 0 || b.side !== 0 || a === b) return false;
        if (!this.instOf(a) || !this.instOf(b)) return false;
        const adj = (a.lane === b.lane && Math.abs(a.row - b.row) === 1)
            || (a.row === b.row && Math.abs(a.lane - b.lane) === 1);
        return adj && this.energy >= this.fuseCost();
    }

    // 预览产物（单位层面：当前血量相加）
    fusePreview(uidA: number, uidB: number) {
        const a = this.unitBy(uidA)!, b = this.unitBy(uidB)!;
        const bonus = this.catalystActive ? 1 : 0;
        return {
            name: fuseName(a.species, b.species),
            atk: a.atk + b.atk + bonus,
            hp: a.hp + b.hp + bonus,
            kws: mergeKws(a.kws, b.kws),
            artIds: [a.artIds[0], b.artIds[b.artIds.length > 1 ? 1 : 0]],
            cost: this.fuseCost(),
        };
    }

    fuse(uidKeep: number, uidOther: number): boolean {
        if (!this.canFuse(uidKeep, uidOther)) return false;
        const a = this.unitBy(uidKeep)!, b = this.unitBy(uidOther)!;
        const instA = this.instOf(a)!, instB = this.instOf(b)!;
        const bonus = this.catalystActive ? 1 : 0;
        // 卡组侧：移除两张原卡，加入产物卡（卡面数值 = 原卡相加）
        const product = fuseCards(instA, instB, bonus);
        const deck = this.run.deck;
        deck.splice(deck.indexOf(instA), 1);
        deck.splice(deck.indexOf(instB), 1);
        deck.push(product);
        // 单位侧：当前血量相加，站在 A 的格子
        const kws = mergeKws(a.kws, b.kws);
        this.energy -= this.fuseCost();
        this.catalystActive = false;
        const cell = { lane: a.lane, row: a.row };
        a.dead = true; b.dead = true;
        const u = this.spawnUnit(0, cell.lane, cell.row, product.name, product.species,
            a.atk + b.atk + bonus, a.hp + b.hp + bonus, kws, product.artIds.slice(), product.iid,
            product.battlecryKey, product.deathrattleKey, /*silent*/ true);
        u.maxHp = a.maxHp + b.maxHp + bonus;
        this.emit({ t: 'fuse', aUid: a.uid, bUid: b.uid, uid: u.uid });
        this.emit({ t: 'energy', energy: this.energy, cap: this.energyCap });
        return true;
    }

    // ---------- 回合推进 ----------
    endTurn() {
        if (this.over) return;
        // ① 地形结算（双方）
        this.terrainTick();
        if (this.checkEnd()) return;
        // ② 我方攻击
        this.attackPhase(0);
        if (this.checkEnd()) return;
        // ③ 敌方回合
        this.enemyTurnNo++;
        this.emit({ t: 'enemyTurn', no: this.enemyTurnNo });
        this.bossFuseIfNeeded();
        this.deployWave(this.enemyTurnNo);
        this.attackPhase(1);
        if (this.checkEnd()) return;
        // ④ 决战期
        if (this.round > RULES.suddenDeathRound) {
            const dmg = this.round - RULES.suddenDeathRound;
            this.emit({ t: 'sudden', dmg });
            this.hitHero(1, dmg);
            this.hitHero(0, dmg);
            if (this.checkEnd()) return;
        }
        // ⑤ 新回合
        this.round++;
        this.energyCap = Math.min(RULES.energyMax, RULES.energyBase + this.round);
        this.energy = this.energyCap;
        this.draw();
        this.emit({ t: 'turnStart', round: this.round, energy: this.energy, cap: this.energyCap });
    }

    // ---------- 内部 ----------
    private spawnUnit(side: Side, lane: number, row: number, name: string, species: string,
        atk: number, hp: number, kws: Kw[], artIds: string[], cardIid: number | null,
        bcry?: string, drattle?: string, silent?: boolean): Unit {
        const u: Unit = {
            uid: _uid++, side, lane, row, name, species, atk, hp, maxHp: hp,
            kws, shieldOn: kws.indexOf(Kw.Shield) >= 0, rebornUsed: false,
            cardIid, artIds, battlecryKey: bcry, deathrattleKey: drattle, dead: false,
        };
        this.units.push(u);
        if (!silent) this.emit({ t: 'deploy', uid: u.uid, side, lane, row });
        return u;
    }

    private deployWave(turn: number) {
        for (const w of this.enc.waves) {
            if (w.turn !== turn) continue;
            for (const wu of w.units) {
                let lane = wu.lane, row = wu.row;
                if (this.unitAt(1, lane, row)) {
                    // 目标格被占，找任意空格
                    let found = false;
                    for (let r = 0; r < 2 && !found; r++) for (let l = 0; l < 3 && !found; l++) {
                        if (!this.unitAt(1, l, r)) { lane = l; row = r; found = true; }
                    }
                    if (!found) continue;
                }
                const d = anyDef(wu.defId);
                this.spawnUnit(1, lane, row, d.name, d.species || d.name[0], d.atk || 0, d.hp || 0,
                    (d.kws || []).slice(), [d.art], null, d.battlecryKey, d.deathrattleKey);
            }
        }
    }

    private bossFuseIfNeeded() {
        const turns = this.enc.bossFuseTurns;
        if (!turns || turns.indexOf(this.enemyTurnNo) < 0) return;
        const es = this.alive(1);
        if (es.length < 2) return;
        // 找相邻组合中攻+血总和最大的一对
        let best: [Unit, Unit] | null = null; let bestScore = -1;
        for (const a of es) for (const b of es) {
            if (a.uid >= b.uid) continue;
            const adj = (a.lane === b.lane && Math.abs(a.row - b.row) === 1)
                || (a.row === b.row && Math.abs(a.lane - b.lane) === 1);
            if (!adj) continue;
            const s = a.atk + a.hp + b.atk + b.hp;
            if (s > bestScore) { bestScore = s; best = [a, b]; }
        }
        if (!best) return;
        const [a, b] = best;
        const kws = mergeKws(a.kws, b.kws);
        a.dead = true; b.dead = true;
        const u = this.spawnUnit(1, a.lane, a.row, fuseName(a.species, b.species), fuseName(a.species, b.species),
            a.atk + b.atk, a.hp + b.hp, kws, [a.artIds[0], b.artIds[0]], null, undefined, undefined, true);
        u.maxHp = a.maxHp + b.maxHp;
        this.emit({ t: 'fuse', aUid: a.uid, bUid: b.uid, uid: u.uid, boss: true });
    }

    private setTerrain(side: Side, zone: 'lane' | 'row', idx: number, kind: TerrainKind) {
        if (zone === 'lane') this.terrain[side].lanes[idx] = kind;
        else this.terrain[side].rows[idx] = kind;
        this.emit({ t: 'terrain', side, zone, idx, kind });
    }

    private terrainTick() {
        for (const side of [0, 1] as Side[]) {
            const ts = this.terrain[side];
            for (const u of this.units.slice()) {
                if (u.dead || u.side !== side) continue;
                const laneT = ts.lanes[u.lane], rowT = ts.rows[u.row];
                if (laneT === 'lava') {
                    this.emit({ t: 'tick', uid: u.uid, kind: 'lava' });
                    this.applyDamage(null, u, 1, 'lava');
                }
                if (rowT === 'holy' && u.hp < u.maxHp && !u.dead) {
                    u.hp = Math.min(u.maxHp, u.hp + 1);
                    this.emit({ t: 'unitHeal', uid: u.uid, amount: 1, hp: u.hp });
                }
            }
        }
    }

    private findTarget(atkSide: Side, lane: number): Unit | 'hero' | null {
        if (lane < 0 || lane > 2) return null;
        const opp = (1 - atkSide) as Side;
        const front = this.unitAt(opp, lane, 0);
        if (front) return front;
        // 暴露车道：相邻前排守卫拦截
        for (const dl of [-1, 1]) {
            const l = lane + dl;
            if (l < 0 || l > 2) continue;
            const g = this.unitAt(opp, l, 0);
            if (g && g.kws.indexOf(Kw.Guard) >= 0) return g;
        }
        const back = this.unitAt(opp, lane, 1);
        if (back) return back;
        return 'hero';
    }

    private attackPhase(side: Side) {
        const attackers = this.alive(side);
        for (const atk of attackers) {
            if (atk.dead || this.over) return;
            const strikes = atk.kws.indexOf(Kw.Windfury) >= 0 ? 2 : 1;
            const lanes = atk.kws.indexOf(Kw.Fork) >= 0 ? [atk.lane - 1, atk.lane, atk.lane + 1] : [atk.lane];
            for (let s = 0; s < strikes; s++) {
                for (const L of lanes) {
                    if (atk.dead || this.over) return;
                    if (L < 0 || L > 2) continue;
                    const target = this.findTarget(side, L);
                    if (target === null) continue;
                    if (target === 'hero') {
                        this.emit({ t: 'strike', uid: atk.uid, tKind: 'hero', tSide: 1 - side, laneTo: L, amount: atk.atk });
                        this.hitHero((1 - side) as Side, atk.atk, atk);
                    } else {
                        this.emit({ t: 'strike', uid: atk.uid, tKind: 'unit', tUid: target.uid, tSide: target.side, laneTo: L, amount: atk.atk });
                        this.damageUnit(atk, target, atk.atk, 'attack');
                        // 荆棘反伤
                        if (!this.over && this.terrain[target.side].lanes[target.lane] === 'thorns' && !atk.dead) {
                            this.emit({ t: 'thorns', uid: atk.uid });
                            this.applyDamage(null, atk, 1, 'thorns');
                        }
                    }
                    if (this.checkEnd()) return;
                }
            }
        }
    }

    // 单位对单位伤害（含吸血）
    private damageUnit(src: Unit | null, target: Unit, amount: number, cause: string) {
        const dealt = this.applyDamage(src, target, amount, cause);
        if (src && dealt > 0 && src.kws.indexOf(Kw.Lifesteal) >= 0) {
            this.healHero(src.side, dealt);
        }
    }

    // 返回实际造成的伤害（圣盾挡下=0）
    private applyDamage(src: Unit | null, target: Unit, amount: number, cause: string): number {
        if (target.dead) return 0;
        if (target.shieldOn) {
            target.shieldOn = false;
            this.emit({ t: 'shieldPop', uid: target.uid });
            return 0;
        }
        target.hp -= amount;
        this.emit({ t: 'unitDmg', uid: target.uid, amount, hp: target.hp, cause });
        if (target.hp <= 0) this.kill(target);
        return amount;
    }

    private kill(u: Unit) {
        u.dead = true;
        this.emit({ t: 'die', uid: u.uid });
        // 亡语
        if (u.deathrattleKey === 'draw1' && u.side === 0) {
            this.draw();
        }
        // 复生
        if (u.kws.indexOf(Kw.Reborn) >= 0 && !u.rebornUsed) {
            u.rebornUsed = true;
            u.dead = false;
            u.hp = 1;
            u.shieldOn = false;
            this.emit({ t: 'reborn', uid: u.uid });
        }
    }

    private hitHero(side: Side, amount: number, src?: Unit) {
        if (side === 0) {
            this.run.heroHp -= amount;
            this.emit({ t: 'heroDmg', side: 0, amount, hp: this.run.heroHp });
        } else {
            this.enemyHeroHp -= amount;
            this.emit({ t: 'heroDmg', side: 1, amount, hp: this.enemyHeroHp });
        }
        if (src && src.kws.indexOf(Kw.Lifesteal) >= 0) this.healHero(src.side, amount);
    }

    private healHero(side: Side, amount: number) {
        if (side === 0) {
            const before = this.run.heroHp;
            this.run.heroHp = Math.min(this.run.heroMax, this.run.heroHp + amount);
            if (this.run.heroHp !== before) this.emit({ t: 'heroHeal', side: 0, amount: this.run.heroHp - before, hp: this.run.heroHp });
        } else {
            const before = this.enemyHeroHp;
            this.enemyHeroHp = Math.min(this.enc.heroHp, this.enemyHeroHp + amount);
            if (this.enemyHeroHp !== before) this.emit({ t: 'heroHeal', side: 1, amount: this.enemyHeroHp - before, hp: this.enemyHeroHp });
        }
    }

    private draw() {
        if (this.hand.length >= RULES.handMax) { this.emit({ t: 'noDraw', reason: 'full' }); return; }
        if (this.drawPile.length === 0) {
            if (this.discard.length === 0) { this.emit({ t: 'noDraw', reason: 'empty' }); return; }
            this.drawPile = shuffle(this.discard);
            this.discard = [];
            this.emit({ t: 'reshuffle' });
        }
        const c = this.drawPile.pop()!;
        this.hand.push(c);
        this.emit({ t: 'draw', iid: c.iid });
    }

    private checkEnd(): boolean {
        if (this.over) return true;
        if (this.enemyHeroHp <= 0) {
            this.over = 'win';
            this.emit({ t: 'end', win: true });
            return true;
        }
        if (this.run.heroHp <= 0) {
            this.over = 'lose';
            this.emit({ t: 'end', win: false });
            return true;
        }
        return false;
    }
}

function shuffle<T>(arr: T[]): T[] {
    for (let i = arr.length - 1; i > 0; i--) {
        const j = Math.floor(Math.random() * (i + 1));
        const t = arr[i]; arr[i] = arr[j]; arr[j] = t;
    }
    return arr;
}
