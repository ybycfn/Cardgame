// 战斗引擎 —— 纯逻辑，产出事件队列供 UI 播放
using System.Collections.Generic;
using System.Linq;

namespace CardGame.Core
{
    public enum BattleResult { None, Win, Lose }

    public enum TargetKind { None, Unit, Hero }

    public class IntentDeploy
    {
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

    public class Battle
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
        private static int _uid = 1;

        public Battle(Run run, EncounterDef enc)
        {
            this.run = run;
            this.enc = enc;
            enemyHeroHp = enc.heroHp;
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
            // 玩家牌库
            drawPile = Shuffle(run.deck.ToList());
            energyCap = System.Math.Min(Rules.EnergyMax, Rules.EnergyBase + round);
            energy = energyCap;
            for (int i = 0; i < Rules.OpeningDraw; i++) Draw();
            Emit(new Ev("turnStart").Set("round", round).Set("energy", energy).Set("cap", energyCap));
        }

        public void Emit(Ev e) { evs.Add(e); }

        public List<Ev> TakeEvents()
        {
            List<Ev> e = evs.ToList();
            evs.Clear();
            return e;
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
            foreach (Wave w in enc.waves)
            {
                if (w.turn != next) continue;
                foreach (WaveUnit wu in w.units)
                {
                    CardDef d = DB.AnyDef(wu.defId);
                    it.deploys.Add(new IntentDeploy { name = d.name, lane = wu.lane, row = wu.row, art = d.art });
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

        public bool CanPlayService(CardInst c)
        {
            return over == BattleResult.None && c.type == CardType.Service && energy >= c.cost;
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
                    DamageUnit(u, t, 2, "bcry");
                }
            }
            CheckEnd();
            return true;
        }

        /// <summary>target: 铭刻 → targetUid / 熔岩 → targetLane / 其他无目标</summary>
        public bool PlayService(int iid, int targetUid = -1, int targetLane = -1)
        {
            if (over != BattleResult.None) return false;
            int idx = hand.FindIndex(c => c.iid == iid);
            if (idx < 0) return false;
            CardInst c = hand[idx];
            if (c.type != CardType.Service || energy < c.cost) return false;

            switch (c.service)
            {
                case ServiceKind.Catalyst:
                    catalystActive = true;
                    Emit(new Ev("catalyst"));
                    break;

                case ServiceKind.InscribeGuard:
                case ServiceKind.InscribeLifesteal:
                {
                    Unit u = targetUid >= 0 ? UnitBy(targetUid) : null;
                    if (u == null || u.side != Side.Player) return false;
                    Kw kw = c.service == ServiceKind.InscribeGuard ? Kw.Guard : Kw.Lifesteal;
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
                    Emit(new Ev("inscribe").Set("uid", u.uid).Set("kw", kw));
                    break;
                }

                case ServiceKind.LavaLane:
                {
                    int lane = targetLane;
                    if (lane < 0 || lane > 2) return false;
                    SetTerrain(Side.Enemy, false, lane, TerrainKind.Lava);
                    break;
                }

                case ServiceKind.HolyBackrow:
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

        public int FuseCost() { return catalystActive ? 0 : Rules.FuseCost; }

        public static bool IsAdjacent(Unit a, Unit b)
        {
            return (a.lane == b.lane && System.Math.Abs(a.row - b.row) == 1)
                || (a.row == b.row && System.Math.Abs(a.lane - b.lane) == 1);
        }

        public bool CanFuse(int uidA, int uidB)
        {
            if (over != BattleResult.None) return false;
            Unit a = UnitBy(uidA), b = UnitBy(uidB);
            if (a == null || b == null || a.side != Side.Player || b.side != Side.Player || a == b) return false;
            if (InstOf(a) == null || InstOf(b) == null) return false;
            return IsAdjacent(a, b) && energy >= FuseCost();
        }

        /// <summary>预览产物（单位层面：当前血量相加）</summary>
        public FusePreview FusePreview(int uidA, int uidB)
        {
            Unit a = UnitBy(uidA), b = UnitBy(uidB);
            int bonus = catalystActive ? 1 : 0;
            return new FusePreview
            {
                name = DB.FuseName(a.species, b.species),
                atk = a.atk + b.atk + bonus,
                hp = a.hp + b.hp + bonus,
                kws = DB.MergeKws(a.kws, b.kws),
                artIds = new[] { a.artIds[0], b.artIds[b.artIds.Length > 1 ? 1 : 0] },
                cost = FuseCost(),
            };
        }

        public bool Fuse(int uidKeep, int uidOther)
        {
            if (!CanFuse(uidKeep, uidOther)) return false;
            Unit a = UnitBy(uidKeep), b = UnitBy(uidOther);
            CardInst instA = InstOf(a), instB = InstOf(b);
            int bonus = catalystActive ? 1 : 0;

            // 卡组侧：移除两张原卡，加入产物卡（卡面数值 = 原卡相加）
            CardInst product = DB.FuseCards(instA, instB, bonus);
            run.deck.Remove(instA);
            run.deck.Remove(instB);
            run.deck.Add(product);

            // 单位侧：当前血量相加，站在 A 的格子
            Kw[] kws = DB.MergeKws(a.kws, b.kws);
            energy -= FuseCost();
            catalystActive = false;
            int lane = a.lane, row = a.row;
            a.dead = true;
            b.dead = true;
            Unit u = SpawnUnit(Side.Player, lane, row, product.name, product.species,
                a.atk + b.atk + bonus, a.hp + b.hp + bonus, kws, product.artIds.ToArray(), product.iid,
                product.battlecryKey, product.deathrattleKey, true);
            u.maxHp = a.maxHp + b.maxHp + bonus;
            Emit(new Ev("fuse").Set("aUid", a.uid).Set("bUid", b.uid).Set("uid", u.uid));
            Emit(new Ev("energy").Set("energy", energy).Set("cap", energyCap));
            return true;
        }

        // ---------- 回合推进 ----------
        public void EndTurn()
        {
            if (over != BattleResult.None) return;

            // ① 地形结算（双方）
            TerrainTick();
            if (CheckEnd()) return;

            // ② 我方攻击
            AttackPhase(Side.Player);
            if (CheckEnd()) return;

            // ③ 敌方回合
            enemyTurnNo++;
            Emit(new Ev("enemyTurn").Set("no", enemyTurnNo));
            BossFuseIfNeeded();
            DeployWave(enemyTurnNo);
            AttackPhase(Side.Enemy);
            if (CheckEnd()) return;

            // ④ 决战期
            if (round > Rules.SuddenDeathRound)
            {
                int dmg = round - Rules.SuddenDeathRound;
                Emit(new Ev("sudden").Set("dmg", dmg));
                HitHero(Side.Enemy, dmg, null);
                HitHero(Side.Player, dmg, null);
                if (CheckEnd()) return;
            }

            // ⑤ 新回合
            round++;
            energyCap = System.Math.Min(Rules.EnergyMax, Rules.EnergyBase + round);
            energy = energyCap;
            Draw();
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
                kws = kws,
                shieldOn = kws.Contains(Kw.Shield),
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
                foreach (WaveUnit wu in w.units)
                {
                    int lane = wu.lane, row = wu.row;
                    if (UnitAt(Side.Enemy, lane, row) != null)
                    {
                        // 目标格被占，找任意空格
                        bool found = false;
                        for (int r = 0; r < 2 && !found; r++)
                            for (int l = 0; l < 3 && !found; l++)
                                if (UnitAt(Side.Enemy, l, r) == null) { lane = l; row = r; found = true; }
                        if (!found) continue;
                    }
                    CardDef d = DB.AnyDef(wu.defId);
                    SpawnUnit(Side.Enemy, lane, row, d.name,
                        string.IsNullOrEmpty(d.species) ? d.name.Substring(0, 1) : d.species,
                        d.atk, d.hp, (d.kws ?? new Kw[0]).ToArray(), new[] { d.art }, -1,
                        d.battlecryKey, d.deathrattleKey, false);
                }
            }
        }

        private void BossFuseIfNeeded()
        {
            int[] turns = enc.bossFuseTurns;
            if (turns == null || !turns.Contains(enemyTurnNo)) return;
            List<Unit> es = Alive(Side.Enemy);
            if (es.Count < 2) return;

            // 找相邻组合中攻+血总和最大的一对
            Unit bestA = null, bestB = null;
            int bestScore = -1;
            foreach (Unit a in es)
            {
                foreach (Unit b in es)
                {
                    if (a.uid >= b.uid) continue;
                    if (!IsAdjacent(a, b)) continue;
                    int s = a.atk + a.hp + b.atk + b.hp;
                    if (s > bestScore) { bestScore = s; bestA = a; bestB = b; }
                }
            }
            if (bestA == null) return;

            Kw[] kws = DB.MergeKws(bestA.kws, bestB.kws);
            string name = DB.FuseName(bestA.species, bestB.species);
            bestA.dead = true;
            bestB.dead = true;
            Unit u = SpawnUnit(Side.Enemy, bestA.lane, bestA.row, name, name,
                bestA.atk + bestB.atk, bestA.hp + bestB.hp, kws,
                new[] { bestA.artIds[0], bestB.artIds[0] }, -1, null, null, true);
            u.maxHp = bestA.maxHp + bestB.maxHp;
            Emit(new Ev("fuse").Set("aUid", bestA.uid).Set("bUid", bestB.uid).Set("uid", u.uid).Set("boss", true));
        }

        private void SetTerrain(Side side, bool isRow, int idx, TerrainKind kind)
        {
            if (isRow) terrain[(int)side].rows[idx] = kind;
            else terrain[(int)side].lanes[idx] = kind;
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
                    TerrainKind? laneT = ts.lanes[u.lane], rowT = ts.rows[u.row];
                    if (laneT == TerrainKind.Lava)
                    {
                        Emit(new Ev("tick").Set("uid", u.uid).Set("kind", "lava"));
                        ApplyDamage(null, u, 1, "lava");
                    }
                    if (rowT == TerrainKind.Holy && u.hp < u.maxHp && !u.dead)
                    {
                        u.hp = System.Math.Min(u.maxHp, u.hp + 1);
                        Emit(new Ev("unitHeal").Set("uid", u.uid).Set("amount", 1).Set("hp", u.hp));
                    }
                }
            }
        }

        private TargetKind FindTarget(Side atkSide, int lane, out Unit target)
        {
            target = null;
            if (lane < 0 || lane > 2) return TargetKind.None;
            Side opp = atkSide == Side.Player ? Side.Enemy : Side.Player;
            Unit front = UnitAt(opp, lane, 0);
            if (front != null) { target = front; return TargetKind.Unit; }

            // 暴露车道：相邻前排守卫拦截
            for (int d = -1; d <= 1; d += 2)
            {
                int l = lane + d;
                if (l < 0 || l > 2) continue;
                Unit g = UnitAt(opp, l, 0);
                if (g != null && g.Has(Kw.Guard)) { target = g; return TargetKind.Unit; }
            }
            Unit back = UnitAt(opp, lane, 1);
            if (back != null) { target = back; return TargetKind.Unit; }
            return TargetKind.Hero;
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
                        TargetKind kind = FindTarget(side, L, out target);
                        if (kind == TargetKind.None) continue;
                        if (kind == TargetKind.Hero)
                        {
                            Emit(new Ev("strike").Set("uid", atk.uid).Set("tKind", "hero")
                                .Set("tSide", (int)(side == Side.Player ? Side.Enemy : Side.Player))
                                .Set("laneTo", L).Set("amount", atk.atk));
                            HitHero(side == Side.Player ? Side.Enemy : Side.Player, atk.atk, atk);
                        }
                        else
                        {
                            Emit(new Ev("strike").Set("uid", atk.uid).Set("tKind", "unit").Set("tUid", target.uid)
                                .Set("tSide", (int)target.side).Set("laneTo", L).Set("amount", atk.atk));
                            DamageUnit(atk, target, atk.atk, "attack");
                            // 荆棘反伤
                            if (over == BattleResult.None && terrain[(int)target.side].lanes[target.lane] == TerrainKind.Thorns
                                && !atk.dead)
                            {
                                Emit(new Ev("thorns").Set("uid", atk.uid));
                                ApplyDamage(null, atk, 1, "thorns");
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
            if (u.deathrattleKey == "draw1" && u.side == Side.Player) Draw();
            // 复生
            if (u.Has(Kw.Reborn) && !u.rebornUsed)
            {
                u.rebornUsed = true;
                u.dead = false;
                u.hp = 1;
                u.shieldOn = false;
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
            if (enemyHeroHp <= 0)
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
