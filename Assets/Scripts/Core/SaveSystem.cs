// 存档：局外元进程（PlayerPrefs）+ 局内 run 快照（persistentDataPath/run.json）
using System.IO;
using UnityEngine;

namespace CardGame.Core
{
    public static class SaveSystem
    {
        private const string MetaKey = "cardgame.meta.unlocks";

        public static string RunPath
        {
            get { return Path.Combine(Application.persistentDataPath, "run.json"); }
        }

        /// <summary>读取局外解锁进度，并挂上自动写盘回调。App 启动时调用一次。</summary>
        public static void LoadMeta()
        {
            Meta.Changed -= OnMetaChanged;
            Meta.Set(PlayerPrefs.GetInt(MetaKey, 0));
            Meta.Changed += OnMetaChanged;
        }

        private static void OnMetaChanged()
        {
            PlayerPrefs.SetInt(MetaKey, Meta.Unlocks);
            PlayerPrefs.Save();
        }

        public static void SaveRun(Run run)
        {
            if (run == null) return;
            try
            {
                File.WriteAllText(RunPath, JsonUtility.ToJson(run), new System.Text.UTF8Encoding(false));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[存档失败] " + e.Message);
            }
        }

        public static bool HasRun()
        {
            try { return File.Exists(RunPath); }
            catch { return false; }
        }

        public static Run LoadRun()
        {
            try
            {
                if (!File.Exists(RunPath)) return null;
                string json = File.ReadAllText(RunPath, new System.Text.UTF8Encoding(false));
                Run run = JsonUtility.FromJson<Run>(json);
                if (run == null || run.deck == null || run.deck.Count == 0) return null;
                int max = 0;
                foreach (CardInst c in run.deck) if (c.iid > max) max = c.iid;
                DB.BumpIid(max);
                return run;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[读档失败] " + e.Message);
                return null;
            }
        }

        public static void ClearRun()
        {
            try { if (File.Exists(RunPath)) File.Delete(RunPath); }
            catch { }
        }
    }
}
