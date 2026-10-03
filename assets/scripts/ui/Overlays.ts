// 通用弹层：三选一奖励 / 卡牌详情 / 融合预览 / 结算
import { Color, Node } from 'cc';
import { App } from './GameRoot';
import { KW_DESC, KW_NAME, Kw } from '../core/Types';
import { rollRewards } from '../core/DB';
import { C, KW_ICON, RARITY_COLOR, RARITY_NAME, mkBlocker, mkButton, mkLabel, mkNode, mkPanel, mkSprite } from './UIFactory';
import { CardData, buildCard } from './CardView';

export function showRewardOverlay(app: App, done: () => void) {
    const layer = mkNode(app.layerPopup, 'reward');
    mkBlocker(layer, 200);
    mkPanel(layer, 1100, 700);
    mkLabel(layer, '战利品 · 三选一', 40, C.gold, 0, 280, true);
    const picks = rollRewards(3);
    for (let i = 0; i < picks.length; i++) {
        const d = picks[i];
        const data: CardData = {
            name: d.name, cost: d.cost, atk: d.atk || 0, hp: d.hp || 0,
            kws: d.kws || [], artIds: [d.art], type: d.type, rarity: d.rarity, text: d.text || '',
        };
        const card = buildCard(layer, data, 1.15, (i - 1) * 320, 20);
        mkLabel(layer, RARITY_NAME[d.rarity], 22, RARITY_COLOR[d.rarity], (i - 1) * 320, -160);
        card.on(Node.EventType.TOUCH_END, () => {
            app.run.addCard(d.id);
            layer.destroy();
            done();
        });
    }
    mkButton(layer, '跳过奖励', 180, 60, () => { layer.destroy(); done(); }, 0, -280, 24);
}

export function showCardDetail(app: App, d: CardData) {
    const layer = mkNode(app.layerPopup, 'detail');
    mkBlocker(layer, 170, () => layer.destroy());
    mkPanel(layer, 900, 640);
    buildCard(layer, d, 1.5, -240, 0);
    mkLabel(layer, d.name, 36, C.gold, 160, 240, true);
    if (d.type === 'minion') {
        mkLabel(layer, `费用 ${d.cost} · 攻击 ${d.atk} · 血量 ${d.hp}`, 26, C.text, 160, 180);
    } else {
        mkLabel(layer, `费用 ${d.cost} · 服务牌`, 26, C.text, 160, 180);
    }
    let y = 110;
    for (const k of d.kws || []) {
        mkSprite(layer, KW_ICON[k], 36, 36, 20, y);
        mkLabel(layer, `【${KW_NAME[k]}】${KW_DESC[k]}`, 20, C.text, 230, y);
        y -= 52;
    }
    if (d.text) mkLabel(layer, d.text, 20, C.dim, 160, y - 20);
    mkLabel(layer, '（点击空白处关闭）', 18, C.dim, 160, -260);
}

export interface FusePreviewData {
    name: string; atk: number; hp: number; kws: Kw[]; artIds: string[];
    costText: string;
}

export function showFuseConfirm(app: App, p: FusePreviewData, onConfirm: () => void, onCancel: () => void) {
    const layer = mkNode(app.layerPopup, 'fusePreview');
    mkBlocker(layer, 200);
    mkPanel(layer, 760, 560);
    mkLabel(layer, '融 合 预 览', 36, C.gold, 0, 220, true);
    const data: CardData = { name: p.name, cost: 0, atk: p.atk, hp: p.hp, kws: p.kws, artIds: p.artIds, type: 'minion', rarity: 2, text: '' };
    buildCard(layer, data, 1.1, -180, -10);
    mkLabel(layer, `产物：${p.name}`, 28, C.text, 150, 90, true);
    mkLabel(layer, `攻击 ${p.atk} / 血量 ${p.hp}`, 24, C.text, 150, 40);
    const kwText = p.kws.length ? p.kws.map(k => KW_NAME[k]).join('、') : '无';
    mkLabel(layer, `词条：${kwText}`, 22, C.blue, 150, -10);
    mkLabel(layer, p.costText, 22, C.red, 150, -60);
    mkButton(layer, '确认融合', 200, 66, () => { layer.destroy(); onConfirm(); }, -130, -210);
    mkButton(layer, '取消', 160, 66, () => { layer.destroy(); onCancel(); }, 120, -210);
}

export function showResultOverlay(app: App, win: boolean) {
    const layer = mkNode(app.layerPopup, 'result');
    mkBlocker(layer, 235);
    mkSprite(layer, win ? '结算_胜利插图' : '结算_失败插图', 1080, 720, 0, 60);
    mkLabel(layer, win ? '旅 途 胜 利' : '英雄倒下了…', 56, win ? C.gold : C.red, 0, -300, true);
    mkLabel(layer, win ? '融合暴君已被击败，你的战队走完了这段旅途。' : '失败不是终点——牌池与经验都会留下（demo 中先重新出发）。',
        24, C.text, 0, -360);
    mkButton(layer, '再来一局', 220, 70, () => app.newRun(), 0, -440);
}

export function toast(app: App, msg: string, y = -260) {
    const layer = mkNode(app.layerPopup, 'toast');
    const bg = mkPanel(layer, Math.max(300, msg.length * 26 + 80), 60, 0, y);
    mkLabel(bg, msg, 24, C.gold, 0, 0, true);
    setTimeout(() => { if (layer.isValid) layer.destroy(); }, 1200);
}
