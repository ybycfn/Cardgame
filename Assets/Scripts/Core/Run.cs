// 一局 run 的状态：卡组、英雄血量、地图进度、营地
using System.Collections.Generic;

namespace CardGame.Core
{
    public enum NodeKind { Start, Battle, Camp, Boss }

    public class MapNode
    {
        public string id;
        public NodeKind kind;
        public string encId;
        public string label;
        // 地图 UI 坐标（设计分辨率 1920x1080，中心原点）
        public float x;
        public float y;
        public string[] next = new string[0];
    }

    public static class MapData
    {
        // 固定 demo 地图：起点 → 战 → 战 → (3A|3B) → 营地 → BOSS
        public static readonly MapNode[] Nodes =
        {
            new MapNode { id = "start", kind = NodeKind.Start, label = "起点", x = -740, y = -330, next = new[] { "b1" } },
            new MapNode { id = "b1", kind = NodeKind.Battle, encId = "b1", label = "战斗·哥布林巡逻队", x = -450, y = -140, next = new[] { "b2" } },
            new MapNode { id = "b2", kind = NodeKind.Battle, encId = "b2", label = "战斗·石像守卫", x = -160, y = 40, next = new[] { "b3a", "b3b" } },
            new MapNode { id = "b3a", kind = NodeKind.Battle, encId = "b3a", label = "战斗·狼群", x = 140, y = 210, next = new[] { "camp" } },
            new MapNode { id = "b3b", kind = NodeKind.Battle, encId = "b3b", label = "战斗·毒巢", x = 190, y = -120, next = new[] { "camp" } },
            new MapNode { id = "camp", kind = NodeKind.Camp, label = "营地", x = 470, y = 60, next = new[] { "boss" } },
            new MapNode { id = "boss", kind = NodeKind.Boss, encId = "boss", label = "BOSS·融合暴君", x = 740, y = 230, next = new string[0] },
        };

        public static MapNode NodeBy(string id)
        {
            for (int i = 0; i < Nodes.Length; i++) if (Nodes[i].id == id) return Nodes[i];
            return null;
        }
    }

    public class Run
    {
        public List<CardInst> deck = new List<CardInst>();
        public int heroHp = Rules.HeroMaxHp;
        public int heroMax = Rules.HeroMaxHp;
        public string currentNode = "start";
        public List<string> cleared = new List<string> { "start" };
        public bool campHealUsed;
        public bool campFuseUsed;
        public bool campRemoveUsed;

        public Run()
        {
            for (int i = 0; i < DB.StartingDeck.Length; i++) deck.Add(DB.MakeInst(DB.StartingDeck[i]));
        }

        public List<MapNode> NextNodes()
        {
            MapNode cur = MapData.NodeBy(currentNode);
            List<MapNode> list = new List<MapNode>();
            if (cur == null) return list;
            for (int i = 0; i < cur.next.Length; i++)
            {
                MapNode n = MapData.NodeBy(cur.next[i]);
                if (n != null) list.Add(n);
            }
            return list;
        }

        public void MoveTo(string id)
        {
            currentNode = id;
            if (!cleared.Contains(id)) cleared.Add(id);
        }

        public EncounterDef EncounterOf(string id)
        {
            MapNode n = MapData.NodeBy(id);
            if (n == null || string.IsNullOrEmpty(n.encId)) return null;
            EncounterDef e;
            return DB.Encounters.TryGetValue(n.encId, out e) ? e : null;
        }

        public void AddCard(string defId)
        {
            CardInst c = DB.MakeInst(defId);
            if (c != null) deck.Add(c);
        }

        public bool RemoveCard(int iid)
        {
            int i = deck.FindIndex(c => c.iid == iid);
            if (i < 0) return false;
            deck.RemoveAt(i);
            return true;
        }

        /// <summary>营地：回血</summary>
        public void CampHeal()
        {
            if (campHealUsed) return;
            campHealUsed = true;
            heroHp = System.Math.Min(heroMax, heroHp + Rules.CampHeal);
        }

        /// <summary>营地：免费融合两张随从卡</summary>
        public CardInst CampFuse(int iidA, int iidB)
        {
            if (campFuseUsed) return null;
            CardInst a = deck.Find(c => c.iid == iidA);
            CardInst b = deck.Find(c => c.iid == iidB);
            if (a == null || b == null || a == b || !a.IsMinion || !b.IsMinion) return null;
            CardInst product = DB.FuseCards(a, b, 0);
            deck.Remove(a);
            deck.Remove(b);
            deck.Add(product);
            campFuseUsed = true;
            return product;
        }
    }
}
