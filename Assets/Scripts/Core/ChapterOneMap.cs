using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace CardGame.Core
{
    [Serializable]
    public sealed class ChapterOneMapRules
    {
        [Serializable]
        public sealed class Route
        {
            public int weight;
            public string[] layers;

            // 分叉所在层决定路线形状。两次分叉之间至少有一层汇合点。
            public int Forks => 10 * (2 + Array.IndexOf(layers, "risk")) + 2 + Array.IndexOf(layers, "choice");

            public bool Valid()
            {
                string[] required = { "risk", "battle", "camp", "elite", "choice", "chest" };
                if (layers == null || layers.Length != required.Length || !required.All(layers.Contains)) return false;
                int elite = Array.IndexOf(layers, "elite");
                int risk = Array.IndexOf(layers, "risk");
                int camp = Array.IndexOf(layers, "camp");
                return risk + 1 < Array.IndexOf(layers, "choice") && risk < camp &&
                       Array.IndexOf(layers, "battle") < camp && camp < elite && elite < layers.Length - 1;
            }
        }

        public int swapBattlePercent, swapEventPercent, heightVariation;
        public Route[] routes;

        public static ChapterOneMapRules Load()
        {
            const string path = GameBalance.ResourceFolder + "/ChapterOneMap";
            try
            {
                var asset = Resources.Load<TextAsset>(path);
                if (asset)
                {
                    var rules = JsonUtility.FromJson<ChapterOneMapRules>(asset.text);
                    if (rules != null && rules.Valid()) return rules;
                }
            }
            catch (ArgumentException e) { Debug.LogWarning(e.Message); }

            Debug.LogWarning(path + ".json 配置无效，使用第一章保底路线。");
            return new ChapterOneMapRules
            {
                swapBattlePercent = 50, swapEventPercent = 50, heightVariation = 80,
                routes = new[]
                {
                    new Route { weight = 1, layers = new[] { "risk", "battle", "camp", "elite", "choice", "chest" } },
                    new Route { weight = 1, layers = new[] { "battle", "risk", "camp", "elite", "chest", "choice" } }
                }
            };
        }

        public bool Valid()
        {
            return routes != null && routes.All(r => r != null && r.weight >= 0 && r.Valid()) &&
                   routes.Any(r => r.weight > 0) && swapBattlePercent >= 0 && swapBattlePercent <= 100 &&
                   swapEventPercent >= 0 && swapEventPercent <= 100 && heightVariation >= 0 && heightVariation <= 120;
        }

        public Route Pick(Random random, int previousForks)
        {
            var candidates = routes.Where(r => r.weight > 0 && r.Forks != previousForks).ToArray();
            if (candidates.Length == 0) candidates = routes.Where(r => r.weight > 0).ToArray();
            double ticket = random.NextDouble() * candidates.Sum(r => (double)r.weight);
            foreach (Route route in candidates)
            {
                ticket -= route.weight;
                if (ticket < 0) return route;
            }
            return candidates[candidates.Length - 1];
        }
    }

    [Serializable]
    public sealed class ChapterOneMap
    {
        public int seed;
        public int forks;
        public MapNode[] nodes;

        public static ChapterOneMap NewMap(string historyKey = null)
        {
            var rules = ChapterOneMapRules.Load();
            int seed = Guid.NewGuid().GetHashCode() & int.MaxValue;
            // 独立战斗预览和回归用例创建 Run 时不改变玩家上次的路线记录。
            if (historyKey == null) return Generate(rules, seed);
            var map = Generate(rules, seed, PlayerPrefs.GetInt(historyKey, -1));
            PlayerPrefs.SetInt(historyKey, map.forks);
            PlayerPrefs.Save();
            return map;
        }

        public static ChapterOneMap Generate(ChapterOneMapRules rules, int seed, int previousForks = -1)
        {
            var random = new Random(seed);
            var route = rules.Pick(random, previousForks);
            bool swapBattle = random.Next(100) < rules.swapBattlePercent;
            bool swapEvent = random.Next(100) < rules.swapEventPercent;
            var layers = new List<string[]> { new[] { "start" }, new[] { "n1" } };
            foreach (string role in route.layers)
            {
                string[] ids;
                switch (role)
                {
                    case "risk": ids = new[] { swapBattle ? "n3" : "n2a", swapEvent ? "n6a" : "n2b" }; break;
                    case "battle": ids = new[] { swapBattle ? "n2a" : "n3" }; break;
                    case "choice": ids = new[] { swapEvent ? "n2b" : "n6a", "n6b" }; break;
                    default: ids = new[] { role }; break;
                }
                if (ids.Length == 2 && random.Next(2) == 0) Array.Reverse(ids);
                layers.Add(ids);
            }
            layers.Add(new[] { "boss" });

            // 复用第一章内容和预制体 ID。坐标、边都属于本局，绝不改写模板。
            var nodes = new List<MapNode>();
            for (int i = 0; i < layers.Count; i++)
            {
                string[] ids = layers[i];
                int y = random.Next(-rules.heightVariation, rules.heightVariation + 1);
                for (int j = 0; j < ids.Length; j++)
                {
                    MapNode source = MapData.NodeBy(ids[j]);
                    nodes.Add(new MapNode
                    {
                        id = source.id, label = source.label, kind = source.kind, encId = source.encId,
                        x = -824 + i * 206,
                        y = ids.Length == 1 ? y : y / 2 + (j == 0 ? 184 : -184),
                        next = i + 1 < layers.Count ? layers[i + 1] : Array.Empty<string>()
                    });
                }
            }
            // 汇报版仅开放已完成正式美术的两个探索事件。旧屋实装保留，后续可恢复入池。
            var pool = new List<ChapterEvent> { ChapterEvent.Cradle, ChapterEvent.Altar };
            foreach (var node in nodes)
            {
                if (node.kind != NodeKind.Event) continue;
                int pick = random.Next(pool.Count);
                node.story = pool[pick];
                pool.RemoveAt(pick);
                node.label = ChapterEvents.Label(node.story);
            }
            return new ChapterOneMap { seed = seed, forks = route.Forks, nodes = nodes.ToArray() };
        }
    }
}
