using System;
using System.Collections.Generic;
using System.Linq;
using CardGame.Core;
using CardGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CardGame.EditorTools
{
    /// <summary>一次性编辑器迁移。生成后保存为普通场景与 Prefab，运行时不依赖本工具。</summary>
    public static class CardGameSceneAuthoring
    {
        public const string PrefabFolder = "Assets/Prefabs/CardGame";
        private static CardPresenter _card;
        private static UnitPresenter _unit;
        private static HandCard _hand;
        private static Image _highlight, _vortex;
        private static Text _floating;

        [MenuItem("CardGame/场景/迁移为可编辑场景（一次性）")]
        public static void BuildInCurrentScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出运行模式。");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/CardGame.unity") throw new InvalidOperationException("请打开 CardGame 场景。");
            if (scene.GetRootGameObjects().Any(go => go.name == "GameUI"))
                throw new InvalidOperationException("当前场景已迁移；请直接编辑现有对象，不要重复生成。");
            GameRoot flow = Object.FindAnyObjectByType<GameRoot>();
            if (!flow) throw new InvalidOperationException("找不到 GameRoot。");
            System.IO.Directory.CreateDirectory(PrefabFolder + "/UI");
            System.IO.Directory.CreateDirectory(PrefabFolder + "/Characters");
            System.IO.Directory.CreateDirectory(PrefabFolder + "/Popups");
            System.IO.Directory.CreateDirectory(PrefabFolder + "/Effects");
            System.IO.Directory.CreateDirectory("Assets/Resources/UI");
            AssetDatabase.Refresh();
            if (!AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/UI/UIAlphaKeyed.mat"))
                AssetDatabase.CreateAsset(new Material(Shader.Find("CardGame/UIAlphaKeyed")), "Assets/Resources/UI/UIAlphaKeyed.mat");

            BuildPrefabs();
            Transform environment = new GameObject("Scene").transform;
            GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(environment, false);
            cameraObject.transform.position = new Vector3(0, 0, -10);
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5.4f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            var lightObject = new GameObject("Directional Light", typeof(Light));
            lightObject.transform.SetParent(environment, false);
            lightObject.GetComponent<Light>().type = LightType.Directional;
            lightObject.transform.rotation = Quaternion.Euler(50, -30, 0);
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(environment, false);
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

            var canvasObject = new GameObject("GameUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.layer = 5;
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            RectTransform screens = Layer(canvasObject.transform, "Screens");
            MapScreen map = BuildMap(screens);
            CampScreen camp = BuildCamp(screens);
            BattleScreen battle = BuildBattle(screens);
            RectTransform frame = Layer(canvasObject.transform, "Frame");
            Pic(frame, "ScreenFrame", ArtIds.ScreenFrame, 1920, 1080);
            RectTransform popupLayer = Layer(canvasObject.transform, "Popups");
            OverlayController overlays = popupLayer.gameObject.AddComponent<OverlayController>();
            BuildPopups(overlays);
            Set(flow, "_mapScreen", map);
            Set(flow, "_campScreen", camp);
            Set(flow, "_battleScreen", battle);
            Set(flow, "_layerPopup", popupLayer);
            Set(flow, "_overlays", overlays);
            camp.gameObject.SetActive(false);
            battle.gameObject.SetActive(false);
            overlays.CloseAll();
            PrefabUtility.SaveAsPrefabAssetAndConnect(map.gameObject, PrefabFolder + "/UI/MapScreen.prefab", InteractionMode.AutomatedAction);
            PrefabUtility.SaveAsPrefabAssetAndConnect(camp.gameObject, PrefabFolder + "/UI/CampScreen.prefab", InteractionMode.AutomatedAction);
            PrefabUtility.SaveAsPrefabAssetAndConnect(battle.gameObject, PrefabFolder + "/UI/BattleScreen.prefab", InteractionMode.AutomatedAction);
            CardGamePrefabBindings.Apply();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = canvasObject;
            Debug.Log("[场景重构] 已保存地图、营地、战场、10 个弹窗及卡牌/角色/特效 Prefab。运行时只绑定数据。");
        }

        private static void BuildPrefabs()
        {
            RectTransform rect = UiAuthoring.Node(null, "Card");
            rect.sizeDelta = new Vector2(200, 280);
            CardPresenter card = rect.gameObject.AddComponent<CardPresenter>();
            Ui.On(rect.gameObject, null);
            UiAuthoring.Box(rect, 184, 264, C.dark).name = "OpaqueBacking";
            card.Artwork = Pic(rect, "Artwork", "随从_松鼠斥候", 150, 150, 0, 42);
            card.MaterialBadge = UiAuthoring.Box(card.Artwork.transform, 66, 66, C.dark, -42, -42).gameObject;
            card.MaterialBadge.name = "FusionMaterialBadge";
            card.MaterialArtwork = Pic(card.MaterialBadge.transform, "MaterialArtwork", "随从_石甲龟", 60, 60);
            card.Frame = Pic(rect, "CardFrame", ArtIds.FrameMinion, 200, 280);
            card.Frames = new[] { Ui.Spr(ArtIds.FrameMinion), Ui.Spr(ArtIds.FrameSpell), Ui.Spr(ArtIds.FrameField) };
            var border = UiAuthoring.Frame(rect, 194, 274, Ui.Rarity(0), 3);
            border.name = "RarityBorder";
            card.RarityBorder = border.GetComponentsInChildren<Image>();
            Image cost = Pic(rect, "Cost", ArtIds.IconCost, 42, 42, -80, 120);
            card.CostRoot = cost.gameObject;
            card.Cost = Label(cost.transform, "Value", "1", 24, Color.white, 0, 0, true);
            card.Name = Label(rect, "Name", "松鼠斥候", 20, C.text, 0, -48, true);
            card.Level = Label(rect, "UpgradeLevel", "", 18, C.green, 78, 120, true);
            card.Keywords = new Image[Kws.All.Length];
            for (int i = 0; i < card.Keywords.Length; i++)
                card.Keywords[i] = Pic(rect, "Keyword_" + i, Ui.KwIcon(Kws.All[i]), 26, 26, (i - 4) * 20, -82);
            Image attack = Pic(rect, "Attack", ArtIds.IconAtk, 40, 40, -70, -118);
            card.AttackRoot = attack.gameObject;
            card.Attack = Label(attack.transform, "Value", "1", 24, Color.white, 12, 0, true);
            Image health = Pic(rect, "Health", ArtIds.IconHp, 40, 40, 58, -118);
            card.HealthRoot = health.gameObject;
            card.Health = Label(health.transform, "Value", "2", 24, Color.white, 12, 0, true);
            card.Type = Label(rect, "CardType", "服务牌", 18, C.blue, 0, -118);
            card.Selection = UiAuthoring.Frame(rect, 196, 274, C.gold, 8).gameObject;
            card.Selection.name = "Selection";
            card.Preview();
            _card = SavePrefab(card, "/UI/Card.prefab");

            rect = UiAuthoring.Node(null, "BattleUnit");
            rect.sizeDelta = new Vector2(200, 130);
            UnitPresenter unit = rect.gameObject.AddComponent<UnitPresenter>();
            Ui.On(rect.gameObject, null);
            Transform art = UiAuthoring.Node(rect, "Artwork", 0, 10);
            RectTransform left = UiAuthoring.Node(art, "LeftMask");
            left.sizeDelta = new Vector2(96, 96);
            left.gameObject.AddComponent<RectMask2D>();
            unit.ArtworkLeft = Pic(left, "LeftArtwork", "随从_松鼠斥候", 96, 96);
            RectTransform right = UiAuthoring.Node(art, "RightMask", 24, 0);
            right.sizeDelta = new Vector2(48, 96);
            right.gameObject.AddComponent<RectMask2D>();
            unit.RightHalf = right.gameObject;
            unit.ArtworkRight = Pic(right, "RightArtwork", "随从_石甲龟", 96, 96, -24, 0);
            unit.Name = Label(rect, "Name", "松鼠斥候", 16, C.gold, 0, 62, true);
            unit.Keywords = new Image[Kws.All.Length];
            for (int i = 0; i < unit.Keywords.Length; i++)
                unit.Keywords[i] = Pic(rect, "Keyword_" + i, Ui.KwIcon(Kws.All[i]), 20, 20, (i - 4) * 20, -32);
            attack = Pic(rect, "Attack", ArtIds.IconAtk, 34, 34, -66, -48);
            unit.Attack = Label(attack.transform, "Value", "1", 22, Color.white, 10, 0, true);
            health = Pic(rect, "Health", ArtIds.IconHp, 34, 34, 52, -48);
            unit.Health = Label(health.transform, "Value", "2", 22, Color.white, 10, 0, true);
            unit.Preview();
            _unit = SavePrefab(unit, "/Characters/BattleUnit.prefab");

            rect = UiAuthoring.Node(null, "HandSlot");
            rect.sizeDelta = new Vector2(148, 207);
            Ui.On(rect.gameObject, null);
            HandCard hand = rect.gameObject.AddComponent<HandCard>();
            hand.Card = (RectTransform)InstantiateCard(rect, 0, 0, .74f).transform;
            hand.BaseScale = .74f; hand.HoverScale = .85f; hand.Lift = 80;
            _hand = SavePrefab(hand, "/UI/HandSlot.prefab");
            _highlight = SavePrefab(UiAuthoring.Box(null, 204, 132, new Color(.4f, 1, .5f, .5f)), "/Effects/CellHighlight.prefab");
            _vortex = SavePrefab(Pic(null, "FusionVortex", ArtIds.FxVortex, 40, 40), "/Effects/FusionVortex.prefab");
            _floating = SavePrefab(Label(null, "FloatingText", "伤害 / 治疗 / 回合提示", 28, C.gold, 0, 0, true), "/Effects/FloatingText.prefab");
        }

        private static MapScreen BuildMap(Transform parent)
        {
            RectTransform root = Layer(parent, "MapScreen");
            MapScreen screen = root.gameObject.AddComponent<MapScreen>();
            Pic(root, "Background", ArtIds.BgMap, 1920, 1080);
            RectTransform paths = UiAuthoring.Node(root, "Paths");
            RectTransform nodesRoot = UiAuthoring.Node(root, "Nodes");
            var nodes = new Dictionary<string, MapNodeView>();
            foreach (MapNode data in MapData.Nodes)
            {
                RectTransform node = UiAuthoring.Node(nodesRoot, data.id + "_" + data.label, data.x, data.y);
                node.sizeDelta = new Vector2(112, 105);
                var view = node.gameObject.AddComponent<MapNodeView>();
                view.NodeId = data.id;
                Pic(node, "Base", ArtIds.MapNodeBase, 112, 105);
                view.AvailableGlow = Pic(node, "AvailableGlow", ArtIds.MapNodeSelected, 144, 138).gameObject;
                view.Icon = Pic(node, "Icon", ArtIds.NodeIcon(data.kind), 96, 96);
                view.Button = Ui.On(view.Icon.gameObject, null);
                Label(node, "Label", data.label, 20, C.text, 0, -66, true);
                view.CurrentMarker = Pic(node, "CurrentMarker", ArtIds.MapMarkerHere, 56, 56, 0, 84).gameObject;
                view.AvailableGlow.SetActive(data.id == "n1");
                view.CurrentMarker.SetActive(data.id == "start");
                nodes.Add(data.id, view);
            }
            foreach (MapNode data in MapData.Nodes)
                foreach (string next in data.next)
                {
                    Image line = UiAuthoring.Line(paths, new Vector2(data.x, data.y), new Vector2(MapData.NodeBy(next).x, MapData.NodeBy(next).y), 6, new Color32(120, 90, 60, 200));
                    line.name = data.id + "_to_" + next;
                    var connection = line.gameObject.AddComponent<MapConnection>();
                    connection.From = (RectTransform)nodes[data.id].transform;
                    connection.To = (RectTransform)nodes[next].transform;
                }
            RectTransform bar = UiAuthoring.Panel(root, 900, 84, 0, 486); bar.name = "StatusBar";
            Image hp = Pic(bar, "Health", ArtIds.IconHp, 44, 44, -400, 0);
            Set(screen, "_health", Label(hp.transform, "Value", "30/30", 24, Color.white, 54, 0, true));
            Set(screen, "_deckCount", Label(bar, "DeckCount", "卡组 10/16 张", 24, C.text, -130, 0, true));
            Set(screen, "_unlocks", Label(bar, "Unlocks", "解锁 0/3", 24, C.blue, 100, 0, true));
            Set(screen, "_deckButton", Button(bar, "ViewDeck", "查看卡组", 200, 58, 330, 0, true));
            SetArray(screen, "_nodes", nodes.Values.Cast<Object>().ToArray());
            Label(root, "Hint", "选择发光的节点前进", 24, C.dim, 0, -440);
            return screen;
        }

        private static CampScreen BuildCamp(Transform parent)
        {
            RectTransform root = Layer(parent, "CampScreen");
            CampScreen screen = root.gameObject.AddComponent<CampScreen>();
            Pic(root, "Background", ArtIds.BgCamp, 1920, 1080);
            RectTransform bar = UiAuthoring.Panel(root, 1720, 96, 0, 480); bar.name = "StatusBar";
            Label(bar, "Title", "营 地 · 篝火旁的整备时刻", 34, C.gold, -560, 0, true);
            Set(screen, "_health", Label(bar, "Health", "英雄血量 30/30", 26, C.text, 430, 0, true));
            Set(screen, "_hint", Label(root, "Hint", "营地三选一：三项里只能选一项，选完即可出发", 22, C.dim, 0, 386));
            Set(screen, "_heal", Button(root, "Heal", "回心火 +" + Rules.CampHeal + " 血", 300, 76, -560, 300));
            Set(screen, "_fuse", Button(root, "Fuse", "免费融合一次", 300, 76, -200, 300));
            Set(screen, "_upgrade", Button(root, "Upgrade", "升级 1 张牌（攻/血 各 +1，可叠加）", 380, 76, 250, 300));
            Set(screen, "_leave", Button(root, "Leave", "整备完毕，出发 →", 300, 76, 620, 180));
            Set(screen, "_grid", UiAuthoring.Node(root, "DeckContent", 0, -110));
            Set(screen, "_cardPrefab", _card);
            var preview = UiAuthoring.Node(root, "EditorPreview_初始卡组", 0, -110);
            for (int i = 0; i < DB.StartingDeck.Length; i++)
            {
                var card = InstantiateCard(preview, (i % 8 - 3.5f) * 190, 80 - i / 8 * 240, .82f);
                card.PreviewCardId = DB.StartingDeck[i]; card.Preview();
            }
            Set(screen, "_preview", preview.gameObject);
            return screen;
        }

        private static BattleScreen BuildBattle(Transform parent)
        {
            RectTransform root = Layer(parent, "BattleScreen");
            BattleScreen screen = root.gameObject.AddComponent<BattleScreen>();
            Set(screen, "_root", root);
            Set(screen, "_background", Pic(root, "Background", ArtIds.BgBattle, 1920, 1080));
            Set(screen, "_normalBackground", Ui.Spr(ArtIds.BgBattle));
            Set(screen, "_bossBackground", Ui.Spr(ArtIds.BgBattleBoss));
            Set(screen, "_stageShader", AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Battle25DStage.shader"));
            Set(screen, "_fusionLightShader", AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/FusionLight.shader"));
            var shade = UiAuthoring.Box(root, 1920, 1080, new Color(0, 0, 0, 70f / 255)); shade.name = "CancelSelectionSurface";
            Ui.On(shade.gameObject, null);
            Set(screen, "_cancelSurface", shade);
            RectTransform board = UiAuthoring.Node(root, "Board");
            var cells = new List<BattleCellView>();
            for (int side = 0; side < 2; side++)
                for (int lane = 0; lane < 3; lane++)
                    for (int row = 0; row < 2; row++)
                    {
                        float y = side == 1 ? (row == 0 ? 180 : 330) : (row == 0 ? -15 : -165);
                        Image cell = Pic(board, (side == 0 ? "Player" : "Enemy") + "_Lane" + lane + "_Row" + row,
                            ArtIds.BoardCell, 214, 142, (lane - 1) * 230, y);
                        Ui.SetAlpha(cell, side == 0 ? 1 : .78f);
                        var view = cell.gameObject.AddComponent<BattleCellView>();
                        view.Side = side; view.Lane = lane; view.Row = row;
                        view.Button = Ui.On(cell.gameObject, null);
                        view.LaneTerrain = Pic(cell.transform, "LaneTerrain", ArtIds.TerrainOverlay(TerrainKind.Thorns), 206, 134);
                        view.RowTerrain = Pic(cell.transform, "RowTerrain", ArtIds.TerrainOverlay(TerrainKind.Holy), 206, 134);
                        Ui.SetAlpha(view.LaneTerrain, 120f / 255); Ui.SetAlpha(view.RowTerrain, 120f / 255);
                        view.LaneTerrain.gameObject.SetActive(false); view.RowTerrain.gameObject.SetActive(false);
                        cells.Add(view);
                    }
            SetArray(screen, "_cells", cells.Cast<Object>().ToArray());
            Pic(board, "EnemyDivider", ArtIds.BoardDivider, 700, 13, 0, 255);
            Pic(board, "PlayerDivider", ArtIds.BoardDivider, 700, 13, 0, -90);
            Set(screen, "_unitLayer", UiAuthoring.Node(root, "Characters"));
            Pic(root, "HandAreaBase", ArtIds.HandAreaBase, 1774, 261, 0, -420);
            RectTransform hud = UiAuthoring.Node(root, "HUD");
            RectTransform enemy = UiAuthoring.Panel(hud, 300, 170, -760, 400); enemy.name = "EnemyHero";
            EncounterDef enc = DB.Encounters["n1"];
            Set(screen, "_enemyPortrait", Pic(enemy, "Portrait", enc.heroArt, 92, 92, -84, 8));
            Pic(enemy, "PortraitFrame", ArtIds.PortraitFrame, 112, 112, -84, 8);
            Set(screen, "_enemyName", Label(enemy, "Name", enc.name, 20, C.text, 40, 40, true));
            Image hp = Pic(enemy, "Health", ArtIds.IconHp, 40, 40, -10, -20);
            Set(screen, "_ehHpLabel", Label(hp.transform, "Value", enc.heroHp + "/" + enc.heroHp, 24, Color.white, 62, 0, true));
            Label(enemy, "Hint", "车道空虚时将直击你的英雄", 14, C.dim, 0, -64);
            RectTransform player = UiAuthoring.Panel(hud, 300, 190, -760, -140); player.name = "PlayerHero";
            Pic(player, "Portrait", ArtIds.PortraitPlayer, 92, 92, -84, 16);
            Pic(player, "PortraitFrame", ArtIds.PortraitFrame, 112, 112, -84, 16);
            Label(player, "Name", "驯兽师", 20, C.gold, 40, 52, true);
            hp = Pic(player, "Health", ArtIds.IconHp, 40, 40, -10, -4);
            Set(screen, "_phHpLabel", Label(hp.transform, "Value", "30/30", 24, Color.white, 62, 0, true));
            var energy = Pic(player, "Energy", ArtIds.IconCost, 40, 40, -10, -52);
            Set(screen, "_energyLabel", Label(energy.transform, "Value", "3/3", 24, C.blue, 62, 0, true));
            var piles = UiAuthoring.Node(hud, "Piles", -790, -286);
            Pic(piles, "DrawPile", ArtIds.CardBackFuse, 38, 62, -88, 0);
            Pic(piles, "DiscardPile", ArtIds.CardBackFuse2, 38, 62, -44, 0);
            Set(screen, "_pileLabel", Label(piles, "Counts", "手牌 4/8 · 牌库 6 · 弃牌 0", 18, C.text, 124, 0));
            var reserve = UiAuthoring.Node(hud, "EnemyReserve", -790, 286);
            Pic(reserve, "Icon", ArtIds.CardBackFuse3, 38, 62, -88, 0);
            Set(screen, "_reserveNode", reserve);
            Set(screen, "_reserveLabel", Label(reserve, "Count", "增援 1 波", 18, C.dim, 100, 0));
            Set(screen, "_roundLabel", Label(hud, "Round", "回合 1", 30, C.text, -420, 430, true));
            var intent = UiAuthoring.Panel(hud, 470, 260, 680, 380); intent.name = "EnemyIntent";
            Label(intent, "Title", "敌方意图", 24, new Color32(230, 150, 130, 255), 0, 100, true);
            var intentLines = new List<Text>(); var intentIcons = new List<Image>();
            for (int i = 0; i < 5; i++)
            {
                intentIcons.Add(Pic(intent, "Icon_" + i, ArtIds.IntentDeploy, 30, 30, -190, 58 - 40 * i));
                intentLines.Add(Label(intent, "Line_" + i, i == 0 ? "敌方将在下一回合行动" : "", 18, C.text, 10, 58 - 40 * i));
            }
            SetArray(screen, "_intentLines", intentLines.Cast<Object>().ToArray());
            SetArray(screen, "_intentIcons", intentIcons.Cast<Object>().ToArray());
            var end = Pic(hud, "EndTurn", ArtIds.BtnEndTurn, 140, 140, 800, -60);
            Ui.On(end.gameObject, null);
            Label(end.transform, "Label", "结束回合", 20, C.text, 0, -86, true);
            Set(screen, "_endBtn", end);
            var info = UiAuthoring.Panel(hud, 440, 260, 690, -356); info.name = "Information";
            Set(screen, "_infoTitle", Label(info, "Title", "提示", 24, C.gold, 0, 96, true));
            var infoLines = new List<Text>();
            string[] tips = { "起手 4 张 · 手牌上限 8 张 · 每回合抽 2 张", "手牌是待出的牌；格子里的才是随从", "点手牌 → 点我方空格部署", "点我方随从 → 融合", "同车道前排会替后排挡刀" };
            for (int i = 0; i < 5; i++) infoLines.Add(Label(info, "Line_" + i, tips[i], 18, C.text, 0, 56 - 36 * i));
            SetArray(screen, "_infoLines", infoLines.Cast<Object>().ToArray());
            Set(screen, "_handLayer", UiAuthoring.Node(root, "Hand"));
            Set(screen, "_fxLayer", UiAuthoring.Node(root, "Effects"));
            var preview = UiAuthoring.Node(root, "EditorPreview_角色与手牌");
            var first = ((GameObject)PrefabUtility.InstantiatePrefab(_unit.gameObject, preview)).GetComponent<UnitPresenter>();
            ((RectTransform)first.transform).anchoredPosition = new Vector2(-230, -15);
            first.PreviewDefinitionId = "squirrel"; first.Preview();
            var second = ((GameObject)PrefabUtility.InstantiatePrefab(_unit.gameObject, preview)).GetComponent<UnitPresenter>();
            ((RectTransform)second.transform).anchoredPosition = new Vector2(0, 180);
            second.PreviewDefinitionId = DB.Enemies.Keys.First(); second.PreviewSide = Side.Enemy; second.Preview();
            for (int i = 0; i < 4; i++)
            {
                var card = InstantiateCard(preview, (i - 1.5f) * 148, -420, .74f);
                card.PreviewCardId = DB.StartingDeck[i]; card.Preview();
            }
            Set(screen, "_preview", preview.gameObject);
            Set(screen, "_hintLabel", Label(root, "SelectionHint", "", 22, C.gold, 0, -300));
            Set(screen, "_unitPrefab", _unit); Set(screen, "_handSlotPrefab", _hand);
            Set(screen, "_highlightPrefab", _highlight); Set(screen, "_vortexPrefab", _vortex); Set(screen, "_floatingTextPrefab", _floating);
            return screen;
        }

        private static void BuildPopups(OverlayController controller)
        {
            Transform parent = controller.transform;
            PopupView v = Popup(parent, "Reward", 1160, 760);
            v.Title = Label(v.transform, "Title", "战利品 · 三选一", 40, C.gold, 0, 300, true);
            v.Hint = Label(v.transform, "Hint", "点击一张牌加入卡组", 20, C.dim, 0, 250);
            v.Cards = new CardPresenter[3]; v.CardCaptions = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                v.Cards[i] = InstantiateCard(v.transform, (i - 1) * 320, 20, 1.15f);
                v.CardCaptions[i] = Label(v.transform, "Rarity_" + i, "常见", 22, C.dim, (i - 1) * 320, -160);
            }
            v.Actions = new[] { Button(v.transform, "Skip", "跳过奖励", 200, 58, 0, -320, true) }; controller.Reward = v;

            v = Popup(parent, "Event", 1180, 860);
            v.Title = Label(v.transform, "Title", "随机事件", 44, C.gold, 0, 350, true);
            v.Illustration = Pic(v.transform, "Illustration", DB.Events[0].art, 560, 360, 0, 130);
            v.Body = Label(v.transform, "Description", "事件描述", 24, C.text, 0, -110);
            int options = Mathf.Max(2, DB.Events.Max(e => e.options.Length));
            v.Actions = new Button[options];
            for (int i = 0; i < options; i++) v.Actions[i] = Button(v.transform, "Option_" + i, "选项 " + (i + 1), 980, 72, 0, -200 - i * 88);
            controller.Event = v;

            v = Popup(parent, "EventResult", 980, 480);
            v.Title = Label(v.transform, "Title", "事件结果", 36, C.gold, 0, 160, true);
            v.Body = Label(v.transform, "Description", "结果描述", 26, C.text, 0, 20);
            v.Actions = new[] { Button(v.transform, "Continue", "继续", 200, 66, 0, -150) }; controller.EventResult = v;

            v = Popup(parent, "Chest", 1000, 860);
            v.Title = Label(v.transform, "Title", "宝 箱", 44, C.gold, 0, 370, true);
            v.Illustration = Pic(v.transform, "Illustration", "插画_宝箱_开启", 380, 240, 0, 200);
            v.Body = Label(v.transform, "Description", "你获得了一张卡牌", 28, C.text, 0, 45, true);
            v.Cards = new[] { InstantiateCard(v.transform, 0, -105, .85f) };
            v.Hint = Label(v.transform, "Rarity", "常见", 20, C.dim, 0, -260);
            v.Actions = new[] { Button(v.transform, "Continue", "收下并继续", 240, 66, 0, -370) }; controller.Chest = v;

            v = Popup(parent, "Altar", 1560, 940);
            v.Title = Label(v.transform, "Title", "祭 坛 · 融 合 仪 式", 42, C.gold, 0, 410, true);
            v.Body = Label(v.transform, "Description", "免费融合一次：选择两张随从卡", 22, C.dim, 0, 362);
            v.Content = UiAuthoring.Node(v.transform, "DeckContent", 0, -20);
            v.Hint = Label(v.transform, "SelectionHint", "已选 0/2", 24, C.blue, 0, -350);
            v.Actions = new[] { Button(v.transform, "Fuse", "进行融合", 240, 70, -180, -415), Button(v.transform, "Leave", "直接离开", 200, 58, 140, -415, true) }; controller.Altar = v;

            v = Popup(parent, "CardDetail", 1100, 780);
            v.Cards = new[] { InstantiateCard(v.transform, -340, 0, 1.5f) };
            v.Title = Label(v.transform, "Title", "卡牌详情", 36, C.gold, 140, 300, true);
            v.Body = Label(v.transform, "Stats", "费用 1 · 攻击 1 · 血量 2", 26, C.text, 140, 240);
            v.Extra = Label(v.transform, "KeywordsAndDescription", "词条与卡牌描述", 20, C.text, 170, -5);
            v.Extra.rectTransform.sizeDelta = new Vector2(650, 430);
            v.Extra.horizontalOverflow = HorizontalWrapMode.Wrap;
            v.Extra.alignment = TextAnchor.UpperLeft;
            v.Hint = Label(v.transform, "Hint", "（点击空白处关闭）", 18, C.dim, 160, -340); controller.Detail = v;

            v = Popup(parent, "FuseConfirm", 840, 600);
            v.Title = Label(v.transform, "Title", "融 合 预 览", 36, C.gold, 0, 240, true);
            v.Cards = new[] { InstantiateCard(v.transform, -230, -10, 1.1f) };
            v.Body = Label(v.transform, "ProductStats", "产物\n攻击 / 血量", 24, C.text, 130, 90);
            v.Body.rectTransform.sizeDelta = new Vector2(440, 100);
            v.Hint = Label(v.transform, "Keywords", "词条", 22, C.blue, 130, -10);
            v.Extra = Label(v.transform, "Cost", "融合费用", 22, C.red, 130, -75);
            v.Actions = new[] { Button(v.transform, "Confirm", "确认融合", 200, 66, -130, -230), Button(v.transform, "Cancel", "取消", 200, 58, 120, -230, true) }; controller.Fuse = v;

            v = Popup(parent, "Result", 0, 0);
            v.Illustration = Pic(v.transform, "Illustration", ArtIds.ArtWin, 1080, 720, 0, 60);
            v.Title = Label(v.transform, "Title", "旅 途 胜 利", 56, C.gold, 0, -280, true);
            v.Body = Label(v.transform, "Description", "旅途结算", 24, C.text, 0, -336);
            v.Hint = Label(v.transform, "UnlockProgress", "局外解锁进度", 24, C.blue, 0, -386);
            v.Actions = new[] { Button(v.transform, "NewRun", "再来一局", 220, 70, 0, -456) }; controller.Result = v;

            v = Popup(parent, "Deck", 1500, 900);
            v.Title = Label(v.transform, "Title", "我的卡组 — 点击卡牌看详情", 30, C.gold, 0, 400, true);
            v.Content = UiAuthoring.Node(v.transform, "DeckContent");
            v.Actions = new[] { Button(v.transform, "Close", "关闭", 200, 58, 0, -400, true) }; controller.Deck = v;

            RectTransform toast = Layer(parent, "Toast");
            v = toast.gameObject.AddComponent<PopupView>();
            v.Content = UiAuthoring.Panel(toast, 1450, 60, 0, -260); v.Content.name = "MessagePanel";
            v.Body = Label(v.Content, "Message", "提示消息", 24, C.gold, 0, 0, true); controller.Toast = v;

            foreach (PopupView popup in controller.Views())
            {
                popup.CardPrefab = _card;
                popup.Close();
                PrefabUtility.SaveAsPrefabAssetAndConnect(popup.gameObject, PrefabFolder + "/Popups/" + popup.name + ".prefab", InteractionMode.AutomatedAction);
            }
        }

        private static PopupView Popup(Transform parent, string name, float width, float height)
        {
            RectTransform root = Layer(parent, name);
            var view = root.gameObject.AddComponent<PopupView>();
            var blocker = UiAuthoring.Box(root, 1920, 1080, new Color(0, 0, 0, .82f));
            blocker.name = "ModalBlocker";
            RectTransform blockerRect = blocker.rectTransform;
            blockerRect.anchorMin = Vector2.zero; blockerRect.anchorMax = Vector2.one; blockerRect.sizeDelta = Vector2.zero;
            view.Blocker = Ui.On(blocker.gameObject, null);
            if (width > 0) { var panel = UiAuthoring.Panel(root, width, height); panel.name = "Panel"; }
            return view;
        }

        private static RectTransform Layer(Transform parent, string name)
        {
            RectTransform rect = UiAuthoring.Node(parent, name);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        private static Image Pic(Transform parent, string name, string art, float width, float height, float x = 0, float y = 0)
        {
            Image image = UiAuthoring.Pic(parent, art, width, height, x, y);
            image.name = name;
            return image;
        }

        private static Text Label(Transform parent, string name, string text, int size, Color color, float x = 0, float y = 0, bool bold = false)
        {
            Text label = UiAuthoring.Label(parent, text, size, color, x, y, bold);
            label.name = name;
            return label;
        }

        private static Button Button(Transform parent, string name, string text, float width, float height, float x, float y, bool secondary = false)
        {
            Image image = secondary ? UiAuthoring.BtnSecondary(parent, text, width, height, null, x, y) : UiAuthoring.Btn(parent, text, width, height, null, x, y);
            image.name = name;
            return image.GetComponent<Button>();
        }

        private static CardPresenter InstantiateCard(Transform parent, float x, float y, float scale)
        {
            var card = ((GameObject)PrefabUtility.InstantiatePrefab(_card.gameObject, parent)).GetComponent<CardPresenter>();
            RectTransform rect = (RectTransform)card.transform;
            rect.anchoredPosition = new Vector2(x, y); rect.localScale = new Vector3(scale, scale, 1);
            return card;
        }

        private static T SavePrefab<T>(T component, string relativePath) where T : Component
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(component.gameObject, PrefabFolder + relativePath);
            Object.DestroyImmediate(component.gameObject);
            return prefab.GetComponent<T>();
        }

        private static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null) throw new InvalidOperationException(target.GetType().Name + "." + field);
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string field, Object[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
