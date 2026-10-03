// 战斗屏：战场网格 + 手牌 + 融合 + 事件动画播放
import { Color, Node, UIOpacity, Vec3, tween } from 'cc';
import { App } from './GameRoot';
import { Battle } from '../core/Battle';
import { Ev, KW_NAME, Kw, TERRAIN_NAME, Unit } from '../core/Types';
import {
    C, TERRAIN_ART, mkLabel, mkNode, mkPanel, mkRect,
    mkSprite, setGray, setLabel, setOpacity, stopTweensIn,
} from './UIFactory';
import { buildCard, buildUnit, instToData, kwLines } from './CardView';
import { showCardDetail, showFuseConfirm, toast } from './Overlays';

const CELL_W = 214, CELL_H = 142;

function laneX(lane: number) { return (lane - 1) * 230; }
function rowY(side: number, row: number) {
    if (side === 1) return row === 0 ? 180 : 330;
    return row === 0 ? -15 : -165;
}

type Mode = { kind: 'idle' } | { kind: 'placing'; iid: number } | { kind: 'targeting'; iid: number; svc: string }
    | { kind: 'fusing'; uid: number };

export function buildScreenBattle(app: App, root: Node, nodeId: string): Node {
    const enc = app.run.encounterOf(nodeId);
    const battle = new Battle(app.run, enc);
    battle.takeEvents(); // 初始事件直接全量渲染，不播动画

    mkSprite(root, enc.bg === 'boss' ? '战场_背景_BOSS' : '战场_背景_普通', 1920, 1080);
    const shade = mkRect(root, 1920, 1080, new Color(0, 0, 0, 70));
    shade.on(Node.EventType.TOUCH_END, () => { if (!anim) clearMode(); });

    const boardLayer = mkNode(root, 'board');
    const terrainLayer = mkNode(root, 'terrain');
    const unitLayer = mkNode(root, 'units');
    const hlLayer = mkNode(root, 'highlights');
    const hudLayer = mkNode(root, 'hud');
    const handLayer = mkNode(root, 'hand');
    const fxLayer = mkNode(root, 'fx');

    let mode: Mode = { kind: 'idle' };
    let anim = false;
    let ended = false;
    const unitViews: Record<number, Node> = {};

    // ---------- 战场格子 ----------
    for (let side = 0; side <= 1; side++) {
        for (let lane = 0; lane < 3; lane++) {
            for (let row = 0; row < 2; row++) {
                const cell = mkSprite(boardLayer, '战场_格子地块', CELL_W, CELL_H, laneX(lane), rowY(side, row));
                setOpacity(cell, side === 0 ? 255 : 200);
                if (side === 0) {
                    cell.on(Node.EventType.TOUCH_END, () => onOwnCellClick(lane, row));
                } else {
                    cell.on(Node.EventType.TOUCH_END, () => onEnemyCellClick(lane, row));
                }
            }
        }
    }
    mkLabel(root, '—— 敌 方 ——', 18, C.dim, 470, 255);
    mkLabel(root, '—— 我 方 ——', 18, C.dim, 470, -90);

    // ---------- HUD ----------
    // 敌方英雄
    const ehPanel = mkPanel(hudLayer, 300, 170, -760, 400);
    mkSprite(ehPanel, enc.heroArt, 92, 92, -84, 8);
    mkLabel(ehPanel, enc.name, 20, C.text, 40, 40, true);
    const ehHp = mkSprite(ehPanel, '图标_血量红心', 40, 40, -10, -20);
    const ehHpLabel = mkLabel(ehHp, `${battle.enemyHeroHp}/${enc.heroHp}`, 24, Color.WHITE, 62, 0, true);
    mkLabel(ehPanel, '车道空虚时将直击你的英雄', 14, C.dim, 0, -64);
    // 我方英雄
    const phPanel = mkPanel(hudLayer, 300, 190, -760, -140);
    mkSprite(phPanel, '头像_玩家首领', 92, 92, -84, 16);
    mkLabel(phPanel, '驯兽师', 20, C.gold, 40, 52, true);
    const phHp = mkSprite(phPanel, '图标_血量红心', 40, 40, -10, -4);
    const phHpLabel = mkLabel(phHp, `${app.run.heroHp}/${app.run.heroMax}`, 24, Color.WHITE, 62, 0, true);
    const en = mkSprite(phPanel, '图标_费用水晶', 40, 40, -10, -52);
    const energyLabel = mkLabel(en, `${battle.energy}/${battle.energyCap}`, 24, new Color(140, 200, 255, 255), 62, 0, true);
    // 牌堆信息
    const pileLabel = mkLabel(hudLayer, '', 18, C.dim, -760, -280);
    // 回合数
    const roundLabel = mkLabel(hudLayer, `回合 ${battle.round}`, 30, C.text, 0, 495, true);
    // 敌方意图
    const intentPanel = mkPanel(hudLayer, 470, 240, 680, 390);
    const intentContent = mkNode(intentPanel, 'content');
    // 结束回合
    const endBtn = mkSprite(hudLayer, 'UI_回合结束按钮', 140, 140, 800, -60);
    mkLabel(endBtn, '结束回合', 20, C.text, 0, -86, true);
    endBtn.on(Node.EventType.TOUCH_END, () => {
        if (anim || ended || battle.over) return;
        clearMode();
        battle.endTurn();
        playEvents(battle.takeEvents());
    });
    // 提示条
    const hintLabel = mkLabel(hudLayer, '', 22, C.gold, 0, -320);
    // 信息面板
    const infoPanel = mkPanel(hudLayer, 440, 260, 690, -420);
    const infoContent = mkNode(infoPanel, 'content');

    // ---------- 渲染函数 ----------
    function cellPos(side: number, lane: number, row: number) {
        return { x: laneX(lane), y: rowY(side, row) };
    }

    function rebuildUnitView(u: Unit) {
        const old = unitViews[u.uid];
        if (old && old.isValid) { stopTweensIn(old); old.destroy(); }
        delete unitViews[u.uid];
        if (u.dead) return;
        const p = cellPos(u.side, u.lane, u.row);
        const v = buildUnit(unitLayer, u, p.x, p.y);
        unitViews[u.uid] = v;
        v.on(Node.EventType.TOUCH_END, () => onUnitClick(u.uid));
    }

    function renderAllUnits() {
        for (const k of Object.keys(unitViews)) {
            const v = unitViews[+k];
            if (v && v.isValid) { stopTweensIn(v); v.destroy(); }
            delete unitViews[+k];
        }
        for (const u of battle.units) if (!u.dead) rebuildUnitView(u);
    }

    function updateTerrain() {
        terrainLayer.destroyAllChildren();
        for (let side = 0 as 0 | 1; side <= 1; side++) {
            const ts = battle.terrain[side];
            for (let lane = 0; lane < 3; lane++) {
                const k = ts.lanes[lane];
                if (!k) continue;
                for (let row = 0; row < 2; row++) {
                    const o = mkSprite(terrainLayer, TERRAIN_ART[k], CELL_W - 8, CELL_H - 8, laneX(lane), rowY(side, row));
                    setOpacity(o, 120);
                }
            }
            for (let row = 0; row < 2; row++) {
                const k = ts.rows[row];
                if (!k) continue;
                for (let lane = 0; lane < 3; lane++) {
                    const o = mkSprite(terrainLayer, TERRAIN_ART[k], CELL_W - 8, CELL_H - 8, laneX(lane), rowY(side, row));
                    setOpacity(o, 120);
                }
            }
        }
    }

    function updateIntent() {
        intentContent.destroyAllChildren();
        mkLabel(intentContent, '敌方意图', 24, new Color(230, 150, 130, 255), 0, 88, true);
        const it = battle.getIntent();
        let y = 44;
        const laneName = ['左路', '中路', '右路'];
        const rowName = ['前排', '后排'];
        for (const d of it.deploys.slice(0, 3)) {
            mkSprite(intentContent, '图标_意图_将部署', 30, 30, -190, y);
            mkLabel(intentContent, `将部署 ${d.name} → ${laneName[d.lane]}${rowName[d.row]}`, 18, C.text, 10, y);
            y -= 40;
        }
        if (it.willFuse) {
            mkSprite(intentContent, '图标_意图_BOSS融合', 30, 30, -190, y);
            mkLabel(intentContent, 'BOSS 将融合它的随从！', 18, C.gold, 10, y, true);
            y -= 40;
        }
        mkSprite(intentContent, '图标_意图_将攻击', 30, 30, -190, y);
        mkLabel(intentContent, `${it.attackers} 个敌方随从将进攻`, 18, C.text, 10, y);
    }

    function updateHud() {
        setLabel(ehHpLabel, `${Math.max(0, battle.enemyHeroHp)}/${enc.heroHp}`);
        setLabel(phHpLabel, `${Math.max(0, app.run.heroHp)}/${app.run.heroMax}`);
        setLabel(energyLabel, `${battle.energy}/${battle.energyCap}`);
        setLabel(roundLabel, `回合 ${battle.round}${battle.round > 12 ? ' · 决战期!' : ''}`);
        setLabel(pileLabel, `牌库 ${battle.drawPile.length} · 弃牌 ${battle.discard.length}`);
    }

    function setInfo(title: string, lines: string[]) {
        infoContent.destroyAllChildren();
        mkLabel(infoContent, title, 24, C.gold, 0, 96, true);
        let y = 56;
        for (const ln of lines.slice(0, 5)) {
            mkLabel(infoContent, ln, 18, C.text, 0, y);
            y -= 36;
        }
    }
    setInfo('提示', ['点手牌选中 → 点我方空格部署', '点我方随从 → 选相邻随从融合', '点击敌方随从查看详情']);

    // ---------- 手牌 ----------
    const handCards: Record<number, Node> = {};
    function rebuildHand() {
        stopTweensIn(handLayer);
        handLayer.destroyAllChildren();
        for (const k of Object.keys(handCards)) delete handCards[+k];
        const hand = battle.hand;
        const n = hand.length;
        const spacing = Math.min(150, n > 1 ? 1100 / (n - 1) : 150);
        for (let i = 0; i < n; i++) {
            const c = hand[i];
            const x = (i - (n - 1) / 2) * spacing;
            const selected = (mode.kind === 'placing' || mode.kind === 'targeting') && (mode as any).iid === c.iid;
            const card = buildCard(handLayer, instToData(c), selected ? 0.86 : 0.72, x, selected ? -415 : -450);
            handCards[c.iid] = card;
            const affordable = battle.energy >= c.cost;
            if (!affordable) setGray(card, true);
            card.on(Node.EventType.TOUCH_END, () => onHandClick(c.iid));
        }
    }

    // ---------- 高亮 ----------
    function clearHl() {
        stopTweensIn(hlLayer);
        hlLayer.destroyAllChildren();
    }
    function hlCell(side: number, lane: number, row: number, color: Color, cb?: () => void) {
        const p = cellPos(side, lane, row);
        const h = mkRect(hlLayer, CELL_W - 10, CELL_H - 10, color, p.x, p.y);
        if (cb) h.on(Node.EventType.TOUCH_END, cb);
        const op = h.addComponent(UIOpacity);
        tween(op)
            .repeatForever(tween(op).to(0.5, { opacity: 90 }).to(0.5, { opacity: 200 }))
            .start();
    }

    function clearMode() {
        mode = { kind: 'idle' };
        clearHl();
        setLabel(hintLabel, '');
        rebuildHand();
    }

    // ---------- 交互 ----------
    function onHandClick(iid: number) {
        if (anim || ended || battle.over) return;
        const c = battle.hand.find(k => k.iid === iid);
        if (!c) return;
        if ((mode.kind === 'placing' || mode.kind === 'targeting') && (mode as any).iid === iid) {
            // 再点一次：无目标服务牌 = 使用；其余 = 取消
            if (mode.kind === 'targeting' && (mode as any).svc === 'none') {
                if (battle.playService(iid)) { clearMode(); playEvents(battle.takeEvents()); }
                return;
            }
            clearMode();
            showCardDetail(app, instToData(c));
            return;
        }
        clearMode();
        setInfo(c.name, [
            c.type === 'minion' ? `费用${c.cost} 攻${c.atk} 血${c.hp}` : `费用${c.cost} · 服务牌`,
            kwLines(c.kws), c.text,
        ]);
        if (battle.energy < c.cost) { setLabel(hintLabel, '能量不足'); return; }
        if (c.type === 'minion') {
            mode = { kind: 'placing', iid };
            setLabel(hintLabel, `部署「${c.name}」：点击我方发光空格（再点它一次看详情）`);
            for (let lane = 0; lane < 3; lane++) for (let row = 0; row < 2; row++) {
                if (!battle.unitAt(0, lane, row)) {
                    hlCell(0, lane, row, new Color(90, 220, 120, 150), () => onOwnCellClick(lane, row));
                }
            }
        } else {
            const svc = c.service!;
            if (svc === 'catalyst' || svc === 'holy_backrow') {
                mode = { kind: 'targeting', iid, svc: 'none' };
                setLabel(hintLabel, `再次点击「${c.name}」确认使用`);
            } else if (svc === 'inscribe_guard' || svc === 'inscribe_lifesteal') {
                mode = { kind: 'targeting', iid, svc };
                setLabel(hintLabel, `选择一个我方随从铭刻`);
                for (const u of battle.alive(0)) {
                    const uid = u.uid;
                    hlCell(0, u.lane, u.row, new Color(240, 200, 90, 130), () => onUnitClick(uid));
                }
            } else if (svc === 'lava_lane') {
                mode = { kind: 'targeting', iid, svc };
                setLabel(hintLabel, `选择一条敌方车道倾泻熔岩`);
                for (let lane = 0; lane < 3; lane++) for (let row = 0; row < 2; row++) {
                    hlCell(1, lane, row, new Color(230, 100, 60, 130), () => onEnemyCellClick(lane, row));
                }
            }
        }
        rebuildHand();
    }

    function onOwnCellClick(lane: number, row: number) {
        if (anim || ended || battle.over) return;
        if (mode.kind === 'placing') {
            const iid = mode.iid;
            if (battle.playMinion(iid, lane, row)) {
                clearMode();
                playEvents(battle.takeEvents());
            }
            return;
        }
        const u = battle.unitAt(0, lane, row);
        if (u) onUnitClick(u.uid);
    }

    function onEnemyCellClick(lane: number, row: number) {
        if (anim || ended || battle.over) return;
        if (mode.kind === 'targeting' && mode.svc === 'lava_lane') {
            const iid = mode.iid;
            if (battle.playService(iid, { lane })) {
                clearMode();
                playEvents(battle.takeEvents());
            }
            return;
        }
        const u = battle.unitAt(1, lane, row);
        if (u) onUnitClick(u.uid);
    }

    function onUnitClick(uid: number) {
        if (anim || ended || battle.over) return;
        const u = battle.unitBy(uid);
        if (!u) return;
        // 铭刻目标
        if (mode.kind === 'targeting' && (mode.svc === 'inscribe_guard' || mode.svc === 'inscribe_lifesteal')) {
            if (u.side !== 0) { setLabel(hintLabel, '只能铭刻我方随从'); return; }
            const iid = mode.iid;
            if (battle.playService(iid, { uid })) {
                clearMode();
                playEvents(battle.takeEvents());
            }
            return;
        }
        // 敌方随从：看详情
        if (u.side === 1) {
            showCardDetail(app, { name: u.name, cost: 0, atk: u.atk, hp: u.hp, kws: u.kws, artIds: u.artIds, type: 'minion', rarity: 0, text: '敌方随从' });
            return;
        }
        // 融合流程
        if (mode.kind === 'fusing') {
            const first = battle.unitBy(mode.uid);
            if (!first || first.uid === u.uid) { clearMode(); return; }
            if (battle.canFuse(first.uid, u.uid)) {
                const p = battle.fusePreview(first.uid, u.uid);
                showFuseConfirm(app, {
                    name: p.name, atk: p.atk, hp: p.hp, kws: p.kws, artIds: p.artIds,
                    costText: p.cost === 0 ? '催化剂生效：本次融合免费' : `消耗 ${p.cost} 点能量`,
                }, () => {
                    if (battle.fuse(first.uid, u.uid)) {
                        clearMode();
                        playEvents(battle.takeEvents());
                    }
                }, () => clearMode());
            }
            return;
        }
        clearMode();
        setInfo(u.name, [`攻${u.atk} 血${u.hp}/${u.maxHp}`, kwLines(u.kws)]);
        // 进入融合选择
        const candidates = battle.alive(0).filter(o => battle.canFuse(u.uid, o.uid));
        if (candidates.length > 0) {
            mode = { kind: 'fusing', uid: u.uid };
            hlCell(0, u.lane, u.row, new Color(240, 200, 90, 150));
            for (const o of candidates) {
                const ouid = o.uid;
                hlCell(0, o.lane, o.row, new Color(120, 230, 140, 150), () => onUnitClick(ouid));
            }
            setLabel(hintLabel, `融合「${u.name}」：点击相邻发光随从（消耗 ${battle.fuseCost()} 能量）`);
        } else {
            setLabel(hintLabel, battle.energy < battle.fuseCost() ? '能量不足，无法融合' : '没有可融合的相邻随从');
        }
    }

    // ---------- 特效 ----------
    function floatie(text: string, color: Color, x: number, y: number, size = 28) {
        const f = mkLabel(fxLayer, text, size, color, x, y, true);
        const op = f.addComponent(UIOpacity);
        tween(f).to(0.7, { position: new Vec3(x, y + 70, 0) }).start();
        tween(op).delay(0.25).to(0.5, { opacity: 0 }).call(() => f.destroy()).start();
    }

    function banner(text: string, color = C.gold) {
        const b = mkLabel(fxLayer, text, 44, color, 0, 90, true);
        const op = b.addComponent(UIOpacity);
        op.opacity = 0;
        tween(op).to(0.15, { opacity: 255 }).delay(0.45).to(0.25, { opacity: 0 }).call(() => b.destroy()).start();
    }

    function shake(strength = 10) {
        const orig = new Vec3(0, 0, 0);
        tween(root)
            .to(0.04, { position: new Vec3(strength, -strength * 0.6, 0) })
            .to(0.04, { position: new Vec3(-strength * 0.8, strength * 0.5, 0) })
            .to(0.04, { position: new Vec3(strength * 0.5, strength * 0.3, 0) })
            .to(0.05, { position: orig })
            .start();
    }

    function vortexAt(x: number, y: number) {
        const v = mkSprite(fxLayer, '特效_发光漩涡', 40, 40, x, y);
        const op = v.addComponent(UIOpacity);
        tween(v).to(0.55, { scale: new Vec3(5, 5, 1), angle: 280 }).start();
        tween(op).delay(0.35).to(0.35, { opacity: 0 }).call(() => v.destroy()).start();
    }

    function unitPos(uid: number): { x: number; y: number } {
        const v = unitViews[uid];
        if (v && v.isValid) return { x: v.position.x, y: v.position.y };
        for (const u of battle.units) if (u.uid === uid) return cellPos(u.side, u.lane, u.row);
        return { x: 0, y: 0 };
    }
    function heroPos(side: number) { return side === 0 ? { x: -760, y: -140 } : { x: -760, y: 400 }; }

    // ---------- 事件播放 ----------
    function playEvents(evs: Ev[]) {
        anim = true;
        setGray(endBtn, true);
        let i = 0;
        const step = () => {
            if (!root.isValid) return;
            if (i >= evs.length) {
                anim = false;
                setGray(endBtn, false);
                rebuildHand();
                updateHud();
                updateIntent();
                updateTerrain();
                if (battle.over && !ended) {
                    ended = true;
                    setTimeout(() => { if (root.isValid) app.onBattleEnd(battle.over === 'win', nodeId); }, 800);
                }
                return;
            }
            const e = evs[i++];
            const wait = handleEvent(e);
            setTimeout(step, wait);
        };
        step();
    }

    function findUnit(uid: number): Unit | null {
        for (const u of battle.units) if (u.uid === uid) return u;
        return null;
    }

    function handleEvent(e: Ev): number {
        switch (e.t) {
            case 'turnStart': {
                updateHud(); updateIntent(); rebuildHand();
                return 150;
            }
            case 'energy': updateHud(); return 0;
            case 'draw': return 0;
            case 'noDraw':
                if (e.reason === 'full') { toast(app, '手牌已满，无法抽牌'); return 250; }
                return 0;
            case 'reshuffle': toast(app, '弃牌堆洗回牌库'); return 250;
            case 'deploy': {
                const u = findUnit(e.uid);
                if (u) {
                    rebuildUnitView(u);
                    const v = unitViews[u.uid];
                    if (v) {
                        v.setScale(0.2, 0.2, 1);
                        tween(v).to(0.18, { scale: new Vec3(1, 1, 1) }).start();
                    }
                }
                updateHud();
                return 240;
            }
            case 'bcry': {
                const p = unitPos(e.uid);
                floatie('战吼！', C.gold, p.x, p.y + 30);
                return 300;
            }
            case 'strike': {
                const v = unitViews[e.uid];
                const from = unitPos(e.uid);
                const to = e.tKind === 'hero' ? heroPos(e.tSide) : unitPos(e.tUid);
                if (v && v.isValid) {
                    const dx = (to.x - from.x) * 0.3, dy = (to.y - from.y) * 0.3;
                    tween(v)
                        .to(0.1, { position: new Vec3(from.x + dx, from.y + dy, 0) })
                        .to(0.12, { position: new Vec3(from.x, from.y, 0) })
                        .start();
                }
                return 260;
            }
            case 'unitDmg': {
                const u = findUnit(e.uid);
                const p = unitPos(e.uid);
                floatie(`-${e.amount}`, C.red, p.x, p.y + 20);
                if (u && !u.dead) rebuildUnitView(u);
                return 240;
            }
            case 'unitHeal': {
                const u = findUnit(e.uid);
                const p = unitPos(e.uid);
                floatie(`+${e.amount}`, C.green, p.x, p.y + 20);
                if (u && !u.dead) rebuildUnitView(u);
                return 200;
            }
            case 'shieldPop': {
                const u = findUnit(e.uid);
                const p = unitPos(e.uid);
                floatie('圣盾抵挡！', C.gold, p.x, p.y + 20, 24);
                if (u && !u.dead) rebuildUnitView(u);
                return 280;
            }
            case 'thorns': {
                const p = unitPos(e.uid);
                floatie('荆棘反伤', new Color(150, 220, 120, 255), p.x, p.y + 20, 20);
                return 200;
            }
            case 'die': {
                const v = unitViews[e.uid];
                if (v && v.isValid) {
                    const op = v.getComponent(UIOpacity) || v.addComponent(UIOpacity);
                    // 缩放动画必须比"透明度+销毁"短，避免 tween 摸到已销毁节点
                    tween(v).to(0.2, { scale: new Vec3(0.3, 0.3, 1) }).start();
                    tween(op).to(0.25, { opacity: 0 }).call(() => { if (v.isValid) v.destroy(); }).start();
                    delete unitViews[e.uid];
                }
                return 300;
            }
            case 'reborn': {
                const u = findUnit(e.uid);
                if (u) {
                    rebuildUnitView(u);
                    const p = unitPos(e.uid);
                    floatie('复生！', C.gold, p.x, p.y + 30);
                }
                return 340;
            }
            case 'heroDmg': {
                const p = heroPos(e.side);
                floatie(`-${e.amount}`, C.red, p.x, p.y, 34);
                shake(e.side === 0 ? 12 : 7);
                updateHud();
                return 340;
            }
            case 'heroHeal': {
                const p = heroPos(e.side);
                floatie(`+${e.amount}`, C.green, p.x, p.y);
                updateHud();
                return 220;
            }
            case 'fuse': {
                const u = findUnit(e.uid);
                const p = u ? cellPos(u.side, u.lane, u.row) : { x: 0, y: 0 };
                // 两个源单位吸入中心
                for (const src of [e.aUid, e.bUid]) {
                    const v = unitViews[src];
                    if (v && v.isValid) {
                        const op = v.getComponent(UIOpacity) || v.addComponent(UIOpacity);
                        tween(v).to(0.26, { position: new Vec3(p.x, p.y, 0), scale: new Vec3(0.2, 0.2, 1) }).start();
                        tween(op).to(0.3, { opacity: 0 }).call(() => { if (v.isValid) v.destroy(); }).start();
                        delete unitViews[src];
                    }
                }
                vortexAt(p.x, p.y);
                shake(8);
                setTimeout(() => {
                    if (!root.isValid || !u) return;
                    rebuildUnitView(u);
                    const v = unitViews[u.uid];
                    if (v) {
                        v.setScale(0.2, 0.2, 1);
                        tween(v).to(0.22, { scale: new Vec3(1.15, 1.15, 1) }).to(0.1, { scale: new Vec3(1, 1, 1) }).start();
                    }
                }, 420);
                if (e.boss) banner('BOSS 融合了它的随从！', C.red);
                else banner('融合！');
                return 900;
            }
            case 'terrain': {
                updateTerrain();
                banner(`场地变化：${TERRAIN_NAME[e.kind]}`, C.blue);
                return 400;
            }
            case 'tick': return 100;
            case 'catalyst': banner('融合催化剂已激活'); return 450;
            case 'inscribe': {
                const u = findUnit(e.uid);
                if (u) rebuildUnitView(u);
                const p = unitPos(e.uid);
                floatie(`+${KW_NAME[e.kw as Kw]}`, C.blue, p.x, p.y + 30);
                return 320;
            }
            case 'enemyTurn': banner('—— 敌方回合 ——', new Color(230, 150, 130, 255)); return 600;
            case 'sudden': banner(`决战期！双方英雄 -${e.dmg}`, C.red); return 600;
            case 'end':
                banner(e.win ? '战 斗 胜 利 ！' : '英雄倒下了…', e.win ? C.gold : C.red);
                return 600;
            default: return 0;
        }
    }

    // ---------- 初始渲染 ----------
    renderAllUnits();
    rebuildHand();
    updateHud();
    updateIntent();
    updateTerrain();
    return root;
}
