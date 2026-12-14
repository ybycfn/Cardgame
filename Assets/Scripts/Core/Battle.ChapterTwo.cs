namespace CardGame.Core
{
    public partial class Battle
    {
        private ChapterTwo _chapter;
        private int _curseMask, _curseDamage, _curseIndex;
        public bool HoldingLamp { get; private set; }
        public bool Lockkeeper { get; private set; }
        public bool LockkeeperFinalPhase { get; private set; }
        public int LampScore { get; private set; }
        internal int CompanionLampTurns { get; private set; }
        private int HoldLane => IsShrineTrial ? 1 : _chapter.holdLane;
        public int LampRounds => IsShrineTrial ? 1 : HoldingLamp ? _chapter.holdRounds : 0;
        public int LampRequired => IsShrineTrial ? 1 : HoldingLamp ? _chapter.holdRequired : 0;
        public int MarkedLanes => over == BattleResult.None ? HoldingLamp ? 1 << HoldLane : _curseMask : 0;
        public int CurseDamage => _curseDamage;

        private void InitializeChapterObjective()
        {
            bool mainHold = enc.id == ChapterTwo.Lamp;
            HoldingLamp = mainHold || IsShrineTrial;
            Lockkeeper = enc.id == ChapterTwo.Gate;
            if (mainHold || Lockkeeper) _chapter = ChapterTwo.Current;
            PlanLampCurse();
        }

        private void PlanLampCurse()
        {
            if (!Lockkeeper) return;
            if (!LockkeeperFinalPhase && (long)enemyHeroHp * 100 <= (long)enc.heroHp * _chapter.phaseThreshold)
            {
                LockkeeperFinalPhase = true;
                _curseIndex = 0;
            }
            int first = run.lampScore >= _chapter.holdRequired ? _chapter.delayedCurse : _chapter.firstCurse;
            _curseMask = 0;
            _curseDamage = 0;
            if (round < first || (round - first) % _chapter.curseInterval != 0) return;
            int[] pattern = LockkeeperFinalPhase ? _chapter.finalCurseMasks : _chapter.baseCurseMasks;
            _curseMask = pattern[_curseIndex % pattern.Length];
            _curseDamage = LockkeeperFinalPhase ? _chapter.finalCurseDamage : _chapter.baseCurseDamage;
        }

        private bool FinishChapterRound()
        {
            if (HoldingLamp)
            {
                int lane = HoldLane;
                Unit guard = UnitAt(Side.Player, lane, 0);
                bool scored = guard != null;
                if (scored)
                {
                    LampScore++;
                    // 临时融合作为产物计分，不能以主体的原名记入伙伴经历。
                    if (_featuredCompanionIid >= 0 && guard.cardIid == _featuredCompanionIid &&
                        guard.name == run.Find(_featuredCompanionIid)?.name)
                        CompanionLampTurns++;
                }
                Emit(new Ev("lampHold").Set("score", LampScore).Set("scored", scored).Set("lane", lane));
                if (round < LampRounds) return false;
                if (!IsShrineTrial) run.lampScore = LampScore;
                bool win = !IsShrineTrial || LampScore >= LampRequired;
                over = win ? BattleResult.Win : BattleResult.Lose;
                Emit(new Ev("end").Set("win", win));
                return true;
            }
            if (_curseMask == 0) return false;

            int damage = 0;
            for (int lane = 0; lane < 3; lane++)
                if ((_curseMask & (1 << lane)) != 0 && UnitAt(Side.Player, lane, 0) == null)
                    damage += _curseDamage;
            _curseIndex++;
            Emit(new Ev("lampCurse").Set("dmg", damage));
            if (damage > 0) HitHero(Side.Player, damage, null);
            return CheckEnd();
        }
    }
}
