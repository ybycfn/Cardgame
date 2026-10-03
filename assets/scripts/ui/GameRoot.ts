// 游戏入口组件：自建 Canvas/相机、加载资源、屏幕切换与流程控制
import { _decorator, Camera, Canvas, Color, Component, Layers, Node, ResolutionPolicy, director, view } from 'cc';
import { EDITOR } from 'cc/env';
import { Run, nodeBy } from '../core/Run';
import { C, loadAllArt, mkLabel, mkNode, setLabel, stopTweensIn } from './UIFactory';
import { buildScreenMap } from './ScreenMap';
import { buildScreenBattle } from './ScreenBattle';
import { buildScreenCamp } from './ScreenCamp';
import { showResultOverlay, showRewardOverlay } from './Overlays';

const { ccclass } = _decorator;

export interface App {
    layerPopup: Node;
    run: Run;
    showMap(): void;
    showBattle(nodeId: string): void;
    showCamp(): void;
    onBattleEnd(win: boolean, nodeId: string): void;
    newRun(): void;
}

@ccclass('GameRoot')
export class GameRoot extends Component implements App {
    layerScreen: Node = null!;
    layerPopup: Node = null!;
    run: Run = null!;
    private canvasNode: Node = null!;

    onLoad() {
        if (!EDITOR) {
            // SHOW_ALL：任何窗口比例都完整显示 1920x1080，多余部分留黑边，永不裁切
            view.setDesignResolutionSize(1920, 1080, ResolutionPolicy.SHOW_ALL);
        }
        const scene = director.getScene()!;
        // 关掉场景里已有的相机，防止叠渲染
        scene.walk(n => {
            const cam = n.getComponent(Camera);
            if (cam) n.active = false;
        });
        this.canvasNode = new Node('UICanvas');
        this.canvasNode.layer = Layers.Enum.UI_2D;
        scene.addChild(this.canvasNode);
        const camNode = new Node('UICam');
        camNode.layer = Layers.Enum.UI_2D;
        this.canvasNode.addChild(camNode);
        camNode.setPosition(0, 0, 1000);
        const cam = camNode.addComponent(Camera);
        cam.projection = Camera.ProjectionType.ORTHO;
        cam.orthoHeight = 540;
        cam.clearFlags = Camera.ClearFlag.SOLID_COLOR;
        cam.clearColor = new Color(10, 8, 12, 255);
        cam.visibility = Layers.BitMask.UI_2D;
        const canvas = this.canvasNode.addComponent(Canvas);
        canvas.cameraComponent = cam;

        this.layerScreen = mkNode(this.canvasNode, 'layerScreen');
        this.layerPopup = mkNode(this.canvasNode, 'layerPopup');

        const loading = mkLabel(this.layerScreen, '加载中… 0%', 40, C.text);
        loadAllArt(
            (done, total) => setLabel(loading, `加载中… ${Math.round(done / total * 100)}%`),
            () => {
                this.newRun();
            },
        );
    }

    newRun() {
        this.run = new Run();
        this.showMap();
    }

    private switchScreen(builder: (app: App) => Node) {
        stopTweensIn(this.layerScreen);
        stopTweensIn(this.layerPopup);
        this.layerScreen.destroyAllChildren();
        this.layerPopup.destroyAllChildren();
        builder(this);
    }

    showMap() {
        this.switchScreen(app => buildScreenMap(app, mkNode(this.layerScreen, 'map')));
    }

    showBattle(nodeId: string) {
        this.switchScreen(app => buildScreenBattle(app, mkNode(this.layerScreen, 'battle'), nodeId));
    }

    showCamp() {
        this.switchScreen(app => buildScreenCamp(app, mkNode(this.layerScreen, 'camp')));
    }

    onBattleEnd(win: boolean, nodeId: string) {
        const node = nodeBy(nodeId);
        if (!win) {
            showResultOverlay(this, false);
        } else if (node.kind === 'boss') {
            showResultOverlay(this, true);
        } else {
            showRewardOverlay(this, () => this.showMap());
        }
    }
}
