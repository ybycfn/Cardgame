// 局外元进程（跨 run 永久累积）。纯逻辑：持久化由 SaveSystem 负责。
namespace CardGame.Core
{
    public static class Meta
    {
        /// <summary>已解锁数量（0 ~ Rules.UnlockTotal），决定奖励池里能出现哪些卡。</summary>
        public static int Unlocks { get; private set; }

        /// <summary>变化回调：SaveSystem 订阅后写入局外存档。</summary>
        public static System.Action Changed;

        public static void Set(int value)
        {
            if (value < 0) value = 0;
            if (value > Rules.UnlockTotal) value = Rules.UnlockTotal;
            if (value == Unlocks) return;
            Unlocks = value;
            if (Changed != null) Changed();
        }

        /// <summary>解锁下一个内容。已全部解锁时返回 false。</summary>
        public static bool AddUnlock()
        {
            if (Unlocks >= Rules.UnlockTotal) return false;
            Set(Unlocks + 1);
            return true;
        }

        /// <summary>下一个解锁项的展示名（结算界面用）</summary>
        public static string NextUnlockName()
        {
            int next = Unlocks + 1;
            foreach (string id in DB.CardOrder)
            {
                if (DB.Cards[id].unlock == next) return DB.Cards[id].name;
            }
            return null;
        }
    }
}