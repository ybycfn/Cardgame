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
                variants.Add(map.forks);
                last = map.forks;
            }
            Check(new Run().NextNodes().Single().id == "n1", "旧存档入口失效");
            Check(!new ChapterOneMapRules.Route { layers = new[] { "risk", "choice", "battle", "camp", "elite", "chest" } }.Valid(),
                "相邻分叉未被拒绝");
            Debug.Log($"[第一章地图] 1000 局、4000 条路径通过，覆盖 {variants.Count} 种分叉布局。");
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
