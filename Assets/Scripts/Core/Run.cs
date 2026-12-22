// 一局 run 的状态：卡组、英雄血量、地图进度、营地 / 祭坛 / 事件
using System.Collections.Generic;

namespace CardGame.Core
{
    public enum NodeKind { Start, Battle, Elite, Event, Camp, Altar, Chest, Boss }

    [System.Serializable]
    public class MapNode
    {
        public string id;
        public NodeKind kind;
        public ChapterEvent story;
        public string encId;
        public string label;
        // 地图 UI 坐标（设计分辨率 1920x1080，中心原点）
        public float x;
        public float y;
        public string[] next = new string[0];
    }

    public static class MapData
    {
        // 第一章内容模板，原始坐标与连线用于场景制作和兼容旧存档。
        // 起点 → 战斗 → 二选一(战斗|事件) → 战斗 → 营地 → 精英 → 二选一(事件|祭坛) → 宝箱 → 守夜人
        public static readonly MapNode[] Nodes =
        {
            new MapNode { id = "start", kind = NodeKind.Start, label = "起点", x = -800, y = -300, next = new[] { "n1" } },

            new MapNode { id = "n1", kind = NodeKind.Battle, encId = "n1", label = "战斗·哥布林巡逻队", x = -600, y = -140, next = new[] { "n2a", "n2b" } },

            new MapNode { id = "n2a", kind = NodeKind.Battle, encId = "n2a", label = "战斗·石像与猎犬", x = -400, y = 40, next = new[] { "n3" } },
            new MapNode { id = "n2b", kind = NodeKind.Event, story = ChapterEvent.Cradle, label = "事件·摇篮", x = -400, y = -320, next = new[] { "n3" } },

            new MapNode { id = "n3", kind = NodeKind.Battle, encId = "n3", label = "战斗·腐骸犬群", x = -180, y = -140, next = new[] { "camp" } },

            new MapNode { id = "camp", kind = NodeKind.Camp, label = "营地", x = 40, y = 0, next = new[] { "elite" } },

            new MapNode { id = "elite", kind = NodeKind.Elite, encId = "elite", label = "精英·毒巢", x = 260, y = -140, next = new[] { "n6a", "n6b" } },

            new MapNode { id = "n6a", kind = NodeKind.Event, story = ChapterEvent.Altar, label = "事件·饥饿的献火台", x = 480, y = 40, next = new[] { "chest" } },
            new MapNode { id = "n6b", kind = NodeKind.Altar, label = "祭坛·融合", x = 480, y = -320, next = new[] { "chest" } },

            new MapNode { id = "chest", kind = NodeKind.Chest, label = "宝箱", x = 680, y = -140, next = new[] { "boss" } },

            new MapNode { id = "boss", kind = NodeKind.Boss, encId = "boss", label = "首领·守夜人", x = 870, y = 60, next = new string[0] },
        };

        public static MapNode NodeBy(string id)
        {
            for (int i = 0; i < Nodes.Length; i++) if (Nodes[i].id == id) return Nodes[i];
            return null;
        }
    }

    [System.Serializable]
    public class Run
    {
        public List<CardInst> deck = new List<CardInst>();
        public int heroHp;
        public int heroMax;
        public string currentNode = "start";
        public ChapterOneMap chapterOneMap;
        public List<string> cleared = new List<string> { "start" };

        // 营地三选一：-1 未选择，0 回血，1 免费融合，2 升级牌
        public int campChoice = -1;
        // 祭坛强制融合是否已完成
        public bool altarDone;
        // 本局已经历过的事件（避免重复）
        public List<string> usedEvents = new List<string>();
        public int gold, warmth;
        public int watchmanOpeningDamage;
        public bool inChapterTwo;
        public RegistryChoice registryChoice;
        public int lampScore;

        public static Run Create(ChapterOneMap map = null)
        {
            Run run = CreateParty();
            run.chapterOneMap = map ?? ChapterOneMap.NewMap();
            return run;
        }

        private static Run CreateParty()
        {
            var run = new Run { heroHp = Rules.HeroMaxHp, heroMax = Rules.HeroMaxHp };
            foreach (string id in DB.StartingDeck) run.deck.Add(DB.MakeInst(id));
            return run;
        }

        public List<MapNode> NextNodes()
        {
            MapNode cur = NodeBy(currentNode);
            List<MapNode> list = new List<MapNode>();
            if (cur == null) return list;
            for (int i = 0; i < cur.next.Length; i++)
            {
                MapNode n = NodeBy(cur.next[i]);
                if (n != null) list.Add(n);
            }
            return list;
        }

        public bool TryAdvance(string id)
        {
            if (!NextNodes().Exists(n => n.id == id)) return false;
            MoveTo(id);
            return true;
        }

        public void MoveTo(string id)
        {
            currentNode = id;
            if (!cleared.Contains(id)) cleared.Add(id);
        }

        public static Run CreateChapterTwo()
        {
            Run run = CreateParty();
            run.inChapterTwo = true;
            run.cleared.Clear();
            run.MoveTo(ChapterTwo.Entry);
            return run;
        }

        public MapNode NodeBy(string id)
        {
            if (inChapterTwo) return ChapterTwo.NodeBy(id);
            if (chapterOneMap?.nodes == null || chapterOneMap.nodes.Length == 0) return MapData.NodeBy(id);
            return System.Array.Find(chapterOneMap.nodes, node => node.id == id);
        }

        public EncounterDef EncounterOf(string id)
        {
            MapNode node = NodeBy(id);
            if (node == null || string.IsNullOrEmpty(node.encId)) return null;
            if (inChapterTwo) return ChapterTwo.EncounterBy(node.encId);
            return DB.Encounters.TryGetValue(node.encId, out EncounterDef encounter) ? encounter : null;
        }

        public CardInst Find(int iid)
        {
            return deck.Find(c => c.iid == iid);
        }

        public bool AddCard(string defId)
        {
            if (deck.Count >= Rules.DeckMax) return false;
            CardInst c = DB.MakeInst(defId);
            if (c == null) return false;
            deck.Add(c);
            return true;
        }

        public bool RemoveCard(int iid)
        {
            int i = deck.FindIndex(c => c.iid == iid);
            if (i < 0) return false;
            deck.RemoveAt(i);
            return true;
        }

        /// <summary>升级一张牌：攻 +1 血 +1，可叠加、无上限。</summary>
        public bool UpgradeCard(int iid)
        {
            CardInst c = Find(iid);
            if (c == null || !c.IsMinion) return false;
            c.level++;
            c.atk += Rules.UpgradeAtk;
            c.hp += Rules.UpgradeHp;
            return true;
        }

        /// <summary>营地里可升级的随从</summary>
        public List<CardInst> UpgradableMinions()
        {
            List<CardInst> list = new List<CardInst>();
            foreach (CardInst c in deck) if (c.IsMinion) list.Add(c);
            return list;
        }

        // ---------------- 营地三选一 ----------------

        public bool CanCampAct() { return campChoice < 0; }

        /// <summary>营地：回心火（+Rules.CampHeal）</summary>
        public bool CampHeal()
        {
            if (!CanCampAct()) return false;
            campChoice = 0;
            heroHp = System.Math.Min(heroMax, heroHp + Rules.CampHeal);
            return true;
        }

        /// <summary>营地：免费全局融合一次（选择并入 <see cref="GlobalFuse"/>）</summary>
        public bool CampPickFuse()
        {
            if (!CanCampAct()) return false;
            campChoice = 1;
            return true;
        }

        /// <summary>营地：升级 1 张牌（选择并入 <see cref="UpgradeCard"/>）</summary>
        public bool CampPickUpgrade()
        {
            if (!CanCampAct()) return false;
            campChoice = 2;
            return true;
        }

        // ---------------- 全局融合（营地 / 祭坛） ----------------

        public static bool CanFuse(CardInst a, CardInst b)
        {
            return a != null && b != null && a != b && a.CanBeMaterial && b.CanBeMaterial;
        }

        /// <summary>全局融合：永久消耗两张随从卡，产物入组（卡组净 -1）。</summary>
        public CardInst GlobalFuse(int iidA, int iidB, int bonus = 0)
        {
            CardInst a = Find(iidA);
            CardInst b = Find(iidB);
            if (!CanFuse(a, b)) return null;
            CardInst product = DB.FuseCards(a, b, bonus);
            deck.Remove(a);
            deck.Remove(b);
            deck.Add(product);
            return product;
        }

        /// <summary>祭坛：强制融合（免费），完成后才能离开。</summary>
        public CardInst AltarFuse(int iidA, int iidB)
        {
            CardInst p = GlobalFuse(iidA, iidB, 0);
            if (p != null) altarDone = true;
            return p;
        }
    }
}
