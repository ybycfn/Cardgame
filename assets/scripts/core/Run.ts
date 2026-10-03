// 一局 run 的状态：卡组、英雄血、地图进度、营地
import { CardInst, RULES } from './Types';
import { ENCOUNTERS, STARTING_DECK, fuseCards, makeInst } from './DB';

export interface MapNode {
    id: string;
    kind: 'start' | 'battle' | 'camp' | 'boss';
    encId?: string;
    label: string;
    // 地图 UI 坐标（设计分辨率 1920x1080，中心原点）
    x: number;
    y: number;
    next: string[];
}

// 固定 demo 地图：起点 → 战1 → 战2 → (3A|3B) → 营地 → BOSS
export const MAP_NODES: MapNode[] = [
    { id: 'start', kind: 'start', label: '起点', x: -740, y: -330, next: ['b1'] },
    { id: 'b1', kind: 'battle', encId: 'b1', label: '战斗·哥布林巡逻队', x: -450, y: -140, next: ['b2'] },
    { id: 'b2', kind: 'battle', encId: 'b2', label: '战斗·石像守卫', x: -160, y: 40, next: ['b3a', 'b3b'] },
    { id: 'b3a', kind: 'battle', encId: 'b3a', label: '战斗·狼群', x: 140, y: 210, next: ['camp'] },
    { id: 'b3b', kind: 'battle', encId: 'b3b', label: '战斗·毒巢', x: 190, y: -120, next: ['camp'] },
    { id: 'camp', kind: 'camp', label: '营地', x: 470, y: 60, next: ['boss'] },
    { id: 'boss', kind: 'boss', encId: 'boss', label: 'BOSS·融合暴君', x: 740, y: 230, next: [] },
];

export function nodeBy(id: string): MapNode {
    return MAP_NODES.find(n => n.id === id)!;
}

export class Run {
    deck: CardInst[] = [];
    heroHp = RULES.heroMaxHp;
    heroMax = RULES.heroMaxHp;
    currentNode = 'start';
    cleared: string[] = ['start'];
    campHealUsed = false;
    campFuseUsed = false;
    campRemoveUsed = false;

    constructor() {
        for (const id of STARTING_DECK) this.deck.push(makeInst(id));
    }

    nextNodes(): MapNode[] {
        return nodeBy(this.currentNode).next.map(nodeBy);
    }

    moveTo(id: string) {
        this.currentNode = id;
        if (this.cleared.indexOf(id) < 0) this.cleared.push(id);
    }

    encounterOf(id: string) {
        const n = nodeBy(id);
        return ENCOUNTERS[n.encId!];
    }

    addCard(defId: string) {
        this.deck.push(makeInst(defId));
    }

    removeCard(iid: number): boolean {
        const i = this.deck.findIndex(c => c.iid === iid);
        if (i < 0) return false;
        this.deck.splice(i, 1);
        return true;
    }

    // 营地：回血
    campHeal() {
        if (this.campHealUsed) return;
        this.campHealUsed = true;
        this.heroHp = Math.min(this.heroMax, this.heroHp + RULES.campHeal);
    }

    // 营地：免费融合两张随从卡
    campFuse(iidA: number, iidB: number): CardInst | null {
        if (this.campFuseUsed) return null;
        const a = this.deck.find(c => c.iid === iidA);
        const b = this.deck.find(c => c.iid === iidB);
        if (!a || !b || a === b || a.type !== 'minion' || b.type !== 'minion') return null;
        const product = fuseCards(a, b, 0);
        this.deck.splice(this.deck.indexOf(a), 1);
        this.deck.splice(this.deck.indexOf(b), 1);
        this.deck.push(product);
        this.campFuseUsed = true;
        return product;
    }
}
