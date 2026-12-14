using System.Collections.Generic;

namespace CardGame.Core
{
    /// <summary>事件发生当刻的展示数据；与继续结算的战斗实例完全分离。</summary>
    public sealed class BattleSnapshot
    {
        public int round, energy, energyCap, playerHeroHp, playerHeroMax, enemyHeroHp;
        public int drawCount, discardCount, enemyTurnNo;
        public int lampScore, markedLanes, curseDamage;
        public bool lockkeeperFinalPhase;
        public bool catalystActive;
        public BattleResult over;
        public List<Unit> units = new List<Unit>();
        public List<CardInst> hand = new List<CardInst>();
        public TerrainState[] terrain;
        public Intent intent;

        public static BattleSnapshot Capture(Battle battle)
        {
            var state = new BattleSnapshot
            {
                round = battle.round, energy = battle.energy, energyCap = battle.energyCap,
                playerHeroHp = battle.run.heroHp, playerHeroMax = battle.run.heroMax,
                enemyHeroHp = battle.enemyHeroHp, enemyTurnNo = battle.enemyTurnNo,
                lampScore = battle.LampScore, markedLanes = battle.MarkedLanes,
                curseDamage = battle.CurseDamage, lockkeeperFinalPhase = battle.LockkeeperFinalPhase,
                drawCount = battle.drawPile.Count, discardCount = battle.discard.Count,
                catalystActive = battle.catalystActive, over = battle.over,
                terrain = new[] { new TerrainState(), new TerrainState() }, intent = battle.GetIntent(),
            };
            foreach (Unit unit in battle.units) state.units.Add(CopyUnit(unit));
            foreach (CardInst card in battle.hand) state.hand.Add(CopyCard(card));
            for (int side = 0; side < 2; side++)
            {
                for (int lane = 0; lane < 3; lane++) CopyTerrain(battle.terrain[side].lanes[lane], state.terrain[side].lanes[lane]);
                for (int row = 0; row < 2; row++) CopyTerrain(battle.terrain[side].rows[row], state.terrain[side].rows[row]);
            }
            return state;
        }

        private static void CopyTerrain(TerrainSlot source, TerrainSlot target)
        {
            target.has = source.has; target.kind = source.kind; target.rounds = source.rounds;
        }

        public static Unit CopyUnit(Unit u)
        {
            return new Unit
            {
                uid = u.uid, side = u.side, lane = u.lane, row = u.row, name = u.name, species = u.species,
                atk = u.atk, hp = u.hp, maxHp = u.maxHp, kws = (Kw[])u.kws.Clone(),
                shieldOn = u.shieldOn, rebornUsed = u.rebornUsed, cardIid = u.cardIid,
                artIds = (string[])u.artIds.Clone(), battlecryKey = u.battlecryKey,
                deathrattleKey = u.deathrattleKey, fused = u.fused, dead = u.dead,
            };
        }

        private static CardInst CopyCard(CardInst c)
        {
            return new CardInst
            {
                iid = c.iid, defId = c.defId, type = c.type, name = c.name, species = c.species,
                cost = c.cost, atk = c.atk, hp = c.hp, kws = (Kw[])c.kws.Clone(), rarity = c.rarity,
                artIds = (string[])c.artIds.Clone(), text = c.text, battlecryKey = c.battlecryKey,
                deathrattleKey = c.deathrattleKey, spell = c.spell, fused = c.fused, level = c.level,
            };
        }
    }
}
