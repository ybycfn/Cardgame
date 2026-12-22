// 战斗屏：战场网格 + 手牌 + 融合 + 事件动画播放（对应 Cocos 工程的 ScreenBattle.ts）
using System.Collections;
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CardGame.UI
{
    public partial class BattleScreen : MonoBehaviour
    {
        private enum ModeKind { Idle, Placing, Targeting, Fusing }

        private class Mode
        {
            public ModeKind kind = ModeKind.Idle;
            public int iid = -1;
            public SpellKind svc = SpellKind.None;
            public int uid = -1;

            public void Reset()
            {
                kind = ModeKind.Idle;
                iid = -1;
                svc = SpellKind.None;
                uid = -1;
            }
        }

        private IApp _app;
        private string _nodeId;
        private Battle _battle;
        private EncounterDef _enc;

        private bool _shown;
        private bool _anim;
        private bool _ended;
        private bool _includeChapterFollowUp;

        [Header("战场与动态内容容器")]
        [SerializeField] private RectTransform _root, _unitLayer, _handLayer, _fxLayer, _reserveNode;
        [SerializeField] private BattleCellView[] _cells;
        [SerializeField] private GameObject _preview;
        [Header("角色与手牌 Prefab")]
        [SerializeField] private UnitPresenter _unitPrefab;
        [SerializeField] private HandCard _handSlotPrefab;
        [Header("HUD 引用")]
        [SerializeField] private Text _ehHpLabel, _phHpLabel, _energyLabel, _pileLabel, _roundLabel, _hintLabel, _reserveLabel;
        [SerializeField] private Text _enemyName, _infoTitle;
        [SerializeField] private Text[] _infoLines, _intentLines;
        [SerializeField] private Image[] _intentIcons;
        [SerializeField] private Image _background, _enemyPortrait, _endBtn, _cancelSurface;
        [SerializeField] private Sprite _normalBackground, _bossBackground;
        [Header("特效 Prefab")]
        [SerializeField] private Image _highlightPrefab, _vortexPrefab;
        [SerializeField] private Text _floatingTextPrefab;
        private readonly List<Image> _highlights = new List<Image>();

        private readonly Mode _mode = new Mode();
        private readonly Dictionary<int, RectTransform> _unitViews = new Dictionary<int, RectTransform>();
        private readonly Dictionary<int, RectTransform> _handCards = new Dictionary<int, RectTransform>();

        // ================= 构建 =================
        public void Show(IApp app, string nodeId, ChapterWeapon weapon = ChapterWeapon.None, EncounterDef encounter = null,
            int featuredCompanionIid = -1, bool useDeckOrder = false, bool includeChapterFollowUp = true)
        {
            CloseWorldStage();
            _app = app;
            _nodeId = nodeId;
            _shown = true;
            _anim = false;
            _ended = false;
            _includeChapterFollowUp = includeChapterFollowUp;
            _mode.Reset();
            _unitViews.Clear();
            _handCards.Clear();
            _handSlots.Clear();
            _fan.Clear();
            _attackRecoverAt = 0f;
            _shake = null;

            _root.gameObject.SetActive(true);
            _root.anchoredPosition = Vector2.zero;
            if (_preview) _preview.SetActive(false);
            Ui.Clear(_unitLayer);
            Ui.Clear(_handLayer);
            Ui.Clear(_fxLayer);
            _highlights.Clear();
            _enc = encounter ?? app.Run.EncounterOf(nodeId);
            _battle = new Battle(app.Run, _enc, weapon, featuredCompanionIid, useDeckOrder);
            _battle.TakeEvents();
            _display = BattleSnapshot.Capture(_battle);
            if (!_feedback) _feedback = GetComponent<BattleFeedback>();
            _background.sprite = _enc.bossBg ? _bossBackground : _normalBackground;
            OpenWorldStage();
            InitHandDrawer();
            Ui.SetSprite(_enemyPortrait, _enc.heroArt);
            if (_battle.Lockkeeper)
                _enemyPortrait.sprite = Resources.Load<Sprite>(Ui.ArtDir + "首领_封灯官") ?? _enemyPortrait.sprite;
            _enemyName.text = _enc.name;
            Transform title = transform.Find("HUD/EnemyIntent/Title");
            if (title) Ui.SetLabel(title.GetComponent<Text>(), _battle.IsShrineTrial ? "本回合敌方意图" : "下回合增援 · 点击查看");
            Ui.SetLabel(_hintLabel, "你的回合 · 点牌拿起，右键 / Esc 取消，空格结束回合");
            SetInfo("提示", new[] { $"起手{Rules.OpeningDraw}张，手牌上限{Rules.HandMax}张，每回合抽{Rules.DrawPerTurn}张",
                "手牌是待出的牌；格子里的才是随从", "点手牌拿起 → 点空格落牌",
                "点我方随从 → 融合（" + Rules.BattleFuseCost + " 能量）", "右键 / Esc 取消 · 空格结束回合" });
            if (_battle.IsShrineTrial)
            {
                SetInfo("旧灯祠试守", new[] { "这一回合敌袭结束时，中前排要有人存活。",
                    "中前松鼠只有 1 血，石甲龟在后排。", "左侧引渡灯可交换两者。也可以用你的牌守住中前。" });
                Ui.SetLabel(_hintLabel, "引渡灯已借出 · 可以先点左侧「中路」换位");
            }
            else if (_battle.HoldingLamp)
                SetInfo("旧灯台", new[] { $"守灯共 {_battle.LampRounds} 回合",
                    "敌方攻击结束时，点亮的前排须有存活随从",
                    _includeChapterFollowUp
                        ? $"累计守住 {_battle.LampRequired} 次，第一道灯咒延至第 {ChapterTwo.Current.delayedCurse} 回合"
                        : $"累计守住 {_battle.LampRequired} 次即可点亮备用灯" });
            if (_battle.Lockkeeper)
                SetInfo("封灯船闸", new[] { "灯咒标记会在回合开始时出现",
                    "敌方行动后，标记格仍有随从即可挡住灯咒",
                    $"封灯官生命降至 {ChapterTwo.Current.phaseThreshold}% 后将改变灯咒车道" });

            // ---------- 初始渲染 ----------
            RenderAllUnits();
            RebuildHand();
            UpdateHud();
            UpdateIntent();
            UpdateTerrain();
            UpdateExplorationWeapon();
        }

        public void Hide()
        {
            _shown = false;
            StopAllCoroutines();
            _anim = false;
            _shake = null;
            if (_root) _root.anchoredPosition = Vector2.zero;
            CloseWorldStage();
            gameObject.SetActive(false);
        }

        // ================= 渲染 =================
        private Vector2 CellPos(int side, int lane, int row)
        {
            if (_worldStage) return ProjectWorld(_worldStage.At(side, lane, row).Center);
            foreach (BattleCellView cell in _cells)
                if (cell.Side == side && cell.Lane == lane && cell.Row == row)
                    return _unitLayer.InverseTransformPoint(cell.transform.position);
            return Vector2.zero;
        }


        private void RebuildUnitView(Unit u)
        {
            if (u == null || u.dead) return;
            if (_worldStage) _worldStage.Put(u);
            RectTransform existing;
            if (_unitViews.TryGetValue(u.uid, out existing) && existing)
            {
                var presenter = existing.GetComponent<UnitPresenter>();
                presenter.Bind(u);
                return;
            }
            Vector2 point = CellPos((int)u.side, u.lane, u.row);
            RectTransform view = CardView.BuildUnit(_unitPrefab, _unitLayer, u, point.x, point.y);
            _unitViews[u.uid] = view;
            if (_worldStage)
            {
                var presenter = view.GetComponent<UnitPresenter>();
                PrepareWorldUnitLabels(view, presenter);
                return;
            }
            int uid = u.uid;
            Ui.On(view.gameObject, () => OnUnitClick(uid));
        }

        private void RenderAllUnits()
        {
            if (_worldStage) _worldStage.ClearUnits();
            foreach (KeyValuePair<int, RectTransform> kv in _unitViews)
            {
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            }
            _unitViews.Clear();
            foreach (Unit u in _display.units) if (!u.dead) RebuildUnitView(u);
        }

        private void UpdateTerrain()
        {
            if (_worldStage)
            {
                _worldStage.ApplyTerrain(_display.terrain);
                return;
            }
            foreach (BattleCellView cell in _cells)
            {
                TerrainState terrain = _display.terrain[cell.Side];
                BindTerrain(cell.LaneTerrain, terrain.Lane(cell.Lane));
                BindTerrain(cell.RowTerrain, terrain.Row(cell.Row));
            }
        }

        private static void BindTerrain(Image image, TerrainSlot slot)
        {
            image.gameObject.SetActive(slot.has);
            if (slot.has) Ui.SetSprite(image, Ui.TerrainArt(slot.kind));
        }

        private void UpdateIntent()
        {
            List<string> lines = new List<string>();
            List<string> icons = new List<string>();
            Intent intent = _display.intent;
            if (_intentCards != null && _intentCards.Length > 0) { RenderIntentCards(intent); return; }
            string[] lanes = { "左路", "中路", "右路" };
            string[] rows = { "前排", "后排" };
            foreach (IntentDeploy deploy in intent.deploys)
            {
                if (lines.Count >= 3) break;
                lines.Add("将部署 " + deploy.name + " → " + lanes[deploy.lane] + rows[deploy.row]);
                icons.Add(ArtIds.IntentDeploy);
            }
            if (intent.willFuse) { lines.Add("BOSS 将融合它的随从！"); icons.Add(ArtIds.IntentFuse); }
            lines.Add(intent.attackers + " 个敌方随从将进攻");
            icons.Add(ArtIds.IntentAttack);
            for (int i = 0; i < _intentLines.Length; i++)
            {
                bool show = i < lines.Count;
                _intentLines[i].gameObject.SetActive(show);
                _intentIcons[i].gameObject.SetActive(show);
                if (!show) continue;
                _intentLines[i].text = lines[i];
                Ui.SetSprite(_intentIcons[i], icons[i]);
            }
        }

        public void EndTurn()
        {
            if (!CanInteract) return;
            if (_mode.kind != ModeKind.Idle)
            {
                Sound("denied");
                Ui.SetLabel(_hintLabel, "先完成当前选择，或右键 / Esc 取消");
                return;
            }
            Sound("end");
            SetHandDrawer(false);
            ClearMode();
            _battle.EndTurn();
            StartCoroutine(PlayEvents(_battle.TakeEvents()));
        }

        public void SelectCell(int side, int lane, int row)
        {
            if (_battle == null) return;
            if (side == 0) OnOwnCellClick(lane, row);
            else OnEnemyCellClick(lane, row);
        }

        public void CancelSelection()
        {
            if (!CanInteract || _mode.kind == ModeKind.Idle) return;
            Sound("cancel");
            ClearMode();
        }


        private void UpdateHud()
        {
            if (_display == null) return;
            Ui.SetLabel(_ehHpLabel, _battle.HoldingLamp ? $"守灯 {_display.lampScore}/{_battle.LampRequired}" :
                Mathf.Max(0, _display.enemyHeroHp) + "/" + _enc.heroHp);
            int futureWaves = 0;
            if (_enc.waves != null)
                foreach (Wave wave in _enc.waves) if (wave.turn > _display.enemyTurnNo + 1) futureWaves++;
            Ui.SetLabel(_reserveLabel, "后续增援 " + futureWaves + " 波");
            if (_reserveNode) _reserveNode.gameObject.SetActive(futureWaves > 0);
            Ui.SetLabel(_phHpLabel, Mathf.Max(0, _display.playerHeroHp) + "/" + _display.playerHeroMax);
            Ui.SetLabel(_energyLabel, _display.energy + "/" + _display.energyCap);
            Ui.SetLabel(_roundLabel, _battle.HoldingLamp ? $"守灯回合 {_display.round}/{_battle.LampRounds}" :
                "回合 " + _display.round + (_display.round > Rules.SuddenDeathRound ? " · 决战期!" : ""));
            Ui.SetLabel(_pileLabel, "手牌 " + _display.hand.Count + "/" + Rules.HandMax + "   牌库 " + _display.drawCount + "   弃牌 " + _display.discardCount);
            RefreshLampMarkers();
        }

        private void SetInfo(string title, string[] lines)
        {
            _infoTitle.text = title;
            for (int i = 0; i < _infoLines.Length; i++)
            {
                _infoLines[i].text = i < lines.Length ? lines[i] : "";
            }
        }

        // ================= 手牌（扇形折叠） =================
        [Header("手牌布局与悬停动画")]
        [SerializeField] private float HandCardScaleMax = 0.61f;
        [SerializeField, Range(.5f, 1f)] private float HandSpacing = .78f;
        [SerializeField] private float HandBaseY = -411f;
        [SerializeField] private float HandMaxWidth = 900f;
        [SerializeField] private float HandArcDrop = 12f;
        [SerializeField] private float HandLift = 12f;
        [SerializeField] private float HandTiltKeep = 0.25f;
        [SerializeField] private float HandGrow = 1.27f;
        private readonly List<HandCard> _fan = new List<HandCard>();
        private int _fanHover = -1;
        private float _handScale = 0.72f;   // 当前手牌使用的卡面缩放（随张数自适应）
        private Canvas _canvas;


        private void RebuildHand()
        {
            SyncHand();
        }

        private void UpdateFan()
        {
            int hit = -1;
            Vector2 p;

            // 弹层打开时手牌不响应，避免鼠标在弹窗上却把手牌抬起来
            bool blocked = !CanInteract || !HandVisible;
            if (!blocked && _fan.Count > 0 && TryPointerInHand(out p))
            {
                float w = CardView.CardW * _handScale;
                float h = CardView.CardH * _handScale;
                for (int i = 0; i < _fan.Count; i++)
                    // 叠压时后画的压在上面，所以命中取顺序里最后一张
                    if (_fan[i].HitTest(p, w, h) && (hit < 0 ||
                        _fan[i].transform.GetSiblingIndex() > _fan[hit].transform.GetSiblingIndex())) hit = i;
            }

            if (hit == _fanHover) return;
            if (_fanHover >= 0 && _fanHover < _fan.Count) _fan[_fanHover].Hovered = false;
            _fanHover = hit;
            if (hit >= 0) { _fan[hit].Hovered = true; Sound("hover"); }
            ApplyFanLayers(hit);
        }

        /// <summary>叠放层级：先按自然顺序（左→右逐张压住），再让已选中与鼠标所指浮到最上层。</summary>
        private void ApplyFanLayers(int hovered)
        {
            for (int i = 0; i < _fan.Count; i++) _fan[i].RestoreLayer();
            for (int i = 0; i < _fan.Count; i++)
                if (_fan[i].Pinned && i != hovered) _fan[i].transform.SetAsLastSibling();
            if (hovered >= 0) _fan[hovered].transform.SetAsLastSibling();
        }

        /// <summary>转换到手牌容器坐标，支持在编辑器中移动容器及调整 Canvas。</summary>
        private bool TryPointerInHand(out Vector2 local)
        {
            local = Vector2.zero;
            if (Mouse.current == null) return false;
            if (_canvas == null) _canvas = _handLayer.GetComponentInParent<Canvas>();
            Camera eventCamera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _handLayer, Mouse.current.position.ReadValue(), eventCamera, out local);
        }

        private void Update()
        {
            if (!_shown) return;
            RefreshHandDrawer(Time.unscaledDeltaTime);
            RefreshControls();
            UpdateFan();
            ReadBattleInput();
        }

        // ================= 高亮 =================
        private void ClearHl()
        {
            if (_worldStage) _worldStage.ClearHighlights();
            foreach (Image highlight in _highlights)
                if (highlight) { highlight.gameObject.SetActive(false); Destroy(highlight.gameObject); }
            _highlights.Clear();
        }

        private void HlCell(int side, int lane, int row, Color color, System.Action cb = null)
        {
            if (_worldStage)
            {
                color.a = 1;
                _worldStage.Highlight(_worldStage.At(side, lane, row), color);
                return;
            }
            Vector2 p = CellPos(side, lane, row);
            Image h = Instantiate(_highlightPrefab, _fxLayer, false);
            h.rectTransform.anchoredPosition = p;
            h.color = new Color(color.r, color.g, color.b, 0.06f);
            foreach (Image edge in h.GetComponentsInChildren<Image>())
                if (edge != h) edge.color = new Color(color.r, color.g, color.b, 1f);
            _highlights.Add(h);
            h.raycastTarget = true;
            if (cb != null) Ui.On(h.gameObject, cb);
            StartCoroutine(PulseAlpha(h, 0.55f, 0.95f));
        }

        private IEnumerator PulseAlpha(Image img, float aMin, float aMax)
        {
            CanvasGroup fade = img.GetComponent<CanvasGroup>();
            if (!fade) fade = img.gameObject.AddComponent<CanvasGroup>();
            float t = 0f;
            while (img != null)
            {
                t += Time.deltaTime;
                float k = (Mathf.Sin(t * Mathf.PI / 0.5f) + 1f) * 0.5f;
                fade.alpha = Mathf.Lerp(aMin, aMax, k);
                yield return null;
            }
        }

        private void ClearMode()
        {
            _mode.Reset();
            ClearHl();
            Ui.SetLabel(_hintLabel, "点牌拿起 · 右键看详情 / 取消 · 空格结束回合");
            RebuildHand();
        }

        // ================= 交互 =================
        private void OnHandClick(int iid)
        {
            if (!CanInteract || !HandVisible) return;
            CardInst c = _battle.hand.Find(k => k.iid == iid);
            if (c == null) return;

            if ((_mode.kind == ModeKind.Placing || _mode.kind == ModeKind.Targeting) && _mode.iid == iid)
            {
                // 再点一次：无目标服务牌 = 使用；其余 = 取消
                if (_mode.kind == ModeKind.Targeting && _mode.svc == SpellKind.None)
                {
                    if (_battle.PlaySpell(iid))
                    {
                        ClearMode();
                        StartCoroutine(PlayEvents(_battle.TakeEvents()));
                    }
                    return;
                }
                Sound("cancel");
                ClearMode();
                return;
            }

            ClearMode();
            SetInfo(c.name, new[]
            {
                c.IsMinion ? "费用" + c.cost + " 攻" + c.atk + " 血" + c.hp : "费用" + c.cost + " · 服务牌",
                CardView.KwLines(c.kws),
                c.text,
            });

            if (_battle.energy < c.cost) { RejectHand(iid, "能量不足，还需要 " + (c.cost - _battle.energy) + " 点能量"); return; }
            if (c.IsMinion && _battle.Alive(Side.Player).Count >= 6)
            { RejectHand(iid, "战场已满，先融合随从腾出空格"); return; }
            if (!c.IsMinion && Spells.TargetOf(c.spell) == TargetMode.OwnUnit && _battle.Alive(Side.Player).Count == 0)
            { RejectHand(iid, "需要先部署一名我方随从"); return; }
            Sound("select");

            if (c.IsMinion)
            {
                _mode.kind = ModeKind.Placing;
                _mode.iid = iid;
                Ui.SetLabel(_hintLabel, "部署「" + c.name + "」：点击我方发光空格（右键 / Esc 取消）");
                for (int lane = 0; lane < 3; lane++)
                {
                    for (int row = 0; row < 2; row++)
                    {
                        if (_battle.UnitAt(Side.Player, lane, row) == null)
                        {
                            int l = lane, r = row;
                            HlCell(0, lane, row, C.gold,
                                () => OnOwnCellClick(l, r));
                        }
                    }
                }
            }
            else
            {
                SpellKind svc = c.spell;
                TargetMode tm = Spells.TargetOf(svc);
                if (tm == TargetMode.None)
                {
                    _mode.kind = ModeKind.Targeting;
                    _mode.iid = iid;
                    _mode.svc = SpellKind.None;
                    Ui.SetLabel(_hintLabel, "再次点击「" + c.name + "」确认使用");
                }
                else if (tm == TargetMode.OwnUnit)
                {
                    _mode.kind = ModeKind.Targeting;
                    _mode.iid = iid;
                    _mode.svc = svc;
                    Ui.SetLabel(_hintLabel, "选择一名我方随从铭刻【" + KwNameOf(svc) + "】");
                    foreach (Unit u in _battle.Alive(Side.Player))
                    {
                        int uid = u.uid;
                        HlCell(0, u.lane, u.row, new Color(120f / 255f, 180f / 255f, 240f / 255f, 150f / 255f),
                            () => OnUnitClick(uid));
                    }
                }
                else if (tm == TargetMode.EnemyLane || tm == TargetMode.OwnLane)
                {
                    bool enemyLane = tm == TargetMode.EnemyLane;
                    _mode.kind = ModeKind.Targeting;
                    _mode.iid = iid;
                    _mode.svc = svc;
                    Ui.SetLabel(_hintLabel, enemyLane ? "选择一条敌方车道" : "选择一条我方车道");
                    for (int lane = 0; lane < 3; lane++)
                    {
                        for (int row = 0; row < 2; row++)
                        {
                            int l = lane, r = row;
                            Color hl = enemyLane
                                ? new Color(230f / 255f, 100f / 255f, 60f / 255f, 130f / 255f)
                                : new Color(150f / 255f, 220f / 255f, 120f / 255f, 130f / 255f);
                            if (enemyLane) HlCell(1, lane, row, hl, () => OnEnemyCellClick(l, r));
                            else HlCell(0, lane, row, hl, () => OnOwnCellClick(l, r));
                        }
                    }
                }
            }
            RebuildHand();
        }

        private static string KwNameOf(SpellKind s)
        {
            Kw k;
            return Spells.TryKw(s, out k) ? Kws.Name(k) : "";
        }

        private void OnOwnCellClick(int lane, int row)
        {
            if (!CanInteract) return;
            if (_mode.kind == ModeKind.Targeting && Spells.TargetOf(_mode.svc) == TargetMode.OwnLane)
            {
                int sid = _mode.iid;
                if (_battle.PlaySpell(sid, -1, lane))
                {
                    ClearMode();
                    StartCoroutine(PlayEvents(_battle.TakeEvents()));
                }
                return;
            }
            if (_mode.kind == ModeKind.Placing)
            {
                int iid = _mode.iid;
                if (_battle.PlayMinion(iid, lane, row))
                {
                    ClearMode();
                    StartCoroutine(PlayEvents(_battle.TakeEvents()));
                }
                else RejectHand(iid, "这个位置已有随从，请选择发光空格");
                return;
            }
            Unit u = _battle.UnitAt(Side.Player, lane, row);
            if (u != null) OnUnitClick(u.uid);
        }

        private void OnEnemyCellClick(int lane, int row)
        {
            if (!CanInteract) return;
            if (_mode.kind == ModeKind.Placing)
            { RejectHand(_mode.iid, "只能部署到我方发光空格"); return; }
            if (_mode.kind == ModeKind.Targeting && Spells.TargetOf(_mode.svc) == TargetMode.EnemyLane)
            {
                int iid = _mode.iid;
                if (_battle.PlaySpell(iid, -1, lane))
                {
                    ClearMode();
                    StartCoroutine(PlayEvents(_battle.TakeEvents()));
                }
                return;
            }
            Unit u = _battle.UnitAt(Side.Enemy, lane, row);
            if (u != null) OnUnitClick(u.uid);
        }

        private void OnUnitClick(int uid)
        {
            if (!CanInteract) return;
            Unit u = _battle.UnitBy(uid);
            if (u == null) return;
            if (_mode.kind == ModeKind.Placing)
            { RejectHand(_mode.iid, "请选择我方发光空格，已有随从的位置不能部署"); return; }

            // 铭刻目标
            if (_mode.kind == ModeKind.Targeting && Spells.TargetOf(_mode.svc) == TargetMode.OwnUnit)
            {
                if (u.side != Side.Player) { Ui.SetLabel(_hintLabel, "只能铭刻我方随从"); return; }
                int iid = _mode.iid;
                if (_battle.PlaySpell(iid, uid, -1))
                {
                    ClearMode();
                    StartCoroutine(PlayEvents(_battle.TakeEvents()));
                }
                return;
            }

            // 敌方随从：看详情
            if (u.side == Side.Enemy)
            {
                Overlays.ShowCardDetail(_app, new CardData
                {
                    name = u.name, cost = 0, atk = u.atk, hp = u.hp, kws = u.kws,
                    artIds = u.artIds, type = CardType.Minion, rarity = 0, text = "敌方随从",
                });
                return;
            }

            // 融合流程
            if (_mode.kind == ModeKind.Fusing)
            {
                Unit first = _battle.UnitBy(_mode.uid);
                if (first == null || first.uid == u.uid) { ClearMode(); return; }
                if (_battle.CanFuse(first.uid, u.uid))
                {
                    FusePreview p = _battle.FusePreview(first.uid, u.uid);
                    int keep = first.uid, other = u.uid;
                    Overlays.ShowFuseConfirm(_app, new FusePreviewData
                    {
                        name = p.name, atk = p.atk, hp = p.hp, kws = p.kws, artIds = p.artIds,
                        costText = p.cost == 0 ? "催化剂生效：本次融合免费" : "消耗 " + p.cost + " 点能量",
                    },
                    () =>
                    {
                        if (_battle.Fuse(keep, other))
                        {
                            ClearMode();
                            StartCoroutine(PlayEvents(_battle.TakeEvents()));
                        }
                    },
                    () => ClearMode());
                }
                return;
            }

            ClearMode();
            SetInfo(u.name, new[] { "攻" + u.atk + " 血" + u.hp + "/" + u.maxHp, CardView.KwLines(u.kws) });

            // 进入融合选择
            List<Unit> candidates = new List<Unit>();
            foreach (Unit o in _battle.Alive(Side.Player))
                if (_battle.CanFuse(u.uid, o.uid)) candidates.Add(o);

            if (candidates.Count > 0)
            {
                _mode.kind = ModeKind.Fusing;
                _mode.uid = u.uid;
                HlCell(0, u.lane, u.row, new Color(240f / 255f, 200f / 255f, 90f / 255f, 150f / 255f));
                foreach (Unit o in candidates)
                {
                    int ouid = o.uid;
                    HlCell(0, o.lane, o.row, new Color(120f / 255f, 230f / 255f, 140f / 255f, 150f / 255f),
                        () => OnUnitClick(ouid));
                }
                Ui.SetLabel(_hintLabel, "融合「" + u.name + "」：点击相邻发光随从（消耗 " + _battle.FuseCost() + " 能量）");
            }
            else
            {
                Ui.SetLabel(_hintLabel,
                    !_battle.FuseUnlocked() ? "需要先打出「融合催化剂」才能战斗内融合"
                    : _battle.energy < _battle.FuseCost() ? "能量不足，无法融合"
                    : "没有可融合的相邻随从");
            }
        }

        // ================= 特效 =================
        private void Floatie(string text, Color color, float x, float y, int size = 28)
        {
            Text f = Instantiate(_floatingTextPrefab, _fxLayer, false);
            f.text = text; f.fontSize = size; f.color = color;
            f.rectTransform.anchoredPosition = new Vector2(x, y);
            StartCoroutine(FloatieRoutine(f, x, y));
        }

        private IEnumerator FloatieRoutine(Text label, float x, float y)
        {
            const float dur = 0.7f;
            float t = 0f;
            Color baseColor = label.color;
            while (t < dur)
            {
                if (label == null) yield break;
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                label.rectTransform.anchoredPosition = new Vector2(x, y + 70f * k);
                Color c = baseColor;
                c.a = k < 0.35f ? 1f : Mathf.Lerp(1f, 0f, (k - 0.35f) / 0.65f);
                label.color = c;
                yield return null;
            }
            if (label != null) Destroy(label.gameObject);
        }

        private void Banner(string text, Color color)
        {
            Text b = Instantiate(_floatingTextPrefab, _fxLayer, false);
            b.text = text; b.fontSize = 44; b.color = color;
            b.rectTransform.anchoredPosition = new Vector2(0, _worldStage && _worldStage.Paired ? 110 : 90);
            if (text == "敌方回合")
            {
                b.fontSize = 36;
                Ui.Decoration(b.transform, "UI_装饰条-右", 254, 0, 348, 36);
                Ui.Decoration(b.transform, "UI_装饰条-右", -254, 0, 348, 36).rectTransform.localScale = new Vector3(-1, 1, 1);
            }
            StartCoroutine(BannerRoutine(b));
        }

        private IEnumerator BannerRoutine(Text b)
        {
            var group = b.gameObject.AddComponent<CanvasGroup>();
            float t = 0f;
            while (t < 0.15f)
            {
                if (b == null) yield break;
                t += Time.deltaTime;
                group.alpha = Mathf.Clamp01(t / 0.15f);
                yield return null;
            }
            t = 0f;
            while (t < 0.45f)
            {
                if (b == null) yield break;
                t += Time.deltaTime;
                yield return null;
            }
            t = 0f;
            while (t < 0.25f)
            {
                if (b == null) yield break;
                t += Time.deltaTime;
                group.alpha = 1f - Mathf.Clamp01(t / 0.25f);
                yield return null;
            }
            if (b != null) Destroy(b.gameObject);
        }

        private void Shake(float strength)
        {
            if (_worldStage) return;
            if (_shake != null) StopCoroutine(_shake);
            _shake = StartCoroutine(ShakeRoutine(strength));
        }

        private IEnumerator ShakeRoutine(float strength)
        {
            float[] durs = { 0.04f, 0.04f, 0.04f, 0.05f };
            Vector2[] pts =
            {
                new Vector2(strength, -strength * 0.6f),
                new Vector2(-strength * 0.8f, strength * 0.5f),
                new Vector2(strength * 0.5f, strength * 0.3f),
                Vector2.zero,
            };
            for (int i = 0; i < pts.Length; i++)
            {
                if (_root == null) yield break;
                Vector2 from = _root.anchoredPosition;
                float t = 0f;
                while (t < durs[i])
                {
                    if (_root == null) yield break;
                    t += Time.deltaTime;
                    _root.anchoredPosition = Vector2.Lerp(from, pts[i], Mathf.Clamp01(t / durs[i]));
                    yield return null;
                }
            }
        }

        private void VortexAt(float x, float y)
        {
            Image v = Instantiate(_vortexPrefab, _fxLayer, false);
            v.rectTransform.anchoredPosition = new Vector2(x, y);
            StartCoroutine(VortexRoutine(v.rectTransform));
        }

        private IEnumerator VortexRoutine(RectTransform v)
        {
            const float dur = 0.55f;
            float t = 0f;
            while (t < dur)
            {
                if (v == null) yield break;
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                v.localScale = Vector3.one * Mathf.Lerp(1f, 5f, k);
                v.localRotation = Quaternion.Euler(0f, 0f, 280f * k);
                yield return null;
            }
            if (v != null) Destroy(v.gameObject);
        }

        private IEnumerator ScaleTo(RectTransform rt, float target, float dur)
        {
            float t = 0f;
            float from = rt.localScale.x;
            while (t < dur)
            {
                if (rt == null) yield break;
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                rt.localScale = Vector3.one * Mathf.Lerp(from, target, k);
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one * target;
        }

        private IEnumerator FadeGraphic(Graphic g, float dur, System.Action onDone)
        {
            if (g == null) yield break;
            float t = 0f;
            Color baseColor = g.color;
            while (t < dur)
            {
                if (g == null) yield break;
                t += Time.deltaTime;
                Color c = baseColor;
                c.a = baseColor.a * (1f - Mathf.Clamp01(t / dur));
                g.color = c;
                yield return null;
            }
            if (onDone != null) onDone();
        }

        // ================= 事件播放 =================
        private Unit FindUnit(int uid)
        {
            foreach (Unit u in _display.units) if (u.uid == uid) return u;
            return null;
        }

        private RectTransform GetView(int uid)
        {
            RectTransform v;
            if (_unitViews.TryGetValue(uid, out v) && v != null) return v;
            return null;
        }

        private Vector2 UnitPos(int uid)
        {
            RectTransform v = GetView(uid);
            if (v != null) return v.anchoredPosition;
            foreach (Unit u in _display.units)
                if (u.uid == uid) return CellPos((int)u.side, u.lane, u.row);
            return Vector2.zero;
        }

        private Vector2 HeroPos(int side)
        {
            return _fxLayer.InverseTransformPoint((side == 0 ? _phHpLabel : _ehHpLabel).transform.position);
        }


        private IEnumerator PlayEvents(List<Ev> events)
        {
            _anim = true;
            RefreshControls();
            try
            {
                foreach (Ev ev in events)
                {
                    if (!_shown || !_root) yield break;
                    if (ev.t == "strike" || ev.t == "counter")
                    {
                        float recovery = _attackRecoverAt - Time.time;
                        if (recovery > 0f) yield return new WaitForSeconds(recovery);
                    }
                    if (ev.State != null) _display = ev.State;
                    if (_worldStage && ev.t == "fuse")
                    {
                        yield return WorldFusion(ev);
                        continue;
                    }
                    float wait = HandleEvent(ev);
                    UpdateHud();
                    if (wait > 0f) yield return new WaitForSeconds(wait);
                    else yield return null;
                }
                float tail = _attackRecoverAt - Time.time;
                if (tail > 0f) yield return new WaitForSeconds(tail);
                _display = BattleSnapshot.Capture(_battle);
                RebuildHand();
                UpdateHud();
                UpdateIntent();
                UpdateTerrain();
                if (_battle.over != BattleResult.None && !_ended)
                {
                    _ended = true;
                    yield return new WaitForSeconds(0.45f);
                    if (_shown && _root) _app.OnBattleEnd(_battle.over == BattleResult.Win, _nodeId);
                }
            }
            finally
            {
                _anim = false;
                if (_shown && _root) RefreshControls();
            }
        }

        private float HandleEvent(Ev e)
        {
            switch (e.t)
            {
                case "turnStart":
                    UpdateHud(); UpdateIntent(); RebuildHand();
                    Ui.SetLabel(_hintLabel, "你的回合 · 点牌拿起，右键 / Esc 取消，空格结束回合");
                    return 0.15f;

                case "energy":
                    RebuildHand();
                    UpdateHud();
                    return 0f;

                case "draw":
                    RebuildHand();
                    Sound("draw");
                    return 0.18f;

                case "noDraw":
                    if (e.S("reason") == "full") { Overlays.Toast(_app, "手牌已满，无法抽牌"); return 0.25f; }
                    return 0f;

                case "reshuffle":
                    Overlays.Toast(_app, "弃牌堆洗回牌库");
                    return 0.25f;

                case "deploy":
                {
                    Unit unit = FindUnit(e.I("uid"));
                    RectTransform card = unit != null && unit.side == Side.Player ? TakeHandCard(unit.cardIid) : null;
                    RebuildHand();
                    if (unit != null) StartCoroutine(DealUnitRoutine(unit, card));
                    return Mathf.Max(0.24f, _dealDuration + 0.06f);
                }

                case "bcry":
                {
                    Vector2 p = UnitPos(e.I("uid"));
                    Floatie("战吼！", C.gold, p.x, p.y + 30f);
                    return 0.3f;
                }

                case "strike":
                {
                    RectTransform v = GetView(e.I("uid"));
                    Vector2 from = UnitPos(e.I("uid"));
                    Vector2 to = e.S("tKind") == "hero" ? HeroPos(e.I("tSide")) : UnitPos(e.I("tUid"));
                    bool world = _worldStage && WorldStrike(e.I("uid"), WorldTarget(e.I("tUid"), e.I("tSide"), e.I("laneTo")));
                    if (!world && v != null) StartCoroutine(LungeRoutine(v, from, to));
                    _attackRecoverAt = Time.time + _attackDuration;
                    return _attackImpactTime;
                }

                case "unitDmg":
                {
                    int uid = e.I("uid");
                    Unit u = FindUnit(uid);
                    Vector2 p = UnitPos(uid);
                    Floatie("-" + e.I("amount"), C.red, p.x, p.y + 20f);
                    if (u != null && !u.dead) RebuildUnitView(u);
                    FlashAt(p, C.red);
                    WorldImpact(uid, false);
                    Sound("hit");
                    return 0.13f;
                }

                case "unitHeal":
                {
                    int uid = e.I("uid");
                    Unit u = FindUnit(uid);
                    Vector2 p = UnitPos(uid);
                    Floatie("+" + e.I("amount"), C.green, p.x, p.y + 20f);
                    if (u != null && !u.dead) RebuildUnitView(u);
                    return 0.2f;
                }

                case "shieldPop":
                {
                    int uid = e.I("uid");
                    Unit u = FindUnit(uid);
                    Vector2 p = UnitPos(uid);
                    Floatie("圣盾抵挡！", C.gold, p.x, p.y + 20f, 24);
                    FlashAt(p, C.gold);
                    WorldImpact(uid, true);
                    Sound("shield");
                    if (u != null && !u.dead) RebuildUnitView(u);
                    return 0.28f;
                }

                case "thorns":
                {
                    Vector2 p = UnitPos(e.I("uid"));
                    Floatie("荆棘反伤", new Color32(150, 220, 120, 255), p.x, p.y + 20f, 20);
                    return 0.2f;
                }

                case "counter":
                {
                    int source = e.I("fromUid");
                    RectTransform attacker = GetView(source);
                    Vector2 from = UnitPos(source);
                    bool world = _worldStage && WorldStrike(source, WorldTarget(e.I("uid"), 0, 1));
                    if (!world && attacker) StartCoroutine(LungeRoutine(attacker, from, UnitPos(e.I("uid"))));
                    Floatie("反击", C.dim, from.x, from.y + 35f, 20);
                    _attackRecoverAt = Time.time + _attackDuration;
                    return _attackImpactTime;
                }

                case "terrainClear":
                    UpdateTerrain();
                    return 0.1f;

                case "die":
                {
                    Sound("death");
                    if (_worldStage) StartCoroutine(_worldStage.FadeDefeat(e.I("uid")));
                    RectTransform v = GetView(e.I("uid"));
                    if (v != null)
                    {
                        StartCoroutine(ScaleTo(v, 0.3f, 0.2f));

                        // 立绘与图标是子节点，一并淡出
                        foreach (Graphic g in v.GetComponentsInChildren<Graphic>())
                            StartCoroutine(FadeGraphic(g, 0.25f, null));
                        RectTransform dying = v;
                        StartCoroutine(DelayedDestroy(dying.gameObject, 0.26f));
                        _unitViews.Remove(e.I("uid"));
                    }
                    return 0.3f;
                }

                case "reborn":
                {
                    Unit u = FindUnit(e.I("uid"));
                    if (u != null)
                    {
                        RebuildUnitView(u);
                        Vector2 p = UnitPos(e.I("uid"));
                        Floatie("复生！", C.gold, p.x, p.y + 30f);
                    }
                    return 0.34f;
                }

                case "heroDmg":
                {
                    Vector2 p = HeroPos(e.I("side"));
                    Floatie("-" + e.I("amount"), C.red, p.x, p.y, 34);
                    Shake(e.I("side") == 0 ? 9f : 6f);
                    Sound("hit");
                    UpdateHud();
                    return 0.34f;
                }

                case "heroHeal":
                {
                    Vector2 p = HeroPos(e.I("side"));
                    Floatie("+" + e.I("amount"), C.green, p.x, p.y);
                    UpdateHud();
                    return 0.22f;
                }

                case "fuse":
                {
                    Sound("fuse");
                    Unit u = FindUnit(e.I("uid"));
                    Vector2 p = u != null ? CellPos((int)u.side, u.lane, u.row) : Vector2.zero;

                    // 两个源单位吸入中心
                    int[] srcs = { e.I("aUid"), e.I("bUid") };
                    foreach (int src in srcs)
                    {
                        RectTransform v = GetView(src);
                        if (v != null)
                        {
                            StartCoroutine(SuctionRoutine(v, p));
                            _unitViews.Remove(src);
                        }
                    }
                    VortexAt(p.x, p.y);
                    Shake(8f);

                    if (u != null)
                    {
                        Unit captured = u;
                        StartCoroutine(DelayedRebuild(captured, 0.42f));
                    }
                    Banner(e.B("boss") ? "BOSS 融合了它的随从！" : "融合！", e.B("boss") ? C.red : C.gold);
                    return 0.9f;
                }

                case "terrain":
                    UpdateTerrain();
                    Banner("场地变化：" + Terrains.Name(e.G("kind", TerrainKind.Lava)), C.blue);
                    return 0.4f;

                case "tick":
                    return 0.1f;

                case "catalyst":
                    Banner("融合催化剂已激活", C.gold);
                    return 0.45f;

                case "inscribe":
                {
                    int uid = e.I("uid");
                    Unit u = FindUnit(uid);
                    if (u != null) RebuildUnitView(u);
                    Vector2 p = UnitPos(uid);
                    Floatie("+" + Kws.Name(e.G("kw", Kw.Taunt)), C.blue, p.x, p.y + 30f);
                    return 0.32f;
                }

                case "enemyTurn":
                    Ui.SetLabel(_hintLabel, "敌方行动中 · 等待结算");
                    Banner("敌方回合", Color.white);
                    return 0.6f;

                case "sudden":
                    Banner("决战期！双方英雄 -" + e.I("dmg"), C.red);
                    return 0.6f;

                case "lampHold":
                    if (_worldStage && e.B("scored")) _worldStage.PlayLampScoreEffect(e.I("lane"));
                    if (!_includeChapterFollowUp && e.B("scored")) Sound("shield");
                    Banner($"守灯 {_display.lampScore}/{_battle.LampRequired}", C.gold);
                    return 0.35f;

                case "lampCurse":
                    Banner(e.I("dmg") == 0 ? "灯火稳住了" : $"灯咒 · −{e.I("dmg")} 生命", C.gold);
                    return 0.35f;

                case "end":
                    Banner(e.B("win") ? _battle.HoldingLamp ? "守灯结束" : "战 斗 胜 利 ！" :
                        _battle.IsShrineTrial ? "中前排未守住" : "英雄倒下了…",
                        e.B("win") ? C.gold : C.red);
                    return 0.6f;
            }
            return 0f;
        }


        private IEnumerator LungeRoutine(RectTransform view, Vector2 from, Vector2 target)
        {
            Vector2 direction = (target - from).normalized;
            Vector2 windup = from - direction * 13f;
            Vector2 peak = Vector2.Lerp(from, target, 0.72f);
            const float prepare = 0.035f;
            float impact = Mathf.Max(prepare + 0.01f, _attackImpactTime);
            float duration = Mathf.Max(impact + 0.08f, _attackDuration);
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                if (!view) yield break;
                if (elapsed < prepare)
                    view.anchoredPosition = Vector2.Lerp(from, windup, elapsed / prepare);
                else if (elapsed < impact)
                {
                    float k = (elapsed - prepare) / (impact - prepare);
                    view.anchoredPosition = Vector2.Lerp(windup, peak, k * k);
                }
                else
                {
                    float k = Mathf.Clamp01((elapsed - impact) / (duration - impact));
                    view.anchoredPosition = Vector2.Lerp(peak, from, 1f - Mathf.Pow(1f - k, 3f));
                }
                yield return null;
            }
            if (view) view.anchoredPosition = from;
        }

        private IEnumerator SuctionRoutine(RectTransform v, Vector2 target)
        {
            Vector2 from = v.anchoredPosition;
            float t = 0f;
            while (t < 0.26f)
            {
                if (v == null) yield break;
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 0.26f);
                v.anchoredPosition = Vector2.Lerp(from, target, k);
                v.localScale = Vector3.one * Mathf.Lerp(1f, 0.2f, k);
                yield return null;
            }
            if (v != null) Destroy(v.gameObject);
        }

        private IEnumerator DelayedRebuild(Unit u, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!_shown || _root == null) yield break;
            RebuildUnitView(u);
            RectTransform v = GetView(u.uid);
            if (v != null)
            {
                v.localScale = Vector3.one * 0.2f;
                yield return StartCoroutine(ScaleTo(v, 1.15f, 0.22f));
                yield return StartCoroutine(ScaleTo(v, 1f, 0.1f));
            }
        }

        private IEnumerator DelayedDestroy(GameObject go, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (go != null) Destroy(go);
        }
    }
}
