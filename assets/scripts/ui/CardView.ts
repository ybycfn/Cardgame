// 卡牌与单位的可视化构建
import { Color, Node, UITransform } from 'cc';
import { CardInst, KW_NAME, Kw, Unit } from '../core/Types';
import { C, KW_ICON, RARITY_COLOR, mkArt, mkFrameRect, mkLabel, mkNode, mkSprite } from './UIFactory';

export interface CardData {
    name: string; cost: number; atk: number; hp: number;
    kws: Kw[]; artIds: string[]; type: 'minion' | 'service';
    rarity: number; text: string; iid?: number;
}

export function instToData(c: CardInst): CardData {
    return { name: c.name, cost: c.cost, atk: c.atk, hp: c.hp, kws: c.kws, artIds: c.artIds, type: c.type, rarity: c.rarity, text: c.text, iid: c.iid };
}

// 基准卡尺寸 200x280，scale 控制显示大小
export const CARD_W = 200;
export const CARD_H = 280;

export function buildCard(parent: Node, d: CardData, scale: number, x = 0, y = 0): Node {
    const card = mkNode(parent, 'card', x, y);
    // 挂点击监听的节点必须有 UITransform，否则指针分发器直接崩溃
    card.addComponent(UITransform).setContentSize(CARD_W, CARD_H);
    card.setScale(scale, scale, 1);
    mkArt(card, d.artIds, 150, 0, 42);
    mkSprite(card, d.type === 'minion' ? '卡框_随从卡框' : '卡框_服务牌卡框', CARD_W, CARD_H);
    mkFrameRect(card, CARD_W - 6, CARD_H - 6, RARITY_COLOR[d.rarity] || RARITY_COLOR[0], 3);
    // 费用
    const cost = mkSprite(card, '图标_费用水晶', 42, 42, -80, 120);
    mkLabel(cost, String(d.cost), 24, Color.WHITE, 0, 0, true);
    // 名称
    mkLabel(card, d.name, 20, C.text, 0, -48, true);
    // 词条图标
    const kws = d.kws || [];
    for (let i = 0; i < kws.length; i++) {
        const kx = (i - (kws.length - 1) / 2) * 34;
        mkSprite(card, KW_ICON[kws[i]], 30, 30, kx, -82);
    }
    if (d.type === 'minion') {
        const a = mkSprite(card, '图标_攻击兽爪', 40, 40, -70, -118);
        mkLabel(a, String(d.atk), 24, Color.WHITE, 12, 0, true);
        const h = mkSprite(card, '图标_血量红心', 40, 40, 58, -118);
        mkLabel(h, String(d.hp), 24, Color.WHITE, 12, 0, true);
    }
    return card;
}

// 战场单位视图（放进 210x140 的格子）
export function buildUnit(parent: Node, u: Unit, x = 0, y = 0): Node {
    const n = mkNode(parent, 'unit_' + u.uid, x, y);
    n.addComponent(UITransform).setContentSize(200, 130);
    mkArt(n, u.artIds, 96, 0, 10);
    mkLabel(n, u.name, 16, u.side === 0 ? C.gold : new Color(220, 160, 160, 255), 0, 62, true);
    // 词条小图标
    const shows = u.kws.filter(k => k !== Kw.Shield || u.shieldOn);
    for (let i = 0; i < shows.length; i++) {
        const kx = (i - (shows.length - 1) / 2) * 24;
        mkSprite(n, KW_ICON[shows[i]], 22, 22, kx, -38);
    }
    const a = mkSprite(n, '图标_攻击兽爪', 34, 34, -66, -48);
    const al = mkLabel(a, String(u.atk), 22, Color.WHITE, 10, 0, true);
    al.name = 'atkLabel';
    const h = mkSprite(n, '图标_血量红心', 34, 34, 52, -48);
    const hl = mkLabel(h, String(u.hp), 22, u.hp < u.maxHp ? C.red : Color.WHITE, 10, 0, true);
    hl.name = 'hpLabel';
    return n;
}

export function kwLines(kws: Kw[]): string {
    if (!kws || kws.length === 0) return '（无词条）';
    return kws.map(k => '【' + KW_NAME[k] + '】').join(' ');
}
