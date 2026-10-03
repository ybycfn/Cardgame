// 地图屏：分支节点图 + 顶栏状态 + 卡组查看
import { Color, Graphics, Node, UITransform, tween, Vec3 } from 'cc';
import { App } from './GameRoot';
import { MAP_NODES, nodeBy } from '../core/Run';
import { C, mkBlocker, mkButton, mkLabel, mkNode, mkPanel, mkSprite, setGray } from './UIFactory';
import { buildCard, instToData } from './CardView';
import { showCardDetail } from './Overlays';

const NODE_ICON: Record<string, string> = {
    start: '地图_节点_起点', battle: '地图_节点_战斗', camp: '地图_节点_营地', boss: '地图_节点_BOSS',
};

export function buildScreenMap(app: App, root: Node): Node {
    mkSprite(root, '地图_地图背景', 1920, 1080);

    // 路径连线
    const lineNode = mkNode(root, 'lines');
    lineNode.addComponent(UITransform).setContentSize(10, 10);
    const g = lineNode.addComponent(Graphics);
    g.strokeColor = new Color(120, 90, 60, 200);
    g.lineWidth = 6;
    for (const n of MAP_NODES) {
        for (const nx of n.next) {
            const b = nodeBy(nx);
            g.moveTo(n.x, n.y);
            g.lineTo(b.x, b.y);
        }
    }
    g.stroke();

    const nexts = app.run.nextNodes().map(n => n.id);
    for (const n of MAP_NODES) {
        const icon = mkSprite(root, NODE_ICON[n.kind], 96, 96, n.x, n.y);
        mkLabel(root, n.label, 20, C.text, n.x, n.y - 66, true);
        const isNext = nexts.indexOf(n.id) >= 0;
        const isCleared = app.run.cleared.indexOf(n.id) >= 0;
        if (isNext) {
            tween(icon)
                .repeatForever(tween(icon)
                    .to(0.6, { scale: new Vec3(1.15, 1.15, 1) })
                    .to(0.6, { scale: new Vec3(1, 1, 1) }))
                .start();
            icon.on(Node.EventType.TOUCH_END, () => {
                app.run.moveTo(n.id);
                if (n.kind === 'camp') app.showCamp();
                else app.showBattle(n.id);
            });
        } else if (!isCleared) {
            setGray(icon, true);
        }
        if (n.id === app.run.currentNode) {
            mkSprite(root, '地图_标记_当前位置', 56, 56, n.x, n.y + 62);
        }
    }

    // 顶栏
    const bar = mkPanel(root, 640, 84, 0, 486);
    const hp = mkSprite(bar, '图标_血量红心', 44, 44, -240, 0);
    mkLabel(hp, `${app.run.heroHp}/${app.run.heroMax}`, 24, Color.WHITE, 54, 0, true);
    mkLabel(bar, `卡组 ${app.run.deck.length} 张`, 24, C.text, 30, 0, true);
    mkButton(bar, '查看卡组', 170, 56, () => showDeck(app), 210, 0, 22);

    mkLabel(root, '选择发光的节点前进', 24, C.dim, 0, -500);
    return root;
}

function showDeck(app: App) {
    const layer = mkNode(app.layerPopup, 'deckView');
    mkBlocker(layer, 200, () => layer.destroy());
    mkPanel(layer, 1500, 900);
    mkLabel(layer, `我的卡组（${app.run.deck.length} 张）— 点击卡牌看详情`, 30, C.gold, 0, 400, true);
    const deck = app.run.deck;
    for (let i = 0; i < deck.length; i++) {
        const col = i % 8, row = Math.floor(i / 8);
        const x = (col - 3.5) * 172, y = 190 - row * 250;
        const card = buildCard(layer, instToData(deck[i]), 0.8, x, y);
        const c = deck[i];
        card.on(Node.EventType.TOUCH_END, () => showCardDetail(app, instToData(c)));
    }
    mkButton(layer, '关闭', 160, 60, () => layer.destroy(), 0, -400);
}
