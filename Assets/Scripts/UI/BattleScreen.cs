// 战斗屏：战场网格 + 手牌 + 融合 + 事件动画播放（对应 Cocos 工程的 ScreenBattle.ts）
using System.Collections;
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    public class BattleScreen : MonoBehaviour
    {
        private const float CellW = 214f;
        private const float CellH = 142f;

        private static float LaneX(int lane) { return (lane - 1) * 230f; }

        private static float RowY(int side, int row)
        {
            if (side == 1) return row == 0 ? 180f : 330f;
            return row == 0 ? -15f : -165f;
        }

        private enum ModeKind { Idle, Placing, Targeting, Fusing }

        private class Mode
        {
            public ModeKind kind = ModeKind.Idle;
            public int iid = -1;
            public ServiceKind svc = ServiceKind.None;
            public int uid = -1;

            public void Reset()
            {
                kind = ModeKind.Idle;
                iid = -1;
                svc = ServiceKind.None;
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

        private RectTransform _root, _unitLayer, _terrainLayer, _hlLayer, _handLayer, _fxLayer;
        private RectTransform _intentContent, _infoContent;
        private Text _ehHpLabel, _phHpLabel, _energyLabel, _pileLabel, _roundLabel, _hintLabel;
        private Image _endBtn;

        private readonly Mode _mode = new Mode();
        private readonly Dictionary<int, RectTransform> _unitViews = new Dictionary<int, RectTransform>();
        private readonly Dictionary<int, RectTransform> _handCards = new Dictionary<int, RectTransform>();

        private readonly Color LaneName = C.text;

        // ================= 构建 =================
        public void Show(IApp app, string nodeId)
        {
            _app = app;
            _nodeId = nodeId;
            _shown = true;
            _anim = false;
            _ended = false;
            _mode.Reset();
            _unitViews.Clear();
            _handCards.Clear();

            _root = (RectTransform)transform;
            _root.gameObject.SetActive(true);
            Ui.Clear(_root);

            _enc = app.Run.EncounterOf(nodeId);
            _battle = new Battle(app.Run, _enc);
            _battle.TakeEvents(); // 初始事件直接全量渲染，不播动画

            Ui.Pic(_root, _enc.bossBg ? "战场_背景_BOSS" : "战场_背景_普通", 1920, 1080);
            Image shade = Ui.Box(_root, 1920, 1080, new Color(0f, 0f, 0f, 70f / 255f));
            Ui.On(shade.gameObject, () => { if (!_anim) ClearMode(); });

            RectTransform boardLayer = Ui.Node(_root, "board");
            _terrainLayer = Ui.Node(_root, "terrain");
            _unitLayer = Ui.Node(_root, "units");
            _hlLayer = Ui.Node(_root, "highlights");
            RectTransform hudLayer = Ui.Node(_root, "hud");
            _handLayer = Ui.Node(_root, "hand");
            _fxLayer = Ui.Node(_root, "fx");

            // ---------- 战场格子 ----------
            for (int side = 0; side <= 1; side++)
            {
                for (int lane = 0; lane < 3; lane++)
                {
                    for (int row = 0; row < 2; row++)
                    {
                        Image cell = Ui.Pic(boardLayer, "战场_格子地块", CellW, CellH, LaneX(lane), RowY(side, row));
                        Ui.SetAlpha(cell, side == 0 ? 1f : 0.78f);
                        int l = lane, r = row, s = side;
                        if (side == 0) Ui.On(cell.gameObject, () => OnOwnCellClick(l, r));
                        else Ui.On(cell.gameObject, () => OnEnemyCellClick(l, r));
                    }
                }
            }
            Ui.Label(_root, "—— 敌 方 ——", 18, C.dim, 470, 255);
            Ui.Label(_root, "—— 我 方 ——", 18, C.dim, 470, -90);

            // ---------- HUD ----------
            RectTransform ehPanel = Ui.Panel(hudLayer, 300, 170, -760, 400);
            Ui.Pic(ehPanel, _enc.heroArt, 92, 92, -84, 8);
            Ui.Label(ehPanel, _enc.name, 20, C.text, 40, 40, true);
            Image ehHp = Ui.Pic(ehPanel, "图标_血量红心", 40, 40, -10, -20);
            _ehHpLabel = Ui.Label(ehHp.transform, _battle.enemyHeroHp + "/" + _enc.heroHp, 24, Color.white, 62, 0, true);
            Ui.Label(ehPanel, "车道空虚时将直击你的英雄", 14, C.dim, 0, -64);

            RectTransform phPanel = Ui.Panel(hudLayer, 300, 190, -760, -140);
            Ui.Pic(phPanel, "头像_玩家首领", 92, 92, -84, 16);
            Ui.Label(phPanel, "驯兽师", 20, C.gold, 40, 52, true);
            Image phHp = Ui.Pic(phPanel, "图标_血量红心", 40, 40, -10, -4);
            _phHpLabel = Ui.Label(phHp.transform, app.Run.heroHp + "/" + app.Run.heroMax, 24, Color.white, 62, 0, true);
            Image en = Ui.Pic(phPanel, "图标_费用水晶", 40, 40, -10, -52);
            _energyLabel = Ui.Label(en.transform, _battle.energy + "/" + _battle.energyCap, 24, new Color32(140, 200, 255, 255), 62, 0, true);

            _pileLabel = Ui.Label(hudLayer, "", 18, C.dim, -760, -280);
            _roundLabel = Ui.Label(hudLayer, "回合 " + _battle.round, 30, C.text, 0, 495, true);

            RectTransform intentPanel = Ui.Panel(hudLayer, 470, 240, 680, 390);
            _intentContent = Ui.Node(intentPanel, "content");

            _endBtn = Ui.Pic(hudLayer, "UI_回合结束按钮", 140, 140, 800, -60);
            Ui.Label(_endBtn.transform, "结束回合", 20, C.text, 0, -86, true);
            Ui.On(_endBtn.gameObject, () =>
            {
                if (_anim || _ended || _battle.over != BattleResult.None) return;
                ClearMode();
                _battle.EndTurn();
                StartCoroutine(PlayEvents(_battle.TakeEvents()));
            });

            _hintLabel = Ui.Label(hudLayer, "", 22, C.gold, 0, -320);

            RectTransform infoPanel = Ui.Panel(hudLayer, 440, 260, 690, -420);
            _infoContent = Ui.Node(infoPanel, "content");
            SetInfo("提示", new[] { "点手牌选中 → 点我方空格部署", "点我方随从 → 选相邻随从融合", "点击敌方随从查看详情" });

            // ---------- 初始渲染 ----------
            RenderAllUnits();
            RebuildHand();
            UpdateHud();
            UpdateIntent();
            UpdateTerrain();
        }

        public void Hide()
        {
            _shown = false;
            StopAllCoroutines();
            gameObject.SetActive(false);
        }

        // ================= 渲染 =================
        private Vector2 CellPos(int side, int lane, int row)
        {
            return new Vector2(LaneX(lane), RowY(side, row));
        }

        private void RebuildUnitView(Unit u)
        {
            RectTransform old;
            if (_unitViews.TryGetValue(u.uid, out old) && old != null)
            {
                old.gameObject.SetActive(false);
                old.SetParent(null, false);
                Destroy(old.gameObject);
            }
            _unitViews.Remove(u.uid);
            if (u.dead) return;

            Vector2 p = CellPos((int)u.side, u.lane, u.row);
            RectTransform v = CardView.BuildUnit(_unitLayer, u, p.x, p.y);
            _unitViews[u.uid] = v;
            int uid = u.uid;
            Ui.On(v.gameObject, () => OnUnitClick(uid));
        }

        private void RenderAllUnits()
        {
            foreach (KeyValuePair<int, RectTransform> kv in _unitViews)
            {
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            }
            _unitViews.Clear();
            foreach (Unit u in _battle.units) if (!u.dead) RebuildUnitView(u);
        }

        private void UpdateTerrain()
        {
            Ui.Clear(_terrainLayer);
            for (int side = 0; side <= 1; side++)
            {
                TerrainState ts = _battle.terrain[side];
                for (int lane = 0; lane < 3; lane++)
                {
                    TerrainKind? k = ts.lanes[lane];
                    if (k == null) continue;
                    for (int row = 0; row < 2; row++)
                    {
                        Image o = Ui.Pic(_terrainLayer, Ui.TerrainArt[k.Value], CellW - 8f, CellH - 8f, LaneX(lane), RowY(side, row));
                        Ui.SetAlpha(o, 120f / 255f);
                    }
                }
                for (int row = 0; row < 2; row++)
                {
                    TerrainKind? k = ts.rows[row];
                    if (k == null) continue;
                    for (int lane = 0; lane < 3; lane++)
                    {
                        Image o = Ui.Pic(_terrainLayer, Ui.TerrainArt[k.Value], CellW - 8f, CellH - 8f, LaneX(lane), RowY(side, row));
                        Ui.SetAlpha(o, 120f / 255f);
                    }
                }
            }
        }

        private void UpdateIntent()
        {
            Ui.Clear(_intentContent);
            Ui.Label(_intentContent, "敌方意图", 24, new Color32(230, 150, 130, 255), 0, 88, true);
            Intent it = _battle.GetIntent();
            float y = 44f;
            string[] laneName = { "左路", "中路", "右路" };
            string[] rowName = { "前排", "后排" };
            int shown = 0;
            foreach (IntentDeploy d in it.deploys)
            {
                if (shown >= 3) break;
                shown++;
                Ui.Pic(_intentContent, "图标_意图_将部署", 30, 30, -190, y);
                Ui.Label(_intentContent, "将部署 " + d.name + " → " + laneName[d.lane] + rowName[d.row], 18, LaneName, 10, y);
                y -= 40f;
            }
            if (it.willFuse)
            {
                Ui.Pic(_intentContent, "图标_意图_BOSS融合", 30, 30, -190, y);
                Ui.Label(_intentContent, "BOSS 将融合它的随从！", 18, C.gold, 10, y, true);
                y -= 40f;
            }
            Ui.Pic(_intentContent, "图标_意图_将攻击", 30, 30, -190, y);
            Ui.Label(_intentContent, it.attackers + " 个敌方随从将进攻", 18, LaneName, 10, y);
        }

        private void UpdateHud()
        {
            Ui.SetLabel(_ehHpLabel, Mathf.Max(0, _battle.enemyHeroHp) + "/" + _enc.heroHp);
            Ui.SetLabel(_phHpLabel, Mathf.Max(0, _app.Run.heroHp) + "/" + _app.Run.heroMax);
            Ui.SetLabel(_energyLabel, _battle.energy + "/" + _battle.energyCap);
            Ui.SetLabel(_roundLabel, "回合 " + _battle.round + (_battle.round > 12 ? " · 决战期!" : ""));
            Ui.SetLabel(_pileLabel, "牌库 " + _battle.drawPile.Count + " · 弃牌 " + _battle.discard.Count);
        }

        private void SetInfo(string title, string[] lines)
        {
            Ui.Clear(_infoContent);
            Ui.Label(_infoContent, title, 24, C.gold, 0, 96, true);
            float y = 56f;
            int n = 0;
            foreach (string ln in lines)
            {
                if (n >= 5) break;
                n++;
                Ui.Label(_infoContent, ln, 18, C.text, 0, y);
                y -= 36f;
            }
        }

        private void RebuildHand()
        {
            Ui.Clear(_handLayer);
            _handCards.Clear();

            List<CardInst> hand = _battle.hand;
            int n = hand.Count;
            float spacing = Mathf.Min(150f, n > 1 ? 1100f / (n - 1) : 150f);
            for (int i = 0; i < n; i++)
            {
                CardInst c = hand[i];
                float x = (i - (n - 1) / 2f) * spacing;
                bool selected = (_mode.kind == ModeKind.Placing || _mode.kind == ModeKind.Targeting) && _mode.iid == c.iid;
                RectTransform card = CardView.BuildCard(_handLayer, CardView.InstToData(c),
                    selected ? 0.86f : 0.72f, x, selected ? -415f : -450f);
                _handCards[c.iid] = card;

                if (_battle.energy < c.cost) Ui.SetGray(card.gameObject, true);
                int iid = c.iid;
                Ui.On(card.gameObject, () => OnHandClick(iid));
            }
        }

        // ================= 高亮 =================
        private void ClearHl()
        {
            Ui.Clear(_hlLayer);
        }

        private void HlCell(int side, int lane, int row, Color color, System.Action cb = null)
        {
            Vector2 p = CellPos(side, lane, row);
            Image h = Ui.Box(_hlLayer, CellW - 10f, CellH - 10f, color, p.x, p.y);
            h.raycastTarget = true;
            if (cb != null) Ui.On(h.gameObject, cb);
            StartCoroutine(PulseAlpha(h, color.a * 0.35f, color.a * 0.78f));
        }

        private IEnumerator PulseAlpha(Image img, float aMin, float aMax)
        {
            float t = 0f;
            while (img != null)
            {
                t += Time.deltaTime;
                float k = (Mathf.Sin(t * Mathf.PI / 0.5f) + 1f) * 0.5f;
                Ui.SetAlpha(img, Mathf.Lerp(aMin, aMax, k));
                yield return null;
            }
        }

        private void ClearMode()
        {
            _mode.Reset();
            ClearHl();
            Ui.SetLabel(_hintLabel, "");
            RebuildHand();
        }

        // ================= 交互 =================
        private void OnHandClick(int iid)
        {
            if (_anim || _ended || _battle.over != BattleResult.None) return;
            CardInst c = _battle.hand.Find(k => k.iid == iid);
            if (c == null) return;

            if ((_mode.kind == ModeKind.Placing || _mode.kind == ModeKind.Targeting) && _mode.iid == iid)
            {
                // 再点一次：无目标服务牌 = 使用；其余 = 取消
                if (_mode.kind == ModeKind.Targeting && _mode.svc == ServiceKind.None)
                {
                    if (_battle.PlayService(iid))
                    {
                        ClearMode();
                        StartCoroutine(PlayEvents(_battle.TakeEvents()));
                    }
                    return;
                }
                ClearMode();
                Overlays.ShowCardDetail(_app, CardView.InstToData(c));
                return;
            }

            ClearMode();
            SetInfo(c.name, new[]
            {
                c.IsMinion ? "费用" + c.cost + " 攻" + c.atk + " 血" + c.hp : "费用" + c.cost + " · 服务牌",
                CardView.KwLines(c.kws),
                c.text,
            });

            if (_battle.energy < c.cost) { Ui.SetLabel(_hintLabel, "能量不足"); return; }

            if (c.IsMinion)
            {
                _mode.kind = ModeKind.Placing;
                _mode.iid = iid;
                Ui.SetLabel(_hintLabel, "部署「" + c.name + "」：点击我方发光空格（再点它一次看详情）");
                for (int lane = 0; lane < 3; lane++)
                {
                    for (int row = 0; row < 2; row++)
                    {
                        if (_battle.UnitAt(Side.Player, lane, row) == null)
                        {
                            int l = lane, r = row;
                            HlCell(0, lane, row, new Color(90f / 255f, 220f / 255f, 120f / 255f, 150f / 255f),
                                () => OnOwnCellClick(l, r));
                        }
                    }
                }
            }
            else
            {
                ServiceKind svc = c.service;
                if (svc == ServiceKind.Catalyst || svc == ServiceKind.HolyBackrow)
                {
                    _mode.kind = ModeKind.Targeting;
                    _mode.iid = iid;
                    _mode.svc = ServiceKind.None;
                    Ui.SetLabel(_hintLabel, "再次点击「" + c.name + "」确认使用");
                }
                else if (svc == ServiceKind.InscribeGuard || svc == ServiceKind.InscribeLifesteal)
                {
                    _mode.kind = ModeKind.Targeting;
                    _mode.iid = iid;
                    _mode.svc = svc;
                    Ui.SetLabel(_hintLabel, "选择一名我方随从铭刻");
                    foreach (Unit u in _battle.Alive(Side.Player))
                    {
                        int uid = u.uid;
                        HlCell(0, u.lane, u.row, new Color(120f / 255f, 180f / 255f, 240f / 255f, 150f / 255f),
                            () => OnUnitClick(uid));
                    }
                }
                else if (svc == ServiceKind.LavaLane)
                {
                    _mode.kind = ModeKind.Targeting;
                    _mode.iid = iid;
                    _mode.svc = svc;
                    Ui.SetLabel(_hintLabel, "选择一条敌方车道倾泻熔岩");
                    for (int lane = 0; lane < 3; lane++)
                    {
                        for (int row = 0; row < 2; row++)
                        {
                            int l = lane, r = row;
                            HlCell(1, lane, row, new Color(230f / 255f, 100f / 255f, 60f / 255f, 130f / 255f),
                                () => OnEnemyCellClick(l, r));
                        }
                    }
                }
            }
            RebuildHand();
        }

        private void OnOwnCellClick(int lane, int row)
        {
            if (_anim || _ended || _battle.over != BattleResult.None) return;
            if (_mode.kind == ModeKind.Placing)
            {
                int iid = _mode.iid;
                if (_battle.PlayMinion(iid, lane, row))
                {
                    ClearMode();
                    StartCoroutine(PlayEvents(_battle.TakeEvents()));
                }
                return;
            }
            Unit u = _battle.UnitAt(Side.Player, lane, row);
            if (u != null) OnUnitClick(u.uid);
        }

        private void OnEnemyCellClick(int lane, int row)
        {
            if (_anim || _ended || _battle.over != BattleResult.None) return;
            if (_mode.kind == ModeKind.Targeting && _mode.svc == ServiceKind.LavaLane)
            {
                int iid = _mode.iid;
                if (_battle.PlayService(iid, -1, lane))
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
            if (_anim || _ended || _battle.over != BattleResult.None) return;
            Unit u = _battle.UnitBy(uid);
            if (u == null) return;

            // 铭刻目标
            if (_mode.kind == ModeKind.Targeting &&
                (_mode.svc == ServiceKind.InscribeGuard || _mode.svc == ServiceKind.InscribeLifesteal))
            {
                if (u.side != Side.Player) { Ui.SetLabel(_hintLabel, "只能铭刻我方随从"); return; }
                int iid = _mode.iid;
                if (_battle.PlayService(iid, uid, -1))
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
                    _battle.energy < _battle.FuseCost() ? "能量不足，无法融合" : "没有可融合的相邻随从");
            }
        }

        // ================= 特效 =================
        private void Floatie(string text, Color color, float x, float y, int size = 28)
        {
            Text f = Ui.Label(_fxLayer, text, size, color, x, y, true);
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
            Text b = Ui.Label(_fxLayer, text, 44, color, 0, 90, true);
            StartCoroutine(BannerRoutine(b, color));
        }

        private IEnumerator BannerRoutine(Text b, Color baseColor)
        {
            float t = 0f;
            while (t < 0.15f)
            {
                if (b == null) yield break;
                t += Time.deltaTime;
                SetTextAlpha(b, baseColor, Mathf.Clamp01(t / 0.15f));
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
                SetTextAlpha(b, baseColor, 1f - Mathf.Clamp01(t / 0.25f));
                yield return null;
            }
            if (b != null) Destroy(b.gameObject);
        }

        private static void SetTextAlpha(Text t, Color baseColor, float a)
        {
            Color c = baseColor;
            c.a = a;
            t.color = c;
        }

        private void Shake(float strength)
        {
            StartCoroutine(ShakeRoutine(strength));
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
            Image v = Ui.Pic(_fxLayer, "特效_发光漩涡", 40, 40, x, y);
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
            foreach (Unit u in _battle.units) if (u.uid == uid) return u;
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
            foreach (Unit u in _battle.units)
                if (u.uid == uid) return CellPos((int)u.side, u.lane, u.row);
            return Vector2.zero;
        }

        private static Vector2 HeroPos(int side)
        {
            return side == 0 ? new Vector2(-760f, -140f) : new Vector2(-760f, 400f);
        }

        private IEnumerator PlayEvents(List<Ev> evs)
        {
            _anim = true;
            Ui.SetGray(_endBtn.gameObject, true);

            foreach (Ev e in evs)
            {
                if (!_shown || _root == null) yield break;
                float wait = HandleEvent(e);
                if (wait > 0f) yield return new WaitForSeconds(wait);
                else yield return null;
            }

            _anim = false;
            Ui.SetGray(_endBtn.gameObject, false);
            RebuildHand();
            UpdateHud();
            UpdateIntent();
            UpdateTerrain();

            if (_battle.over != BattleResult.None && !_ended)
            {
                _ended = true;
                yield return new WaitForSeconds(0.8f);
                if (_shown && _root != null)
                    _app.OnBattleEnd(_battle.over == BattleResult.Win, _nodeId);
            }
        }

        private float HandleEvent(Ev e)
        {
            switch (e.t)
            {
                case "turnStart":
                    UpdateHud(); UpdateIntent(); RebuildHand();
                    return 0.15f;

                case "energy":
                    UpdateHud();
                    return 0f;

                case "draw":
                    return 0f;

                case "noDraw":
                    if (e.S("reason") == "full") { Overlays.Toast(_app, "手牌已满，无法抽牌"); return 0.25f; }
                    return 0f;

                case "reshuffle":
                    Overlays.Toast(_app, "弃牌堆洗回牌库");
                    return 0.25f;

                case "deploy":
                {
                    Unit u = FindUnit(e.I("uid"));
                    if (u != null)
                    {
                        RebuildUnitView(u);
                        RectTransform v = GetView(u.uid);
                        if (v != null)
                        {
                            v.localScale = Vector3.one * 0.2f;
                            StartCoroutine(ScaleTo(v, 1f, 0.18f));
                        }
                    }
                    UpdateHud();
                    return 0.24f;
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
                    if (v != null) StartCoroutine(LungeRoutine(v, from, to));
                    return 0.26f;
                }

                case "unitDmg":
                {
                    int uid = e.I("uid");
                    Unit u = FindUnit(uid);
                    Vector2 p = UnitPos(uid);
                    Floatie("-" + e.I("amount"), C.red, p.x, p.y + 20f);
                    if (u != null && !u.dead) RebuildUnitView(u);
                    return 0.24f;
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
                    if (u != null && !u.dead) RebuildUnitView(u);
                    return 0.28f;
                }

                case "thorns":
                {
                    Vector2 p = UnitPos(e.I("uid"));
                    Floatie("荆棘反伤", new Color32(150, 220, 120, 255), p.x, p.y + 20f, 20);
                    return 0.2f;
                }

                case "die":
                {
                    RectTransform v = GetView(e.I("uid"));
                    if (v != null)
                    {
                        StartCoroutine(ScaleTo(v, 0.3f, 0.2f));
                        StartCoroutine(FadeGraphic(v.GetComponent<Graphic>(), 0.25f, null));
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
                    Shake(e.I("side") == 0 ? 12f : 7f);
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
                    Floatie("+" + Kws.Name(e.G("kw", Kw.Guard)), C.blue, p.x, p.y + 30f);
                    return 0.32f;
                }

                case "enemyTurn":
                    Banner("—— 敌方回合 ——", new Color32(230, 150, 130, 255));
                    return 0.6f;

                case "sudden":
                    Banner("决战期！双方英雄 -" + e.I("dmg"), C.red);
                    return 0.6f;

                case "end":
                    Banner(e.B("win") ? "战 斗 胜 利 ！" : "英雄倒下了…", e.B("win") ? C.gold : C.red);
                    return 0.6f;
            }
            return 0f;
        }

        private IEnumerator LungeRoutine(RectTransform v, Vector2 from, Vector2 to)
        {
            Vector2 peak = new Vector2(from.x + (to.x - from.x) * 0.3f, from.y + (to.y - from.y) * 0.3f);
            float t = 0f;
            while (t < 0.1f)
            {
                if (v == null) yield break;
                t += Time.deltaTime;
                v.anchoredPosition = Vector2.Lerp(from, peak, Mathf.Clamp01(t / 0.1f));
                yield return null;
            }
            t = 0f;
            while (t < 0.12f)
            {
                if (v == null) yield break;
                t += Time.deltaTime;
                v.anchoredPosition = Vector2.Lerp(peak, from, Mathf.Clamp01(t / 0.12f));
                yield return null;
            }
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
