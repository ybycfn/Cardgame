namespace CardGame.Core
{
    public enum ChapterWeapon { None, FerryLamp, IronHook }

    public partial class Battle
    {
        internal const string ShrineTrialId = "c2_shrine_trial";
        internal bool IsShrineTrial => enc.id == ShrineTrialId;
        private int _lastLampRound;
        private bool _hookUsed;

        public ChapterWeapon Weapon { get; }

        internal static EncounterDef CreateShrineTrial() => new EncounterDef
        {
            id = ShrineTrialId,
            name = "旧灯祠试守",
            heroArt = DB.Enemies["e_stone"].art,
            waves = System.Array.Empty<Wave>()
        };

        private void StageShrineTrial()
        {
            if (!IsShrineTrial) return;
            CardDef scout = DB.Cards["squirrel"];
            CardDef turtle = DB.Cards["turtle"];
            CardDef statue = DB.Enemies["e_stone"];
            SpawnUnit(Side.Player, 1, 0, scout.name, scout.species,
                1, 1, System.Array.Empty<Kw>(), new[] { scout.art }, -1, null, null, true);
            SpawnUnit(Side.Player, 1, 1, turtle.name, turtle.species,
                1, 5, new[] { Kw.Taunt }, new[] { turtle.art }, -1, null, null, true);
            SpawnUnit(Side.Enemy, 1, 0, statue.name, statue.species,
                1, 5, new[] { Kw.Taunt }, new[] { statue.art }, -1, null, null, true);
        }

        public bool WeaponReady => over == BattleResult.None && (Weapon switch
        {
            ChapterWeapon.FerryLamp => _lastLampRound != round,
            ChapterWeapon.IronHook => !_hookUsed,
            _ => false
        });

        public bool CanShiftFerryLane(int lane)
        {
            return Weapon == ChapterWeapon.FerryLamp && WeaponReady && lane >= 0 && lane < 3 &&
                (UnitAt(Side.Player, lane, 0) != null || UnitAt(Side.Player, lane, 1) != null);
        }

        public bool ShiftFerryLane(int lane)
        {
            if (!CanShiftFerryLane(lane)) return false;
            Unit front = UnitAt(Side.Player, lane, 0);
            Unit rear = UnitAt(Side.Player, lane, 1);
            if (front != null) front.row = 1;
            if (rear != null) rear.row = 0;
            _lastLampRound = round;
            Emit(new Ev("ferryShift").Set("lane", lane));
            return true;
        }

        private bool CanHook(Unit subject, Unit material)
        {
            return Weapon == ChapterWeapon.IronHook && WeaponReady &&
                subject.row == material.row && System.Math.Abs(subject.lane - material.lane) == 2;
        }
    }
}
