using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CardGame.Core;

namespace CardGame.EditorTools
{
    internal static partial class BalanceWorkbookImport
    {
        private static readonly IReadOnlyDictionary<string, NodeKind> ChapterNodeKinds =
            Labels<NodeKind>("起点", "普通战", "精英", "事件", "营地", "祭坛", "宝箱", "首领");
        private static readonly IReadOnlyDictionary<string, int> ChapterLanes = new Dictionary<string, int>
        {
            ["左"] = 1, ["中"] = 2, ["右"] = 4,
        };

        public static ChapterTwo ReadChapterTwo(BalanceWorkbook book)
        {
            MapNode[] nodes = ReadChapterNodes(book);
            var rules = new Settings(book, "关卡规则");
            int rounds = rules.Int("守灯回合总数", 1, 20);
            int first = rules.Int("首次灯咒回合", 1);
            return new ChapterTwo
            {
                nodes = nodes,
                encounters = ReadEncounters(book, GameBalance.Current.EnemiesById, nodes, true),
                holdLane = rules.Int("守灯车道", 1, 3) - 1,
                holdRounds = rounds,
                holdRequired = rules.Int("守灯达标次数", 1, rounds),
                registryHeal = rules.Int("名册事件回血", 0),
                firstCurse = first,
                delayedCurse = rules.Int("达标后首次灯咒回合", first),
                curseInterval = rules.Int("灯咒回合间隔", 1),
                phaseThreshold = rules.Int("二阶段生命阈值百分比", 1, 99),
                baseCurseDamage = rules.Int("一阶段每路伤害", 1),
                finalCurseDamage = rules.Int("二阶段每路伤害", 1),
                baseCurseMasks = ReadLanePattern(rules.Row("一阶段车道顺序")),
                finalCurseMasks = ReadLanePattern(rules.Row("二阶段车道顺序")),
            };
        }

        private static MapNode[] ReadChapterNodes(BalanceWorkbook book)
        {
            var nodes = new Dictionary<string, MapNode>(StringComparer.Ordinal);
            var sources = new Dictionary<string, BalanceRow>(StringComparer.Ordinal);
            foreach (BalanceRow row in book.Read("章节节点", "ID", "名称", "类型", "X", "Y", "遭遇ID", "去向"))
            {
                string id = Id(row, "ID");
                if (!ChapterTwo.Contains(id)) throw row.Error("ID", "封灯渡的节点 ID 使用 c2_ 前缀。");
                NodeKind kind = Choose(row, "类型", ChapterNodeKinds);
                if (kind == NodeKind.Start && id != ChapterTwo.Entry || kind == NodeKind.Boss && id != ChapterTwo.Gate)
                    throw row.Error("类型", "起点用 c2_start，首领用 c2_gate。");
                bool fight = kind == NodeKind.Battle || kind == NodeKind.Elite || kind == NodeKind.Boss;
                string encounter = fight ? Id(row, "遭遇ID") : row.Get("遭遇ID");
                if (!fight && encounter.Length > 0) throw row.Error("遭遇ID", "战斗节点才填写遭遇 ID。");
                if ((id == ChapterTwo.Lamp || id == ChapterTwo.Gate || encounter == ChapterTwo.Lamp || encounter == ChapterTwo.Gate) &&
                    id != encounter)
                    throw row.Error("遭遇ID", "守灯与船闸需要引用同名遭遇。");
                var next = row.List("去向");
                if (next.Distinct().Count() != next.Length) throw row.Error("去向", "去向重复。");
                if ((id == ChapterTwo.Gate) != (next.Length == 0)) throw row.Error("去向", "封灯船闸结束本章，其余节点需填写去向。");
                Add(nodes, id, new MapNode
                {
                    id = id, label = row.Required("名称"), kind = kind,
                    x = row.Int("X", -960, 960), y = row.Int("Y", -540, 540),
                    encId = encounter, next = next,
                }, row, "ID");
                sources.Add(id, row);
            }
            foreach (var expected in new Dictionary<string, NodeKind>
            {
                [ChapterTwo.Entry] = NodeKind.Start, [ChapterTwo.Camp] = NodeKind.Camp,
                [ChapterTwo.Registry] = NodeKind.Event, [ChapterTwo.Lamp] = NodeKind.Battle, [ChapterTwo.Gate] = NodeKind.Boss,
            })
            {
                if (!nodes.TryGetValue(expected.Key, out MapNode node))
                    throw new InvalidDataException($"「章节节点」缺少 {expected.Key}。");
                if (node.kind != expected.Value)
                    throw sources[node.id].Error("类型", "请保留此剧情节点在模板中的类型。");
            }
            var reached = new HashSet<string>(StringComparer.Ordinal);
            var visiting = new HashSet<string>(StringComparer.Ordinal);
            Visit(ChapterTwo.Entry);
            if (reached.Count != nodes.Count)
            {
                string unreachable = nodes.Keys.First(id => !reached.Contains(id));
                throw sources[unreachable].Error("ID", "从起点无法到达此节点。");
            }
            return nodes.Values.ToArray();

            void Visit(string id)
            {
                if (reached.Contains(id)) return;
                visiting.Add(id);
                foreach (string target in nodes[id].next)
                {
                    Reference(nodes, target, sources[id], "去向");
                    if (visiting.Contains(target)) throw sources[id].Error("去向", "路线中存在回环。");
                    Visit(target);
                }
                visiting.Remove(id);
                reached.Add(id);
            }
        }

        private static int[] ReadLanePattern(BalanceRow row)
        {
            string[] entries = row.List("数值");
            if (entries.Length == 0) throw row.Error("数值", "请至少填写一组车道。");
            var masks = new List<int>();
            foreach (string entry in entries)
            {
                int mask = 0;
                foreach (string lane in entry.Split('+'))
                {
                    int bit = Choose(row, "数值", ChapterLanes, lane.Trim());
                    if ((mask & bit) != 0) throw row.Error("数值", "同一道灯咒中的车道重复。");
                    mask |= bit;
                }
                masks.Add(mask);
            }
            return masks.ToArray();
        }
    }
}
