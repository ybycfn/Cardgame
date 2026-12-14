using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CardGame.Core;
using CardGame.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.EditorTools
{
    /// <summary>回归验证：事件历史、实际 Prefab 按钮、卡牌生命周期与播放中 HUD。</summary>
    public static class BattleInteractionValidation
    {
        [Serializable]
        private class Results
        {
            public string status = "running";
            public string error;
            public List<string> passed = new List<string>();
        }

        private static Results _results;
        public static string Status { get; private set; } = "idle";
        private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string Report = "tools/interaction-validation/results.json";

        [MenuItem("CardGame/交互/验证事件快照")]
        public static void CheckSnapshots()
        {
            SnapshotChecks();
            Debug.Log("[交互验证] 事件快照：历史血量、死亡复生、英雄连续受伤与深拷贝通过。");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static EncounterDef Encounter()
        {
            return new EncounterDef { id = "validation", name = "验证", heroHp = 200,
                waves = new Wave[0], bossFuseTurns = new int[0] };
        }

        private static Unit Unit(int id, Side side, int lane, int attack, int health, params Kw[] kws)
        {
            return new Unit { uid = id, side = side, lane = lane, row = 0, name = "验证随从", species = "鼠",
                atk = attack, hp = health, maxHp = health, kws = kws, artIds = new[] { DB.Cards["squirrel"].art } };
        }

        private static void SnapshotChecks()
        {
            Battle battle = new Battle(Run.Create(), Encounter());
            battle.units.Add(Unit(70001, Side.Player, 0, 2, 10, Kw.Windfury));
            battle.units.Add(Unit(70002, Side.Enemy, 0, 0, 3, Kw.Reborn));
            battle.TakeEvents();
            BattleSnapshot before = BattleSnapshot.Capture(battle);
            battle.EndTurn();
            List<Ev> events = battle.TakeEvents();
            Ev[] damage = events.Where(e => e.t == "unitDmg" && e.I("uid") == 70002 && e.S("cause") == "attack").ToArray();
            Assert(damage.Length == 2, "风怒必须产生两次独立伤害");
            Assert(damage[0].State.units.Find(u => u.uid == 70002).hp == 1, "第一次受伤历史被后续结算覆盖");
            Assert(damage[1].State.units.Find(u => u.uid == 70002).hp == -1, "第二次伤害历史不正确");
            Ev death = events.First(e => e.t == "die" && e.I("uid") == 70002);
            Ev reborn = events.First(e => e.t == "reborn" && e.I("uid") == 70002);
            Assert(death.State.units.Find(u => u.uid == 70002).dead, "死亡事件提前显示复生状态");
            Unit revived = reborn.State.units.Find(u => u.uid == 70002);
            Assert(!revived.dead && revived.hp == 1, "复生事件未恢复到 1 血");
            Assert(before.units.Find(u => u.uid == 70002).hp == 3, "初始快照被战斗改写");
            battle.units[0].kws[0] = Kw.Flying;
            battle.units[0].artIds[0] = "modified";
            battle.hand[0].atk += 100;
            battle.terrain[0].lanes[0].Set(TerrainKind.Lava, 2);
            Assert(before.units[0].kws[0] == Kw.Windfury && before.units[0].artIds[0] != "modified", "单位数组没有分离");
            Assert(before.hand[0].atk < 100 && !before.terrain[0].lanes[0].has, "卡牌或地形历史被改写");

            Battle heroBattle = new Battle(Run.Create(), Encounter());
            heroBattle.units.Add(Unit(71001, Side.Enemy, 0, 2, 20));
            heroBattle.units.Add(Unit(71002, Side.Enemy, 1, 3, 20));
            heroBattle.TakeEvents();
            heroBattle.EndTurn();
            Ev[] hits = heroBattle.TakeEvents().Where(e => e.t == "heroDmg").ToArray();
            Assert(hits.Length == 2 && hits[0].State.playerHeroHp == 38 && hits[1].State.playerHeroHp == 35,
                "英雄连续伤害快照应依次为 38、35");

            for (int trial = 0; trial < 40; trial++)
            {
                var run = Run.Create();
                run.deck = Enumerable.Range(0, 9).Select(_ => DB.MakeInst("insShield")).ToList();
                run.deck.Add(DB.MakeInst("squirrel"));
                Battle opening = new Battle(run, Encounter());
                Assert(opening.hand.Any(c => c.IsMinion && c.cost <= opening.energyCap), "可用随从未进入起手");
                Assert(opening.hand.Count == Rules.OpeningDraw && opening.drawPile.Count + opening.hand.Count == run.deck.Count,
                    "起手保障改变了卡牌总数");
                Assert(opening.hand.Concat(opening.drawPile).Select(c => c.iid).Distinct().Count() == run.deck.Count,
                    "起手保障复制了卡牌");
            }
            var spells = Run.Create();
            spells.deck = Enumerable.Range(0, 8).Select(_ => DB.MakeInst("insShield")).ToList();
            Battle spellOpening = new Battle(spells, Encounter());
            Assert(spellOpening.hand.All(c => !c.IsMinion), "纯法术牌组不应凭空产生随从");
        }

        public static void BeginPlayChecks()
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("请先进入 Play Mode");
            if (Status == "running") throw new InvalidOperationException("验证正在运行");
            _results = new Results();
            Status = "running";
            SnapshotChecks();
            Pass("历史血量、死亡与复生事件相互隔离；卡牌、单位数组与地形深拷贝");
            Pass("40 次起手包含可用随从且卡牌数量/实例唯一；纯法术牌组保持原构成");
            var app = UnityEngine.Object.FindAnyObjectByType<GameRoot>();
            app.StartCoroutine(GuardedRun(app));
        }

        private static void Pass(string description)
        {
            _results.passed.Add(description);
            Save();
        }

        private static void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Report));
            File.WriteAllText(Report, JsonUtility.ToJson(_results, true));
        }

        private static IEnumerator GuardedRun(GameRoot app)
        {
            var deck = app.Run.deck;
            int heroHp = app.Run.heroHp;
            bool background = Application.runInBackground;
            Application.runInBackground = true;
            IEnumerator checks = PlayChecks(app);
            while (true)
            {
                bool more;
                object current = null;
                try { more = checks.MoveNext(); if (more) current = checks.Current; }
                catch (Exception exception)
                {
                    _results.status = "failed";
                    _results.error = exception.ToString();
                    Status = "failed";
                    Save();
                    app.Run.deck = deck; app.Run.heroHp = heroHp; app.ShowMap();
                    Application.runInBackground = background;
                    Debug.LogError("[交互验证失败] " + exception);
                    yield break;
                }
                if (!more) break;
                yield return current;
            }
            _results.status = Status = "passed";
            Save();
            app.Run.deck = deck; app.Run.heroHp = heroHp; app.ShowMap();
            Application.runInBackground = background;
            Debug.Log("[交互验证通过] " + _results.passed.Count + " 组检查，结果：" + Report);
        }

        private static T Read<T>(BattleScreen screen, string field)
        { return (T)typeof(BattleScreen).GetField(field, Flags).GetValue(screen); }

        private static void Write(BattleScreen screen, string field, object value)
        { typeof(BattleScreen).GetField(field, Flags).SetValue(screen, value); }

        private static void Call(BattleScreen screen, string method, params object[] args)
        { typeof(BattleScreen).GetMethod(method, Flags).Invoke(screen, args); }

        private static string Mode(BattleScreen screen)
        {
            object mode = Read<object>(screen, "_mode");
            return mode.GetType().GetField("kind").GetValue(mode).ToString();
        }

        private static Dictionary<int, HandCard> Slots(BattleScreen screen)
        { return Read<Dictionary<int, HandCard>>(screen, "_handSlots"); }

        private static void Click(BattleScreen screen, int iid)
        { Slots(screen)[iid].GetComponent<Button>().onClick.Invoke(); }

        private static IEnumerator PlayChecks(GameRoot app)
        {
            app.Run.deck = Enumerable.Range(0, 10).Select(_ => DB.MakeInst("squirrel")).ToList();
            app.ShowBattle("n1");
            BattleScreen screen = UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
            yield return new WaitForSeconds(0.6f);
            var initial = Slots(screen).ToDictionary(p => p.Key, p => p.Value);
            int iid = initial.Keys.First();
            Click(screen, iid);
            yield return new WaitForSeconds(0.25f);
            Assert(Mode(screen) == "Placing" && Slots(screen)[iid].Card.anchoredPosition.y > 120f, "选牌未抬起进入待出位置");
            int round = Read<Battle>(screen, "_battle").round;
            screen.EndTurn();
            Assert(Read<Battle>(screen, "_battle").round == round, "选落点时仍可结束回合");
            screen.CancelSelection();
            Assert(Mode(screen) == "Idle", "取消后未恢复空闲态");
            Assert(initial.All(p => ReferenceEquals(Slots(screen)[p.Key], p.Value)), "选择/取消销毁了手牌视图");
            Pass("实际 Prefab 按钮拿牌、取消保持卡牌实例；选落点时禁止结束回合");

            int oldRound = Read<Battle>(screen, "_battle").round;
            Overlays.ShowCardDetail(app, CardView.InstToData(Read<Battle>(screen, "_battle").hand[0]));
            screen.EndTurn(); Click(screen, iid);
            Assert(Read<Battle>(screen, "_battle").round == oldRound && Mode(screen) == "Idle", "弹窗穿透到了战斗操作");
            app.Overlays.CloseAll();
            Pass("卡牌详情弹窗拦截出牌和结束回合");

            Click(screen, iid);
            RectTransform flyingCard = Slots(screen)[iid].Card;
            RectTransform originalCard = flyingCard;
            screen.SelectCell(0, 0, 0);
            Battle battle = Read<Battle>(screen, "_battle");
            Assert(Read<bool>(screen, "_anim") && flyingCard && ReferenceEquals(flyingCard, originalCard), "落牌未沿用原卡面");
            Assert(flyingCard.parent == Read<RectTransform>(screen, "_fxLayer"), "待出牌未进入飞行动画层");
            screen.SelectCell(0, 1, 0); screen.EndTurn();
            Assert(battle.Alive(Side.Player).Count == 1 && battle.round == 1, "结算期间重复提交了操作");
            yield return new WaitForSeconds(0.55f);
            Assert(!Read<bool>(screen, "_anim") && !Slots(screen).ContainsKey(iid), "落牌后手牌或输入锁未正确清理");
            Assert(Slots(screen).All(p => ReferenceEquals(initial[p.Key], p.Value)), "出牌导致剩余手牌重建");
            Pass("同一卡面飞入槽位；结算锁阻止重复部署；剩余手牌保持实例");

            int second = Slots(screen).Keys.First();
            Click(screen, second); screen.SelectCell(0, 1, 0);
            yield return new WaitForSeconds(0.55f);
            int firstUnit = battle.UnitAt(Side.Player, 0, 0).uid;
            int secondUnit = battle.UnitAt(Side.Player, 1, 0).uid;
            int energy = battle.energy;
            Call(screen, "OnUnitClick", firstUnit); Call(screen, "OnUnitClick", secondUnit);
            Assert(app.Overlays.HasModal, "融合预览没有打开");
            app.Overlays.Fuse.Actions[1].onClick.Invoke();
            Assert(battle.energy == energy && battle.Alive(Side.Player).Count == 2, "取消融合消耗了资源");
            Call(screen, "OnUnitClick", firstUnit); Call(screen, "OnUnitClick", secondUnit);
            app.Overlays.Fuse.Actions[0].onClick.Invoke();
            float fusionDeadline = Time.realtimeSinceStartup + 5f;
            while (Read<bool>(screen, "_anim") && Time.realtimeSinceStartup < fusionDeadline)
                yield return null;
            Assert(!Read<bool>(screen, "_anim"), "融合动画未完成或输入仍被锁定");
            Assert(battle.Alive(Side.Player).Count == 1 && battle.energy == energy - Rules.BattleFuseCost, "融合消耗或结果错误");
            Assert(Read<Dictionary<int, RectTransform>>(screen, "_unitViews").ContainsKey(battle.Alive(Side.Player)[0].uid), "融合产物视图未生成");
            Pass("融合预览可取消且不扣费；确认后资源、源单位与产物视图一致");

            app.ShowBattle("n1");
            screen = UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
            yield return new WaitForSeconds(0.5f);
            battle = new Battle(app.Run, Encounter());
            battle.TakeEvents();
            battle.units.Add(Unit(81001, Side.Enemy, 0, 2, 50));
            battle.units.Add(Unit(81002, Side.Enemy, 1, 3, 50));
            Write(screen, "_battle", battle); Write(screen, "_enc", battle.enc);
            Write(screen, "_display", BattleSnapshot.Capture(battle));
            Call(screen, "RenderAllUnits"); Call(screen, "RebuildHand"); Call(screen, "UpdateHud");
            var handIds = Slots(screen).ToDictionary(p => p.Key, p => p.Value);
            screen.EndTurn();
            Assert(battle.run.heroHp == 35 && Read<Text>(screen, "_phHpLabel").text == "40/40", "HUD 提前显示了回合最终血量");
            bool sawFirstHit = false;
            float deadline = Time.realtimeSinceStartup + 12f;
            while (Read<bool>(screen, "_anim") && Time.realtimeSinceStartup < deadline)
            {
                if (Read<Text>(screen, "_phHpLabel").text == "38/40") sawFirstHit = true;
                Assert(!Read<Image>(screen, "_endBtn").GetComponent<Button>().interactable, "结算时结束回合按钮仍可点击");
                yield return null;
            }
            Assert(!Read<bool>(screen, "_anim") && sawFirstHit && Read<Text>(screen, "_phHpLabel").text == "35/40", "连续伤害没有逐次显示 40→38→35");
            Assert(battle.hand.Count == 6 && Slots(screen).Count == 6, "抽牌动画后手牌数量不一致");
            Assert(handIds.All(p => ReferenceEquals(Slots(screen)[p.Key], p.Value)), "抽新牌重建了原有卡牌");
            Pass("实际 HUD 按事件显示 40→38→35；结算按钮锁有效；抽牌保持原有视图");

            for (int turn = 0; turn < 2; turn++)
            {
                screen.EndTurn();
                deadline = Time.realtimeSinceStartup + 12f;
                while (Read<bool>(screen, "_anim") && Time.realtimeSinceStartup < deadline) yield return null;
                Assert(!Read<bool>(screen, "_anim"), "回合播放超时");
            }
            Assert(battle.hand.Count == Rules.HandMax && Slots(screen).Count == Rules.HandMax, "满手牌时卡牌数量溢出");
            Pass("连续回合、满手牌与不能再抽牌的提示流程正常");

            app.ShowBattle("n1");
            screen = UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
            yield return new WaitForSeconds(0.4f);
            iid = Slots(screen).Keys.First();
            Click(screen, iid); screen.SelectCell(0, 0, 0);
            app.ShowMap(); app.ShowBattle("n1");
            screen = UnityEngine.Object.FindAnyObjectByType<BattleScreen>();
            yield return new WaitForSeconds(0.5f);
            Assert(!Read<bool>(screen, "_anim") && Slots(screen).Count == 4, "中途切屏后残留输入锁或手牌");
            Assert(Read<RectTransform>(screen, "_fxLayer").childCount == 0, "切屏后残留飞行卡面或特效");
            Assert(Read<IntentCardView[]>(screen, "_intentCards").Count(v => v.gameObject.activeSelf) == 1, "敌方预备区与波次不一致");
            Pass("落牌中途切屏可恢复；无孤立卡面；敌方预备区数量与波次一致");
        }
    }
}
