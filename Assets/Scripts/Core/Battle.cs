// 战斗引擎 —— 纯逻辑，产出事件队列供 UI 播放
// 规则依据：《卡牌肉鸽原型开发计划10.8》基础规则表 +《总览 v1.1》Rulebook 第 5 章
//   · 战场：双方各 3 车道 x 前后排（6 格），车道正面对齐
//   · 能量：初始 3，上限 10，不累积，每回合增长 1
//   · 抽牌：起手 4，每回合 2，手牌上限 8
//   · 回合结构：抽牌 → 出牌/融合 → 我方攻击 → 地形结算 → 敌方镜像回合
//   · 攻击：正对车道、前排优先，攻击后双方掉血（同车道有前排掩护时后排不掉血），
//           普攻不溢出，正对无敌人则直击英雄血线
//   · 融合：战斗内相邻两随从融合，继承数值，消耗 1 点能量（默认规则）
//   · 决战期：超过 12 回合后双方每回合末受递增伤害
using System.Collections.Generic;
using System.Linq;

namespace CardGame.Core
{
    public enum BattleResult { None, Win, Lose }

    public enum TargetKind { None, Unit, Hero }

    public class IntentDeploy
    {
        public string defId;
        public string name;
        public int lane;
        public int row;
        public string art;
    }

    public class Intent
    {
        public List<IntentDeploy> deploys = new List<IntentDeploy>();
        public bool willFuse;
        public int attackers;
    }

    public class FusePreview
    {
        public string name;
        public int atk;
        public int hp;
        public Kw[] kws;
        public string[] artIds;
        public int cost;
    }

    public partial class Battle
    {
        public Run run;
        public EncounterDef enc;
        public int round = 1;              // 玩家回合数
        public int energy;
        public int energyCap;
        public int enemyHeroHp;
        public List<Unit> units = new List<Unit>();
        public TerrainState[] terrain;
        public List<CardInst> drawPile = new List<CardInst>();
        public List<CardInst> hand = new List<CardInst>();
        public List<CardInst> discard = new List<CardInst>();
        public bool catalystActive;
        public int enemyTurnNo;
        public BattleResult over = BattleResult.None;

        private readonly List<Ev> evs = new List<Ev>();
        private readonly int _featuredCompanionIid;
        private static int _uid = 1;

        public Battle(Run run, EncounterDef enc, ChapterWeapon weapon = ChapterWeapon.None, int featuredCompanionIid = -1,
            bool useDeckOrder = false)
        {
            this.run = run;
            this.enc = enc;
            Weapon = weapon;
            _featuredCompanionIid = featuredCompanionIid;
            enemyHeroHp = enc.heroHp;
            if (!run.inChapterTwo && enc.id == "boss" && run.watchmanOpeningDamage > 0)
            {
                enemyHeroHp = System.Math.Max(1, enemyHeroHp - run.watchmanOpeningDamage);
                run.watchmanOpeningDamage = 0;
            }
            InitializeChapterObjective();
            terrain = new[]
            {
                new TerrainState(),
                new TerrainState(),
            };

            // 预铺地形
            if (enc.preTerrain != null)
            {
                foreach (PreTerrain p in enc.preTerrain) SetTerrain(p.side, p.isRow, p.idx, p.kind);
            }
            // 开场敌方阵容
            DeployWave(0);
            StageShrineTrial();
            // 玩家牌库：战斗只操作牌库副本，run.deck 不受影响（战斗内融合不改卡组）
            drawPile = useDeckOrder ? Enumerable.Reverse(run.deck).ToList() : Shuffle(run.deck.ToList());
            energyCap = EnergyCapOf(round);
            energy = energyCap;
            EnsureOpeningMinion();
            for (int i = 0; i < Rules.OpeningDraw; i++) Draw();
            Emit(new Ev("turnStart").Set("round", round).Set("energy", energy).Set("cap", energyCap));
        }

        /// <summary>保证有可用随从时起手至少一张。封灯渡试玩优先抽取已编入牌组的样板伙伴。</summary>
        private void EnsureOpeningMinion()
        {
            int count = System.Math.Min(System.Math.Min(Rules.OpeningDraw, Rules.HandMax), drawPile.Count);
            if (count == 0) return;
            int openingStart = drawPile.Count - count;
            if (_featuredCompanionIid >= 0)
            {
                int companion = drawPile.FindIndex(c => c.iid == _featuredCompanionIid && c.IsMinion && c.cost <= energyCap);
                if (companion >= 0)
                {
                    if (companion < openingStart)
                        (drawPile[companion], drawPile[drawPile.Count - 1]) = (drawPile[drawPile.Count - 1], drawPile[companion]);
                    return;
                }
            }
            for (int i = openingStart; i < drawPile.Count; i++)
                if (drawPile[i].IsMinion && drawPile[i].cost <= energyCap) return;
            for (int i = 0; i < openingStart; i++)
            {
                CardInst candidate = drawPile[i];
                if (!candidate.IsMinion || candidate.cost > energyCap) continue;
                drawPile[i] = drawPile[drawPile.Count - 1];
                drawPile[drawPile.Count - 1] = candidate;
                return;
            }
        }

        public void Emit(Ev e)
        {
            e.State = BattleSnapshot.Capture(this);
            evs.Add(e);
        }

        public List<Ev> TakeEvents()
        {
            List<Ev> e = evs.ToList();
            evs.Clear();
            return e;
        }

        /// <summary>回合 n 的能量上限：min(上限, 基础 + 回合数) → 首回合 3</summary>
        public static int EnergyCapOf(int round)
        {
            return System.Math.Min(Rules.EnergyMax, Rules.EnergyBase + round);
        }

        // ---------- 查询 ----------
        public Unit UnitAt(Side side, int lane, int row)
        {
            foreach (Unit u in units)
                if (!u.dead && u.side == side && u.lane == lane && u.row == row) return u;
            return null;
        }

        public Unit UnitBy(int uid)
        {
            foreach (Unit u in units) if (u.uid == uid && !u.dead) return u;
            return null;
        }

        public Unit UnitByRaw(int uid)
        {
            foreach (Unit u in units) if (u.uid == uid) return u;
            return null;
        }

        public List<Unit> Alive(Side side)
        {
            return units.Where(u => !u.dead && u.side == side)
                        .OrderBy(u => u.lane).ThenBy(u => u.row).ToList();
        }

        public CardInst InstOf(Unit u)
        {
            if (u.cardIid < 0) return null;
            foreach (CardInst c in run.deck) if (c.iid == u.cardIid) return c;
            return null;
        }

        public Intent GetIntent()
        {
            int next = enemyTurnNo + 1;
            Intent it = new Intent();
            foreach (Wave w in enc.waves ?? new Wave[0])
            {
                if (w.turn != next) continue;
                foreach (WaveUnit wu in w.units)
                {
                    CardDef d = DB.AnyDef(wu.defId);
                    if (d != null) it.deploys.Add(new IntentDeploy { defId = wu.defId, name = d.name, lane = wu.lane, row = wu.row, art = d.art });
                }
            }
            it.willFuse = enc.bossFuseTurns != null && enc.bossFuseTurns.Contains(next) && Alive(Side.Enemy).Count >= 2;
            it.attackers = Alive(Side.Enemy).Count;
            return it;
        }

        // ---------- 玩家操作 ----------
        public bool CanPlayMinion(CardInst c)
        {
            return over == BattleResult.None && c.type == CardType.Minion && energy >= c.cost;
        }

        public bool CanPlaySpell(CardInst c)
        {
            return over == BattleResult.None && (c.type == CardType.Spell || c.type == CardType.Field)
                && energy >= c.cost;
        }

        public bool PlayMinion(int iid, int lane, int row)
        {
            if (over != BattleResult.None) return false;
            int idx = hand.FindIndex(c => c.iid == iid);
            if (idx < 0) return false;
            CardInst c = hand[idx];
            if (c.type != CardType.Minion || energy < c.cost) return false;
            if (UnitAt(Side.Player, lane, row) != null) return false;

            hand.RemoveAt(idx);
            energy -= c.cost;
            Unit u = SpawnUnit(Side.Player, lane, row, c.name, c.species, c.atk, c.hp, c.kws.ToArray(),
                c.artIds.ToArray(), c.iid, c.battlecryKey, c.deathrattleKey, false);
            Emit(new Ev("energy").Set("energy", energy).Set("cap", energyCap));

            // 战吼
            if (c.battlecryKey == "dmg2front")
            {
                Unit t = UnitAt(Side.Enemy, lane, 0);
                if (t != null)
                {
                    Emit(new Ev("bcry").Set("uid", u.uid).Set("targetUid", t.uid));
                    DamageUnit(u, t, Rules.BattlecryDamage, "bcry");
                }
            }
            CheckEnd();
            return true;
        }

        /// <summary>打出服务牌 / 场地牌。
        /// 铭刻类 → targetUid；熔岩 / 荆棘 → targetLane；其余无目标。</summary>
        public bool PlaySpell(int iid, int targetUid = -1, int targetLane = -1)
        {
            if (over != BattleResult.None) return false;
            int idx = hand.FindIndex(c => c.iid == iid);
            if (idx < 0) return false;
            CardInst c = hand[idx];
            if (c.type != CardType.Spell && c.type != CardType.Field) return false;
            if (energy < c.cost) return false;

            switch (c.spell)
            {
                case SpellKind.Catalyst:
                    catalystActive = true;
                    Emit(new Ev("catalyst"));
                    break;

                case SpellKind.InscribeTaunt:
                case SpellKind.InscribeLifesteal:
                case SpellKind.InscribeShield:
                case SpellKind.InscribeWindfury:
                {
                    Unit u = targetUid >= 0 ? UnitBy(targetUid) : null;
                    if (u == null || u.side != Side.Player) return false;
                    Kw kw;
                    if (!Spells.TryKw(c.spell, out kw)) return false;
                    Inscribe(u, kw);
                    Emit(new Ev("inscribe").Set("uid", u.uid).Set("kw", kw));
                    break;
                }

                case SpellKind.LavaLane:
                {
                    if (targetLane < 0 || targetLane > 2) return false;
                    SetTerrain(Side.Enemy, false, targetLane, TerrainKind.Lava);
                    break;
                }

                case SpellKind.ThornsLane:
                {
                    if (targetLane < 0 || targetLane > 2) return false;
                    SetTerrain(Side.Player, false, targetLane, TerrainKind.Thorns);
                    break;
                }

                case SpellKind.HolyBackrow:
                    SetTerrain(Side.Player, true, 1, TerrainKind.Holy);
                    break;

                default:
                    return false;
            }

            hand.RemoveAt(idx);
            discard.Add(c);
            energy -= c.cost;
            Emit(new Ev("energy").Set("energy", energy).Set("cap", energyCap));
            return true;
        }

        /// <summary>兼容旧调用名</summary>
        public bool PlayService(int iid, int targetUid = -1, int targetLane = -1)
        {
            return PlaySpell(iid, targetUid, targetLane);
        }

        /// <summary>铭刻：给随从（以及其卡牌实例）永久追加词条</summary>
        private void Inscribe(Unit u, Kw kw)
        {
            if (kw == Kw.Shield) u.shieldOn = true;   // 授予圣盾时立即装填一次护盾，否则只有图标没有实际效果
            if (!u.Has(kw))
            {
                List<Kw> list = u.kws.ToList();
                list.Add(kw);
                u.kws = list.ToArray();
            }
            CardInst inst = InstOf(u);
            if (inst != null && !inst.kws.Contains(kw))
            {
                List<Kw> list = inst.kws.ToList();
                list.Add(kw);
                inst.kws = list.ToArray();
            }
        }

        /// <summary>战斗内融合产物的词条。SSOT 4.3：只保留「主体」的词条（素材词条不继承）；
        /// 打开 Rules.BattleFuseInheritsKws 时改为双方并集（上限 FuseKwLimit），即 10.8 原案。</summary>
        private static Kw[] FuseResultKws(Unit a, Unit b)
        {
            if (Rules.BattleFuseInheritsKws) return DB.MergeKws(a.kws, b.kws);
            return (a.kws ?? new Kw[0]).ToArray();
        }

        // ---------- 战斗内融合 ----------
        public int FuseCost() { return catalystActive ? 0 : Rules.BattleFuseCost; }

        public static bool IsAdjacent(Unit a, Unit b)
        {
            return (a.lane == b.lane && System.Math.Abs(a.row - b.row) == 1)
                || (a.row == b.row && System.Math.Abs(a.lane - b.lane) == 1);
        }

        /// <summary>本场是否开放融合（催化剂开关规则）</summary>
        public bool FuseUnlocked() { return !Rules.BattleFuseNeedsCatalyst || catalystActive; }

        public bool CanFuse(int uidA, int uidB)
        {
            if (over != BattleResult.None) return false;
            Unit a = UnitBy(uidA), b = UnitBy(uidB);
            if (a == null || b == null || a.side != Side.Player || b.side != Side.Player || a == b) return false;
            if (!a.CanBeMaterial || !b.CanBeMaterial) return false;
            return FuseUnlocked() && (IsAdjacent(a, b) || CanHook(a, b)) && energy >= FuseCost();
        }

        /// <summary>预览产物：数值相加 + 词条并集（上限 3）</summary>
        public FusePreview FusePreview(int uidA, int uidB)
        {
            Unit a = UnitBy(uidA), b = UnitBy(uidB);
            int bonus = catalystActive ? Rules.CatalystBonus : 0;
            return new FusePreview
            {
                name = DB.FuseName(a.species, b.species),
                atk = a.atk + b.atk + bonus,
                hp = a.hp + b.hp + bonus,
                kws = FuseResultKws(a, b),
                artIds = new[] { a.artIds[0], b.artIds[0] },
                cost = FuseCost(),
            };
        }

        /// <summary>战斗内融合：uidKeep 的格子生成产物。
        /// 只改战场，不改 run.deck —— 战斗结束后素材随从恢复（卡牌从未离开卡组）。</summary>
        public bool Fuse(int uidKeep, int uidOther)
        {
            if (!CanFuse(uidKeep, uidOther)) return false;
            Unit a = UnitBy(uidKeep), b = UnitBy(uidOther);
            CardInst instA = InstOf(a);
            int bonus = catalystActive ? Rules.CatalystBonus : 0;

            Kw[] kws = FuseResultKws(a, b);
            if (!IsAdjacent(a, b)) _hookUsed = true;
            string name = DB.FuseName(a.species, b.species);
            energy -= FuseCost();
            catalystActive = false;

            int lane = a.lane, row = a.row;
            int atk = a.atk + b.atk + bonus;
            int hp = a.hp + b.hp + bonus;
            int maxHp = a.maxHp + b.maxHp + bonus;
            int cardIid = a.cardIid;
            string artA = a.artIds[0], artB = b.artIds[0];
            string bcry = instA != null ? instA.battlecryKey : null;

            a.dead = true;
            b.dead = true;
            Unit u = SpawnUnit(Side.Player, lane, row, name, name, atk, hp, kws,
                new[] { artA, artB }, cardIid, bcry, null, true);
            u.maxHp = maxHp;
            u.fused = true;

            u.shieldOn = a.shieldOn;   // 护盾状态跟随主体（避免融合刷新护盾）
            Emit(new Ev("fuse").Set("aUid", a.uid).Set("bUid", b.uid).Set("uid", u.uid));
            Emit(new Ev("energy").Set("energy", energy).Set("cap", energyCap));
            return true;
        }

        // ---------- 回合推进 ----------
        public void EndTurn()
        {
            if (over != BattleResult.None) return;

            // ① 我方攻击
            AttackPhase(Side.Player);
            if (CheckEnd()) return;

            // ② 地形结算
            TerrainTick();
            if (CheckEnd()) return;

            // ③ 决战期：超过 12 回合双方英雄受递增伤害
            if (!HoldingLamp && round > Rules.SuddenDeathRound)
            {
                int dmg = round - Rules.SuddenDeathRound;
                Emit(new Ev("sudden").Set("dmg", dmg));
                HitHero(Side.Enemy, dmg, null);
                HitHero(Side.Player, dmg, null);
                if (CheckEnd()) return;
            }

            // ④ 敌方镜像回合：增援 + 融合 + 攻击
            enemyTurnNo++;
            Emit(new Ev("enemyTurn").Set("no", enemyTurnNo));
            BossFuseIfNeeded();
            DeployWave(enemyTurnNo);
            AttackPhase(Side.Enemy);
            if (CheckEnd() || FinishChapterRound()) return;

            // ⑤ 新回合：能量回满 + 抽牌
            round++;
            PlanLampCurse();
            energyCap = EnergyCapOf(round);
            energy = energyCap;
            for (int i = 0; i < Rules.DrawPerTurn; i++) Draw();
            Emit(new Ev("turnStart").Set("round", round).Set("energy", energy).Set("cap", energyCap));
        }

        // ---------- 内部 ----------
        private Unit SpawnUnit(Side side, int lane, int row, string name, string species,
            int atk, int hp, Kw[] kws, string[] artIds, int cardIid,
            string bcry, string drattle, bool silent)
        {
            Unit u = new Unit
            {
                uid = _uid++,
                side = side,
                lane = lane,
                row = row,
                name = name,
                species = species,
                atk = atk,
                hp = hp,
                maxHp = hp,
                kws = kws ?? new Kw[0],
                shieldOn = kws != null && kws.Contains(Kw.Shield),
                rebornUsed = false,
                cardIid = cardIid,
                artIds = artIds,
                battlecryKey = bcry,
                deathrattleKey = drattle,
                dead = false,
            };
            units.Add(u);
            if (!silent) Emit(new Ev("deploy").Set("uid", u.uid).Set("side", (int)side).Set("lane", lane).Set("row", row));
            return u;
        }

        private void DeployWave(int turn)
        {
            foreach (Wave w in enc.waves)
            {
                if (w.turn != turn) continue;
                foreach (WaveUnit wu in w.units) SpawnWaveUnit(wu);
            }

            // 保底：只要这场遭遇战还有后续波次，敌方半场就不该是空的。
            // 空场会让人以为“敌人凭空消失”，意图面板也会显示 0 名进攻者。
            if (turn > 0 && Alive(Side.Enemy).Count == 0 && HasWaveAfter(turn))
                SpawnWaveUnit(WeakestWaveUnit());
        }

        /// <summary>在波次指定的格子生成一只敌人；该格被占时顺延到最近的空格。</summary>
        private void SpawnWaveUnit(WaveUnit wu)
        {
            if (wu == null) return;
            int lane = wu.lane, row = wu.row;
            if (UnitAt(Side.Enemy, lane, row) != null)
            {
                bool found = false;
                for (int r = 0; r < 2 && !found; r++)
                    for (int l = 0; l < 3 && !found; l++)
                        if (UnitAt(Side.Enemy, l, r) == null) { lane = l; row = r; found = true; }
                if (!found) return;
            }
            CardDef d = DB.AnyDef(wu.defId);
            if (d == null) return;
            SpawnUnit(Side.Enemy, lane, row, d.name,
                string.IsNullOrEmpty(d.species) ? d.name.Substring(0, 1) : d.species,
                d.atk, d.hp, (d.kws ?? new Kw[0]).ToArray(), new[] { d.art }, -1,
                d.battlecryKey, d.deathrattleKey, false);
        }

        /// <summary>enemyTurnNo = turn 之后是否还有尚未出场的波次。</summary>
        private bool HasWaveAfter(int turn)
        {
            foreach (Wave w in enc.waves) if (w.turn > turn) return true;
            return false;
        }

        /// <summary>该遭遇战里身材最弱的一只敌人（保底补位用）。</summary>
        private WaveUnit WeakestWaveUnit()
        {
            WaveUnit best = null;
            int bestScore = int.MaxValue;
            foreach (Wave w in enc.waves)
            {
                foreach (WaveUnit wu in w.units)
                {
                    CardDef d = DB.AnyDef(wu.defId);
                    if (d == null) continue;
                    int score = d.atk + d.hp;
                    if (score < bestScore) { bestScore = score; best = wu; }
                }
            }
            return best;
        }

        private void BossFuseIfNeeded()
        {
            int[] turns = enc.bossFuseTurns;
            if (turns == null || !turns.Contains(enemyTurnNo)) return;
            List<Unit> es = Alive(Side.Enemy);
            if (es.Count < 2) return;

            Unit bestA = null, bestB = null;
            int bestScore = -1;
            foreach (Unit a in es)
            {
                foreach (Unit b in es)
                {
                    if (a.uid >= b.uid) continue;
                    if (!IsAdjacent(a, b)) continue;
                    if (!a.CanBeMaterial || !b.CanBeMaterial) continue;
                    int s = a.atk + a.hp + b.atk + b.hp;
                    if (s > bestScore) { bestScore = s; bestA = a; bestB = b; }
                }
            }
            if (bestA == null) return;

            Kw[] kws = DB.MergeKws(bestA.kws, bestB.kws);
            string name = DB.FuseName(bestA.species, bestB.species);
            int atk = bestA.atk + bestB.atk, hp = bestA.hp + bestB.hp;
            int maxHp = bestA.maxHp + bestB.maxHp;
            bestA.dead = true;
            bestB.dead = true;
            Unit u = SpawnUnit(Side.Enemy, bestA.lane, bestA.row, name, name, atk, hp, kws,
                new[] { bestA.artIds[0], bestB.artIds[0] }, -1, null, null, true);
            u.maxHp = maxHp;
            u.fused = true;
            Emit(new Ev("fuse").Set("aUid", bestA.uid).Set("bUid", bestB.uid).Set("uid", u.uid).Set("boss", true));
        }

        public void SetTerrain(Side side, bool isRow, int idx, TerrainKind kind)
        {
            TerrainState ts = terrain[(int)side];
            TerrainSlot slot = isRow ? ts.Row(idx) : ts.Lane(idx);
            slot.Set(kind, Rules.TerrainRounds);
            Emit(new Ev("terrain").Set("side", (int)side).Set("isRow", isRow).Set("idx", idx).Set("kind", kind));
        }

        private void TerrainTick()
        {
            foreach (Side side in new[] { Side.Player, Side.Enemy })
            {
                TerrainState ts = terrain[(int)side];
                foreach (Unit u in units.ToList())
                {
                    if (u.dead || u.side != side) continue;
                    TerrainSlot laneT = ts.Lane(u.lane), rowT = ts.Row(u.row);
                    if (laneT.has && laneT.kind == TerrainKind.Lava)
                    {
                        Emit(new Ev("tick").Set("uid", u.uid).Set("kind", "lava"));
                        ApplyDamage(null, u, Rules.LavaDamage, "lava");
                    }
                    if (rowT.has && rowT.kind == TerrainKind.Holy && u.hp < u.maxHp && !u.dead)
                    {
                        int healed = System.Math.Min(u.maxHp - u.hp, Rules.HolyHeal);
                        u.hp += healed;
                        Emit(new Ev("unitHeal").Set("uid", u.uid).Set("amount", healed).Set("hp", u.hp));
                    }
                }
                // 持续回合递减，归零消散（覆盖时由 SetTerrain 重置）
                for (int i = 0; i < 3; i++)
                {
                    TerrainSlot s = ts.Lane(i);
                    if (!s.has) continue;
                    s.rounds--;
                    if (s.rounds <= 0)
                    {
                        s.Clear();
                        Emit(new Ev("terrainClear").Set("side", (int)side).Set("isRow", false).Set("idx", i));
                    }
                }
                for (int i = 0; i < 2; i++)
                {
                    TerrainSlot s = ts.Row(i);
                    if (!s.has) continue;
                    s.rounds--;
                    if (s.rounds <= 0)
                    {
                        s.Clear();
                        Emit(new Ev("terrainClear").Set("side", (int)side).Set("isRow", true).Set("idx", i));
                    }
                }
            }
        }

        /// <summary>正对车道的目标选择：前排优先 → 相邻暴露车道嘲讽拦截 → 后排 → 英雄。
        /// 飞行：跳过前排与嘲讽，直击后排；无后排则直击英雄。</summary>
        private TargetKind FindTarget(Unit atk, Side atkSide, int lane, out Unit target)
        {
            target = null;
            if (lane < 0 || lane > 2) return TargetKind.None;
            Side opp = atkSide == Side.Player ? Side.Enemy : Side.Player;

            if (atk.Has(Kw.Flying))
            {
                Unit backF = UnitAt(opp, lane, 1);
                if (backF != null) { target = backF; return TargetKind.Unit; }
                return TargetKind.Hero;
            }

            Unit front = UnitAt(opp, lane, 0);
            if (front != null) { target = front; return TargetKind.Unit; }

            // 暴露车道：相邻前排嘲讽拦截
            for (int d = -1; d <= 1; d += 2)
            {
                int l = lane + d;
                if (l < 0 || l > 2) continue;
                Unit g = UnitAt(opp, l, 0);
                if (g != null && g.Has(Kw.Taunt)) { target = g; return TargetKind.Unit; }
            }
            Unit back = UnitAt(opp, lane, 1);
            if (back != null) { target = back; return TargetKind.Unit; }
            return TargetKind.Hero;
        }

        /// <summary>攻击后掉血的承受者：同车道有前排友军时由前排代为承受（后排不掉血）。</summary>
        private Unit CounterTaker(Unit attacker)
        {
            if (attacker.row == 1)
            {
                Unit front = UnitAt(attacker.side, attacker.lane, 0);
                if (front != null && front.uid != attacker.uid) return front;
            }
            return attacker;
        }

        private void AttackPhase(Side side)
        {
            List<Unit> attackers = Alive(side);
            foreach (Unit atk in attackers)
            {
                if (atk.dead || over != BattleResult.None) return;
                int strikes = atk.Has(Kw.Windfury) ? 2 : 1;
                int[] lanes = atk.Has(Kw.Fork)
                    ? new[] { atk.lane - 1, atk.lane, atk.lane + 1 }
                    : new[] { atk.lane };
                for (int s = 0; s < strikes; s++)
                {
                    foreach (int L in lanes)
                    {
                        if (atk.dead || over != BattleResult.None) return;
                        if (L < 0 || L > 2) continue;
                        Unit target;
                        TargetKind kind = FindTarget(atk, side, L, out target);
                        if (kind == TargetKind.None) continue;
                        if (kind == TargetKind.Hero)
                        {
                            Side victim = side == Side.Player ? Side.Enemy : Side.Player;
                            if (HoldingLamp && victim == Side.Enemy) continue;
                            Emit(new Ev("strike").Set("uid", atk.uid).Set("tKind", "hero")
                                .Set("tSide", (int)victim).Set("laneTo", L).Set("amount", atk.atk));
                            HitHero(victim, atk.atk, atk);
                        }
                        else
                        {
                            Emit(new Ev("strike").Set("uid", atk.uid).Set("tKind", "unit").Set("tUid", target.uid)
                                .Set("tSide", (int)target.side).Set("laneTo", L).Set("amount", atk.atk));
                            DamageUnit(atk, target, atk.atk, "attack");
                            // 攻击后双方掉血：目标反击攻击者（被前排掩护时由前排承受）
                            if (over == BattleResult.None && !target.dead && target.atk > 0)
                            {
                                Unit taker = CounterTaker(atk);
                                if (!taker.dead)
                                {
                                    Emit(new Ev("counter").Set("uid", taker.uid)
                                        .Set("fromUid", target.uid).Set("amount", target.atk));
                                    ApplyDamage(target, taker, target.atk, "counter");
                                }
                            }
                            // 荆棘反伤
                            if (over == BattleResult.None && !atk.dead
                                && terrain[(int)target.side].Lane(target.lane).has
                                && terrain[(int)target.side].Lane(target.lane).kind == TerrainKind.Thorns)
                            {
                                Emit(new Ev("thorns").Set("uid", atk.uid));
                                ApplyDamage(null, atk, Rules.ThornsDamage, "thorns");
                            }
                        }
                        if (CheckEnd()) return;
                    }
                }
            }
        }

        /// <summary>单位对单位伤害（含吸血）</summary>
        private void DamageUnit(Unit src, Unit target, int amount, string cause)
        {
            int dealt = ApplyDamage(src, target, amount, cause);
            if (src != null && dealt > 0 && src.Has(Kw.Lifesteal)) HealHero(src.side, dealt);
        }

        /// <summary>返回实际造成的伤害（圣盾挡下 = 0）</summary>
        private int ApplyDamage(Unit src, Unit target, int amount, string cause)
        {
            if (target.dead) return 0;
            if (target.shieldOn)
            {
                target.shieldOn = false;
                Emit(new Ev("shieldPop").Set("uid", target.uid));
                return 0;
            }
            target.hp -= amount;
            Emit(new Ev("unitDmg").Set("uid", target.uid).Set("amount", amount).Set("hp", target.hp).Set("cause", cause));
            if (target.hp <= 0) Kill(target);
            return amount;
        }

        private void Kill(Unit u)
        {
            u.dead = true;
            Emit(new Ev("die").Set("uid", u.uid));
            // 亡语
            if (u.deathrattleKey == "draw1")
                for (int i = 0; i < Rules.DeathrattleDraw; i++) Draw();
            // 复生
            if (u.Has(Kw.Reborn) && !u.rebornUsed)
            {
                u.rebornUsed = true;
                u.dead = false;
                u.hp = System.Math.Min(u.maxHp, Rules.RebornHp);
                u.shieldOn = false;
                u.fused = false;
                Emit(new Ev("reborn").Set("uid", u.uid));
            }
        }

        private void HitHero(Side side, int amount, Unit src)
        {
            if (side == Side.Player)
            {
                run.heroHp -= amount;
                Emit(new Ev("heroDmg").Set("side", 0).Set("amount", amount).Set("hp", run.heroHp));
            }
            else
            {
                enemyHeroHp -= amount;
                Emit(new Ev("heroDmg").Set("side", 1).Set("amount", amount).Set("hp", enemyHeroHp));
            }
            if (src != null && src.Has(Kw.Lifesteal)) HealHero(src.side, amount);
        }

        private void HealHero(Side side, int amount)
        {
            if (side == Side.Player)
            {
                int before = run.heroHp;
                run.heroHp = System.Math.Min(run.heroMax, run.heroHp + amount);
                if (run.heroHp != before)
                    Emit(new Ev("heroHeal").Set("side", 0).Set("amount", run.heroHp - before).Set("hp", run.heroHp));
            }
            else
            {
                int before = enemyHeroHp;
                enemyHeroHp = System.Math.Min(enc.heroHp, enemyHeroHp + amount);
                if (enemyHeroHp != before)
                    Emit(new Ev("heroHeal").Set("side", 1).Set("amount", enemyHeroHp - before).Set("hp", enemyHeroHp));
            }
        }

        private void Draw()
        {
            if (hand.Count >= Rules.HandMax) { Emit(new Ev("noDraw").Set("reason", "full")); return; }
            if (drawPile.Count == 0)
            {
                if (discard.Count == 0) { Emit(new Ev("noDraw").Set("reason", "empty")); return; }
                drawPile = Shuffle(discard);
                discard = new List<CardInst>();
                Emit(new Ev("reshuffle"));
            }
            CardInst c = drawPile[drawPile.Count - 1];
            drawPile.RemoveAt(drawPile.Count - 1);
            hand.Add(c);
            Emit(new Ev("draw").Set("iid", c.iid));
        }

        private bool CheckEnd()
        {
            if (over != BattleResult.None) return true;
            if (!HoldingLamp && enemyHeroHp <= 0)
            {
                over = BattleResult.Win;
                Emit(new Ev("end").Set("win", true));
                return true;
            }
            if (run.heroHp <= 0)
            {
                over = BattleResult.Lose;
                Emit(new Ev("end").Set("win", false));
                return true;
            }
            return false;
        }

        private static List<T> Shuffle<T>(List<T> arr)
        {
            for (int i = arr.Count - 1; i > 0; i--)
            {
                int j = DB.Rng.Next(i + 1);
                T t = arr[i]; arr[i] = arr[j]; arr[j] = t;
            }
            return arr;
        }
    }
}
