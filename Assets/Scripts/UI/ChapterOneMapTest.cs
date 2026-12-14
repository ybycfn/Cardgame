using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    // 独立走图，使用正式地图与前进判定，跳过战斗、结算和写档。
    public sealed class ChapterOneMapTest : MonoBehaviour
    {
        public MapScreen Map;
        public Text Progress, Hint;
        public Button Reroll, Restart;
        public Run Preview { get; private set; }

        private void Start()
        {
            Reroll.onClick.AddListener(NewMap);
            Restart.onClick.AddListener(Replay);
            NewMap();
        }

        private void NewMap() => Begin(ChapterOneMap.NewMap("cardgame.preview.lastForks"));
        private void Replay() => Begin(Preview.chapterOneMap);

        private void Begin(ChapterOneMap map)
        {
            Preview = new Run { chapterOneMap = map };
            Refresh();
        }

        private void Advance(string id)
        {
            if (Preview.TryAdvance(id)) Refresh();
        }

        private void Refresh()
        {
            Map.ShowRoute(Preview, Advance);
            MapNode node = Preview.NodeBy(Preview.currentNode);
            Progress.text = $"第 {Preview.cleared.Count - 1} / 8 步    ·    {node.label}";
            Hint.text = node.kind == NodeKind.Boss ? "已抵达守夜人    ·    可原图重走，尝试另一条路" :
                node.next.Length == 2 ? "选择一条岔路    ·    另一条路将关闭" : "点击发光节点前进    ·    测试时跳过战斗与结算";
        }
    }
}
