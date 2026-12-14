using System.Collections;
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    public class MapScreen : MonoBehaviour
    {
        [SerializeField] private MapNodeView[] _nodes;
        [SerializeField] private Text _health, _deckCount, _unlocks;
        [SerializeField] private Button _deckButton;
        private GameRoot _app;
        private MapConnection[] _paths;
        private readonly Dictionary<string, RectTransform> _positions = new Dictionary<string, RectTransform>();

        public void Show(GameRoot app)
        {
            _app = app;
            ShowRoute(app.Run, app.EnterNode);
            _health.text = app.Run.heroHp + "/" + app.Run.heroMax;
            _deckCount.text = "卡组 " + app.Run.deck.Count + "/" + Rules.DeckMax + " 张";
            _unlocks.text = "解锁 " + Meta.Unlocks + "/" + Rules.UnlockTotal;
        }

        public void ShowRoute(Run run, System.Action<string> enter)
        {
            gameObject.SetActive(true);
            StopAllCoroutines();
            if (_paths == null)
            {
                _paths = GetComponentsInChildren<MapConnection>(true);
                foreach (MapNodeView view in _nodes) _positions.Add(view.NodeId, (RectTransform)view.transform);
            }
            HashSet<string> next = new HashSet<string>();
            foreach (MapNode node in run.NextNodes()) next.Add(node.id);
            int pathIndex = 0;
            foreach (MapNodeView view in _nodes)
            {
                MapNode node = run.NodeBy(view.NodeId);
                RectTransform from = _positions[node.id];
                from.anchoredPosition = new Vector2(node.x, node.y);
                foreach (string target in node.next)
                {
                    MapConnection path = _paths[pathIndex++];
                    path.From = from;
                    path.To = _positions[target];
                    path.name = node.id + "_to_" + target;
                    bool visited = run.cleared.Contains(node.id) && run.cleared.Contains(target);
                    bool reachable = node.id == run.currentNode;
                    path.GetComponent<Image>().color = visited ? new Color32(204, 148, 67, 255)
                        : reachable ? new Color32(255, 218, 116, 255) : new Color32(117, 91, 66, 190);
                    path.Thickness = visited || reachable ? 8 : 5;
                }
                bool available = next.Contains(node.id);
                view.Icon.rectTransform.localScale = Vector3.one;
                view.Bind(run, available, enter);
                if (available) StartCoroutine(Pulse(view.Icon.rectTransform));
            }
        }

        public void ShowDeck() { if (_app != null) Overlays.ShowDeck(_app); }

        public void Hide()
        {
            StopAllCoroutines();
            gameObject.SetActive(false);
        }

        private IEnumerator Pulse(RectTransform rect)
        {
            float time = 0;
            while (rect != null)
            {
                time += Time.deltaTime;
                float k = (Mathf.Sin(time * Mathf.PI / .6f) + 1) * .5f;
                rect.localScale = Vector3.one * Mathf.Lerp(1, 1.15f, k);
                yield return null;
            }
        }
    }
}
