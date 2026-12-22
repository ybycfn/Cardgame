using System;
using System.Collections.Generic;
using System.Linq;
using CardGame.Core;
using UnityEditor;
using UnityEngine;

namespace CardGame.EditorTools
{
    public static class ChapterOneMapValidation
    {
        [MenuItem("CardGame/地图/验证第一章随机路线")]
        public static void Validate()
        {
            var asset = Resources.Load<TextAsset>(GameBalance.ResourceFolder + "/ChapterOneMap");
            var rules = asset ? JsonUtility.FromJson<ChapterOneMapRules>(asset.text) : null;
            Check(rules != null && rules.Valid(), "地图配置无效");
            var variants = new HashSet<int>();
            var eventPairs = new HashSet<(ChapterEvent, ChapterEvent)>();
            var shapes = rules.routes.Where(r => r.weight > 0).Select(r => r.Forks).Distinct().Count();
            int last = -1;
            for (int seed = 0; seed < 1000; seed++)
            {
                ChapterOneMap map = ChapterOneMap.Generate(rules, seed, last);
                Check(shapes == 1 || map.forks != last, "连续重复分叉层");
                if (seed == 0)
                {
                    string json = JsonUtility.ToJson(map);
                    Check(json == JsonUtility.ToJson(ChapterOneMap.Generate(rules, seed, last)), "相同输入无法复现");
                    var snapshot = new Run { chapterOneMap = map };
                    Check(snapshot.TryAdvance("n1"), "首战不可达");
                    Run loaded = JsonUtility.FromJson<Run>(JsonUtility.ToJson(snapshot));
                    Check(loaded.currentNode == "n1" && JsonUtility.ToJson(loaded.chapterOneMap) == json, "地图快照不一致");
                }
                CheckMap(map);
                MapNode[] events = map.nodes.Where(n => n.kind == NodeKind.Event).ToArray();
                Check(events.Length == 2 && events.All(n => (n.story == ChapterEvent.Cradle || n.story == ChapterEvent.Altar) &&
                    n.label == ChapterEvents.Label(n.story)) && events[0].story != events[1].story, "事件位置、名称或去重错误");
                eventPairs.Add((events[0].story, events[1].story));
                variants.Add(map.forks);
                last = map.forks;
            }
            Check(new Run().NextNodes().Single().id == "n1", "旧存档入口失效");
            Check(!new ChapterOneMapRules.Route { layers = new[] { "risk", "choice", "battle", "camp", "elite", "chest" } }.Valid(),
                "相邻分叉未被拒绝");
            Check(eventPairs.Count == 2, "两个正式探索事件没有覆盖两种顺序");
            CheckEvents();
            Debug.Log($"[第一章地图] 1000 局、4000 条路径通过，覆盖 {variants.Count} 种分叉布局和 {eventPairs.Count} 种事件顺序。");
        }

        private static void CheckEvents()
        {
            foreach (ChapterEvent story in Enum.GetValues(typeof(ChapterEvent)))
            {
                if (story == ChapterEvent.None) continue;
                var prefab = Resources.Load<GameObject>("ChapterOneEvents/" + story);
                Check(prefab && prefab.GetComponent<CardGame.UI.EventExploration>(), $"事件预制体缺失 {story}");
            }
            Check(DB.Encounters[ChapterEvents.Elite].isElite, "回声战斗必须是精英战");
            var run = new Run { heroHp = ChapterEvents.TwinsCost };
            Check(!ChapterEvents.TryResolve(run, ChapterEvent.Cradle, out _, ChapterEvents.Sister,
                ChapterEvents.Brother, ChapterEvents.TwinsCost) && run.deck.Count == 0 &&
                run.heroHp == ChapterEvents.TwinsCost && run.usedEvents.Count == 0, "心火不足时不应扣费");
            run.heroHp = Rules.HeroMaxHp;
            for (int i = 0; i < Rules.DeckMax; i++) run.AddCard(ChapterEvents.Brother);
            Check(!ChapterEvents.TryResolve(run, ChapterEvent.Echo, out _, ChapterEvents.Relic) &&
                run.gold == 0 && run.usedEvents.Count == 0, "满卡组不能提前获得金币");
            CardInst target = run.deck[1];
            Check(ChapterEvents.TryResolve(run, ChapterEvent.Altar, out _, ChapterEvents.Inscription, sacrifice: target)
                && run.Find(target.iid) == null && run.deck.Count == Rules.DeckMax &&
                run.deck.Last().defId == ChapterEvents.Inscription, "满卡组应能指定余灵交换");
            Check(!ChapterEvents.TryResolve(run, ChapterEvent.Altar, out _), "重复结算了同一事件");
            run.deck.Clear();
            Check(ChapterEvents.TryResolve(run, ChapterEvent.Echo, out _, ChapterEvents.Hearth), "无法获得旧屋馈赠");
            var saved = JsonUtility.FromJson<Run>(JsonUtility.ToJson(run));
            var boss = DB.Encounters["boss"];
            Check(saved.warmth == ChapterEvents.Warmth && saved.usedEvents.Count == 2 &&
                new Battle(saved, boss).enemyHeroHp == boss.heroHp - ChapterEvents.WatchmanDamage &&
                new Battle(saved, boss).enemyHeroHp == boss.heroHp, "守夜人削弱应保存且只触发一次");
        }

        private static void CheckMap(ChapterOneMap map)
        {
            Check(map.nodes.Length == MapData.Nodes.Length && map.nodes.Sum(n => n.next.Length) == 12, "与地图预制体不匹配");
            var visited = new HashSet<string>();
            for (int path = 0; path < 4; path++)
            {
                var run = new Run { chapterOneMap = map };
                int forks = 0, battles = 0;
                Check(!run.TryAdvance("boss"), "可以跳关");
                for (int step = 1; step <= 8; step++)
                {
                    MapNode from = run.NodeBy(run.currentNode);
                    List<MapNode> next = run.NextNodes();
                    Check(next.Count == 1 || next.Count == 2, "断路或分支数错误");
                    int pick = next.Count == 2 ? (path >> forks++) & 1 : 0;
                    MapNode target = next[pick];
                    Check(target.x > from.x && run.TryAdvance(target.id), "无法前进");
                    if (next.Count == 2) Check(!run.TryAdvance(next[1 - pick].id), "能横跳至另一支路");
                    if (target.kind == NodeKind.Battle) battles++;
                    if (!string.IsNullOrEmpty(target.encId)) Check(run.EncounterOf(target.id) != null, "遭遇缺失");
                    if (target.kind == NodeKind.Elite) Check(run.cleared.Contains("camp"), "营地晚于精英");
                }
                Check(forks == 2 && battles >= 2 && battles <= 3 && run.cleared[1] == "n1" &&
                      run.cleared.Contains("elite") && run.cleared.Contains("chest") &&
                      run.currentNode == "boss" && run.NextNodes().Count == 0, "节奏或终点错误");
                visited.UnionWith(run.cleared);
            }
            Check(visited.SetEquals(MapData.Nodes.Select(n => n.id)), "存在孤立节点");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
