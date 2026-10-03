// 资源清单 + UI 构建工具
import { Color, Graphics, Label, Layers, Mask, Node, Sprite, SpriteFrame, Tween, UIOpacity, UITransform, resources } from 'cc';

const P0 = [
    '我方_01_松鼠斥候', '我方_02_腐尸鸦', '我方_03_石甲龟', '我方_04_野狼', '我方_05_圣盾甲虫',
    '我方_06_疾风隼', '我方_07_吸血蝠', '我方_08_荆棘熊', '我方_09_双头蛇', '我方_10_幼龙',
    '敌方_11_哥布林杂兵', '敌方_12_石像守卫', '敌方_13_疾风狼', '敌方_14_毒蛛', '敌方_15_恶魔爪牙', '敌方_16_BOSS_融合暴君',
];
const P1P2 = [
    'UI_回合结束按钮', 'UI_面板底板', 'UI_通用按钮',
    '地图_标记_当前位置', '地图_地图背景', '地图_节点_BOSS', '地图_节点_起点', '地图_节点_营地', '地图_节点_战斗',
    '服务牌_17_融合催化剂', '服务牌_18_铭刻守卫', '服务牌_19_铭刻吸血', '服务牌_20_熔岩倾泻', '服务牌_21_圣光洗礼',
    '结算_胜利插图', '结算_失败插图',
    '卡背_融合双兽', '卡框_服务牌卡框', '卡框_随从卡框',
    '特效_发光漩涡', '头像_玩家首领',
    '图标_词条_分叉攻击', '图标_词条_风怒', '图标_词条_复生', '图标_词条_圣盾',
    '图标_词条_守卫', '图标_词条_亡语', '图标_词条_吸血', '图标_词条_战吼',
    '图标_费用水晶', '图标_攻击兽爪', '图标_血量红心',
    '图标_意图_BOSS融合', '图标_意图_将部署', '图标_意图_将攻击',
    '营地_营地背景', '战场_背景_BOSS', '战场_背景_普通',
    '战场_地形_荆棘', '战场_地形_熔岩', '战场_地形_圣光', '战场_格子地块',
];

export const KW_ICON: Record<string, string> = {
    guard: '图标_词条_守卫', battlecry: '图标_词条_战吼', deathrattle: '图标_词条_亡语',
    shield: '图标_词条_圣盾', lifesteal: '图标_词条_吸血', reborn: '图标_词条_复生',
    windfury: '图标_词条_风怒', fork: '图标_词条_分叉攻击',
};
export const TERRAIN_ART: Record<string, string> = {
    lava: '战场_地形_熔岩', thorns: '战场_地形_荆棘', holy: '战场_地形_圣光',
};

const frames: Record<string, SpriteFrame> = {};
export function frame(name: string): SpriteFrame | null {
    return frames[name] || null;
}

export function loadAllArt(onProgress: (done: number, total: number) => void, onDone: () => void) {
    const entries: { name: string; path: string }[] = [];
    for (const n of P0) entries.push({ name: n, path: `art/P0/${n}/spriteFrame` });
    for (const n of P1P2) entries.push({ name: n, path: `art/P1P2/${n}/spriteFrame` });
    let done = 0;
    for (const e of entries) {
        resources.load(e.path, SpriteFrame, (err, sf) => {
            if (err) console.error('[美术资源加载失败]', e.path, err.message);
            else frames[e.name] = sf!;
            done++;
            onProgress(done, entries.length);
            if (done === entries.length) onDone();
        });
    }
}

// 停掉子树上所有 tween（节点与组件），必须在销毁动画中的容器前调用，
// 否则 tween 会继续写已销毁节点的属性导致主循环报错
export function stopTweensIn(root: Node) {
    if (!root || !root.isValid) return;
    root.walk(n => {
        Tween.stopAllByTarget(n);
        for (const comp of n.components) Tween.stopAllByTarget(comp);
    });
}

// ---------------- 节点工具 ----------------
export function mkNode(parent: Node, name = 'node', x = 0, y = 0): Node {
    const n = new Node(name);
    n.layer = Layers.Enum.UI_2D;
    parent.addChild(n);
    n.setPosition(x, y);
    return n;
}

export function mkSprite(parent: Node, frameName: string, w: number, h: number, x = 0, y = 0): Node {
    const n = mkNode(parent, 's_' + frameName, x, y);
    const sp = n.addComponent(Sprite);
    sp.sizeMode = Sprite.SizeMode.CUSTOM;
    const f = frame(frameName);
    if (f) sp.spriteFrame = f;
    n.getComponent(UITransform)!.setContentSize(w, h);
    return n;
}

export function mkLabel(parent: Node, text: string, size: number, color = new Color(235, 228, 210, 255), x = 0, y = 0, bold = false): Node {
    const n = mkNode(parent, 'label', x, y);
    const lb = n.addComponent(Label);
    lb.string = text;
    lb.fontSize = size;
    lb.lineHeight = Math.round(size * 1.25);
    lb.color = color;
    lb.isBold = bold;
    return n;
}

export function setLabel(n: Node, text: string) {
    const lb = n.getComponent(Label);
    if (lb) lb.string = text;
}

export function mkRect(parent: Node, w: number, h: number, color: Color, x = 0, y = 0): Node {
    const n = mkNode(parent, 'rect', x, y);
    n.getComponent(UITransform) || n.addComponent(UITransform);
    n.getComponent(UITransform)!.setContentSize(w, h);
    const g = n.addComponent(Graphics);
    g.fillColor = color;
    g.rect(-w / 2, -h / 2, w, h);
    g.fill();
    return n;
}

export function mkFrameRect(parent: Node, w: number, h: number, color: Color, width = 4, x = 0, y = 0): Node {
    const n = mkNode(parent, 'frameRect', x, y);
    n.addComponent(UITransform).setContentSize(w, h);
    const g = n.addComponent(Graphics);
    g.strokeColor = color;
    g.lineWidth = width;
    g.rect(-w / 2, -h / 2, w, h);
    g.stroke();
    return n;
}

export function mkButton(parent: Node, text: string, w: number, h: number, cb: () => void, x = 0, y = 0, fontSize = 26): Node {
    const n = mkSprite(parent, 'UI_通用按钮', w, h, x, y);
    n.name = 'btn_' + text;
    mkLabel(n, text, fontSize, new Color(245, 238, 220, 255), 0, 0, true);
    n.on(Node.EventType.TOUCH_END, () => cb());
    return n;
}

export function mkPanel(parent: Node, w: number, h: number, x = 0, y = 0): Node {
    return mkSprite(parent, 'UI_面板底板', w, h, x, y);
}

export function setOpacity(n: Node, v: number) {
    let op = n.getComponent(UIOpacity);
    if (!op) op = n.addComponent(UIOpacity);
    op.opacity = v;
}

export function setGray(n: Node, gray: boolean) {
    const sp = n.getComponent(Sprite);
    if (sp) sp.color = gray ? new Color(110, 110, 110, 255) : Color.WHITE;
}

// 全屏点击拦截层（弹窗底）
export function mkBlocker(parent: Node, opacity = 160, onClick?: () => void): Node {
    const n = mkRect(parent, 2200, 1300, new Color(0, 0, 0, opacity));
    n.name = 'blocker';
    n.on(Node.EventType.TOUCH_END, () => { if (onClick) onClick(); });
    return n;
}

// 艺术图：单图直接放；双图（融合体）左右分屏
export function mkArt(parent: Node, artIds: string[], size: number, x = 0, y = 0): Node {
    const holder = mkNode(parent, 'art', x, y);
    holder.addComponent(UITransform).setContentSize(size, size);
    if (artIds.length <= 1) {
        mkSprite(holder, artIds[0], size, size);
        return holder;
    }
    const half = size / 2;
    const mkHalf = (art: string, dir: -1 | 1) => {
        const m = mkNode(holder, 'half', dir * half / 2, 0);
        m.addComponent(UITransform).setContentSize(half, size);
        m.addComponent(Mask);
        mkSprite(m, art, size, size, -dir * half / 2, 0);
    };
    mkHalf(artIds[0], -1);
    mkHalf(artIds[1], 1);
    return holder;
}

export const C = {
    text: new Color(235, 228, 210, 255),
    dim: new Color(160, 150, 130, 255),
    red: new Color(230, 80, 70, 255),
    green: new Color(120, 220, 120, 255),
    gold: new Color(240, 200, 90, 255),
    blue: new Color(120, 180, 240, 255),
    dark: new Color(20, 16, 14, 230),
};

export const RARITY_COLOR = [new Color(170, 170, 170, 255), new Color(120, 180, 240, 255), new Color(240, 200, 90, 255)];
export const RARITY_NAME = ['常见', '罕见', '稀有'];
