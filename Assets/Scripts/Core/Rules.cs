namespace CardGame.Core
{
    public static class Rules
    {
        public static int HeroMaxHp => GameBalance.Current.Player.heroMaxHp;
        public static int CampHeal => GameBalance.Current.Player.campHeal;
        public static int DeckMax => GameBalance.Current.Player.deckMax;
        public static int UpgradeAtk => GameBalance.Current.Player.upgradeAtk;
        public static int UpgradeHp => GameBalance.Current.Player.upgradeHp;
        public static int UnlockTotal => GameBalance.Current.Player.unlockTotal;

        public static int HandMax => GameBalance.Current.Battle.handMax;
        public static int OpeningDraw => GameBalance.Current.Battle.openingDraw;
        public static int DrawPerTurn => GameBalance.Current.Battle.drawPerTurn;
        public static int EnergyBase => GameBalance.Current.Battle.energyBase;
        public static int EnergyMax => GameBalance.Current.Battle.energyMax;
        public static int BattleFuseCost => GameBalance.Current.Battle.battleFuseCost;
        public static bool BattleFuseNeedsCatalyst => GameBalance.Current.Battle.battleFuseNeedsCatalyst;
        public static bool BattleFuseInheritsKws => GameBalance.Current.Battle.battleFuseInheritsKws;
        public static int FuseKwLimit => GameBalance.Current.Battle.fuseKwLimit;
        public static int TerrainRounds => GameBalance.Current.Battle.terrainRounds;
        public static int SuddenDeathRound => GameBalance.Current.Battle.suddenDeathRound;
        public static int CatalystBonus => GameBalance.Current.Battle.catalystBonus;
        public static int LavaDamage => GameBalance.Current.Battle.lavaDamage;
        public static int ThornsDamage => GameBalance.Current.Battle.thornsDamage;
        public static int HolyHeal => GameBalance.Current.Battle.holyHeal;
        public static int RebornHp => GameBalance.Current.Battle.rebornHp;
        public static int BattlecryDamage => GameBalance.Current.Battle.battlecryDamage;
        public static int DeathrattleDraw => GameBalance.Current.Battle.deathrattleDraw;

        public static int[] RewardWeights => GameBalance.Current.Cards.rewardWeights;
        public static int[] EliteRewardWeights => GameBalance.Current.Cards.eliteRewardWeights;
        public static int RewardChoices => GameBalance.Current.Cards.rewardChoices;

        public static string FormatCardText(string template) => (template ?? string.Empty)
            .Replace("{战吼伤害}", BattlecryDamage.ToString())
            .Replace("{亡语抽牌}", DeathrattleDraw.ToString())
            .Replace("{催化加成}", CatalystBonus.ToString())
            .Replace("{地形回合}", TerrainRounds.ToString());
    }
}
