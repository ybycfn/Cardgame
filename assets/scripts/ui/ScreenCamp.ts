// 营地屏：回血 / 免费融合 / 移除卡牌 / 出发
import { Color, Node } from 'cc';
import { App } from './GameRoot';
import { fuseCards } from '../core/DB';
import { RULES } from '../core/Types';
import { C, mkButton, mkFrameRect, mkLabel, mkNode, mkPanel, mkSprite, setGray, setLabel } from './UIFactory';
import { buildCard, instToData } from './CardView';
import { showCardDetail, showFuseConfirm, toast } from './Overlays';

type Mode = null | 'fuse' | 'remove';

export function buildScreenCamp(app: App, root: Node): Node {
    mkSprite(root, '营地_营地背景', 1920, 1080);
    const run = app.run;
    let mode: Mode = null;
    const picked: number[] = [];

    mkPanel(root, 1720, 96, 0, 480);
    mkLabel(root, '营 地 · 篝火旁的整备时刻', 34, C.gold, -560, 480, true);
    const hpLabel = mkLabel(root, `英雄血量 ${run.heroHp}/${run.heroMax}`, 26, C.text, 240, 480, true);
    const hint = mkLabel(root, '每项整备只能进行一次', 22, C.dim, 0, 386);

    const btnHeal = mkButton(root, run.campHealUsed ? '已休息' : `篝火休息 +${RULES.campHeal}血`, 300, 76, () => {
        if (run.campHealUsed) return;
        run.campHeal();
        toast(app, `回复了生命，当前 ${run.heroHp}/${run.heroMax}`);
        app.showCamp();
    }, -560, 300);
    if (run.campHealUsed) setGray(btnHeal, true);

    const btnFuse = mkButton(root, run.campFuseUsed ? '已融合' : '融合工坊（免费）', 300, 76, () => {
        if (run.campFuseUsed) return;
        mode = mode === 'fuse' ? null : 'fuse';
        picked.length = 0;
        setHint();
        refreshMarks();
    }, -200, 300);
    if (run.campFuseUsed) setGray(btnFuse, true);

    const btnRemove = mkButton(root, run.campRemoveUsed ? '已精简' : '精简卡组（移除1张）', 320, 76, () => {
        if (run.campRemoveUsed) return;
        mode = mode === 'remove' ? null : 'remove';
        picked.length = 0;
        setHint();
        refreshMarks();
    }, 170, 300);
    if (run.campRemoveUsed) setGray(btnRemove, true);

    mkButton(root, '整备完毕，出发 →', 320, 76, () => app.showMap(), 560, 300);

    function setHint() {
        const t = mode === 'fuse' ? '融合工坊：点选两张随从卡，合成一张更强的卡（卡组 -1）'
            : mode === 'remove' ? '精简卡组：点选一张要移除的卡'
                : '每项整备只能进行一次';
        setLabel(hint, t);
    }

    // 卡组网格
    const gridRoot = mkNode(root, 'grid', 0, -110);
    const marks: Record<number, Node> = {};
    function buildGrid() {
        gridRoot.destroyAllChildren();
        const deck = run.deck;
        for (let i = 0; i < deck.length; i++) {
            const c = deck[i];
            const col = i % 8, row = Math.floor(i / 8);
            const x = (col - 3.5) * 190, y = 80 - row * 240;
            const card = buildCard(gridRoot, instToData(c), 0.82, x, y);
            card.on(Node.EventType.TOUCH_END, () => onCardClick(c.iid));
            marks[c.iid] = card;
        }
    }
    function refreshMarks() {
        for (const iid of Object.keys(marks)) {
            const card = marks[+iid];
            if (!card || !card.isValid) continue;
            const old = card.getChildByName('pickMark');
            if (old) old.destroy();
            if (picked.indexOf(+iid) >= 0) {
                const m = mkFrameRect(card, 206, 286, new Color(240, 200, 90, 255), 8);
                m.name = 'pickMark';
            }
        }
    }

    function onCardClick(iid: number) {
        const c = run.deck.find(k => k.iid === iid);
        if (!c) return;
        if (mode === null) { showCardDetail(app, instToData(c)); return; }
        if (mode === 'fuse' && c.type !== 'minion') { toast(app, '只能融合随从卡'); return; }
        const at = picked.indexOf(iid);
        if (at >= 0) { picked.splice(at, 1); refreshMarks(); return; }
        picked.push(iid);
        refreshMarks();
        if (mode === 'remove' && picked.length === 1) {
            showRemoveConfirm();
        } else if (mode === 'fuse' && picked.length === 2) {
            const a = run.deck.find(k => k.iid === picked[0])!;
            const b = run.deck.find(k => k.iid === picked[1])!;
            const preview = fuseCards(a, b, 0); // 仅预览用
            showFuseConfirm(app, {
                name: preview.name, atk: preview.atk, hp: preview.hp, kws: preview.kws,
                artIds: preview.artIds, costText: '营地融合：免费',
            }, () => {
                const product = run.campFuse(picked[0], picked[1]);
                if (product) toast(app, `融合成功！获得「${product.name}」`);
                app.showCamp();
            }, () => { picked.length = 0; refreshMarks(); });
        }
    }

    function showRemoveConfirm() {
        const c = run.deck.find(k => k.iid === picked[0])!;
        const layer = mkNode(app.layerPopup, 'removeConfirm');
        const panel = mkPanel(layer, 560, 300);
        mkLabel(panel, `移除「${c.name}」？`, 30, C.text, 0, 60, true);
        mkButton(panel, '确认移除', 180, 64, () => {
            run.removeCard(c.iid);
            run.campRemoveUsed = true;
            layer.destroy();
            toast(app, `已移除「${c.name}」`);
            app.showCamp();
        }, -110, -60);
        mkButton(panel, '取消', 150, 64, () => {
            layer.destroy();
            picked.length = 0;
            refreshMarks();
        }, 110, -60);
    }

    buildGrid();
    return root;
}
