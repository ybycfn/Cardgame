// 地图屏：构建分支节点图 + 顶栏状态 + 卡组查看（对应 Cocos 工程的 ScreenMap.ts）
using System.Collections;
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    public class MapScreen : MonoBehaviour
    {
        private static string NodeIcon(NodeKind kind)
        {
            switch (kind)
            {
                case NodeKind.Start: return "地图_节点_起点";
                case NodeKind.Camp: return "地图_节点_营地";
                case NodeKind.Boss: return "地图_节点_BOSS";
            }
            return "地图_节点_战斗";
        }

        public void Show(IApp app)
        {
            RectTransform root = (RectTransform)transform;
            root.gameObject.SetActive(true);
            Ui.Clear(root);

            Ui.Pic(root, "地图_地图背景", 1920, 1080);

            // 路径连线
            RectTransform lines = Ui.Node(root, "lines");
            foreach (MapNode n in MapData.Nodes)
            {
                foreach (string nx in n.next)
                {
                    MapNode b = MapData.NodeBy(nx);
                    Ui.Line(lines, new Vector2(n.x, n.y), new Vector2(b.x, b.y), 6f, new Color32(120, 90, 60, 200));
                }
            }

            List<string> nexts = new List<string>();
            foreach (MapNode n in app.Run.NextNodes()) nexts.Add(n.id);

            foreach (MapNode n in MapData.Nodes)
            {
                Image icon = Ui.Pic(root, NodeIcon(n.kind), 96, 96, n.x, n.y);
                Ui.Label(root, n.label, 20, C.text, n.x, n.y - 66f, true);

                bool isNext = nexts.Contains(n.id);
                bool isCleared = app.Run.cleared.Contains(n.id);
                if (isNext)
                {
                    StartCoroutine(Pulse(icon.rectTransform));
                    MapNode captured = n;
                    Ui.On(icon.gameObject, () =>
                    {
                        app.Run.MoveTo(captured.id);
                        if (captured.kind == NodeKind.Camp) app.ShowCamp();
                        else app.ShowBattle(captured.id);
                    });
                }
                else if (!isCleared)
                {
                    Ui.SetGray(icon.gameObject, true);
                }

                if (n.id == app.Run.currentNode)
                    Ui.Pic(root, "地图_标记_当前位置", 56, 56, n.x, n.y + 62f);
            }

            // 顶栏
            RectTransform bar = Ui.Panel(root, 640, 84, 0, 486);
            Image hp = Ui.Pic(bar, "图标_血量红心", 44, 44, -240, 0);
            Ui.Label(hp.transform, app.Run.heroHp + "/" + app.Run.heroMax, 24, Color.white, 54, 0, true);
            Ui.Label(bar, "卡组 " + app.Run.deck.Count + " 张", 24, C.text, 30, 0, true);
            Ui.Btn(bar, "查看卡组", 170, 56, () => ShowDeck(app), 210, 0, 22);

            Ui.Label(root, "选择发光的节点前进", 24, C.dim, 0, -500);
        }

        public void Hide()
        {
            StopAllCoroutines();
            gameObject.SetActive(false);
        }

        private IEnumerator Pulse(RectTransform rt)
        {
            float t = 0f;
            while (rt != null)
            {
                t += Time.deltaTime;
                float k = (Mathf.Sin(t * Mathf.PI / 0.6f) + 1f) * 0.5f;
                rt.localScale = Vector3.one * Mathf.Lerp(1f, 1.15f, k);
                yield return null;
            }
        }

        private void ShowDeck(IApp app)
        {
            RectTransform layer = Ui.Node(app.LayerPopup, "deckView");
            Ui.Blocker(layer, 200, () => Object.Destroy(layer.gameObject));
            Ui.Panel(layer, 1500, 900);
            Ui.Label(layer, "我的卡组（" + app.Run.deck.Count + " 张）— 点击卡牌看详情", 30, C.gold, 0, 400, true);

            List<CardInst> deck = app.Run.deck;
            for (int i = 0; i < deck.Count; i++)
            {
                int col = i % 8, row = i / 8;
                float x = (col - 3.5f) * 172f, y = 190f - row * 250f;
                CardInst c = deck[i];
                RectTransform card = CardView.BuildCard(layer, CardView.InstToData(c), 0.8f, x, y);
                Ui.On(card.gameObject, () => Overlays.ShowCardDetail(app, CardView.InstToData(c)));
            }

            Ui.Btn(layer, "关闭", 160, 60, () => Object.Destroy(layer.gameObject), 0, -400);
        }
    }
}
