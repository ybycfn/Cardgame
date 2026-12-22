using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    public sealed class MapNodeView : MonoBehaviour
    {
        public string NodeId;
        public Button Button;
        public Image Icon;
        public GameObject AvailableGlow, CurrentMarker;
        private System.Action<string> _enter;
        private Text _label;

        private void Awake()
        {
            _label = GetComponentInChildren<Text>(true);
            var outline = _label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(12, 11, 24, 235);
            outline.effectDistance = new Vector2(2, -2);

        }

        public void Bind(Run run, bool available, System.Action<string> enter)
        {
            _enter = enter;
            MapNode node = run.NodeBy(NodeId);
            Ui.SetSprite(Icon, ArtIds.NodeIcon(node.kind));
            _label.gameObject.SetActive(available || run.currentNode == NodeId);
            _label.text = node.kind == NodeKind.Event ? ChapterEvents.Label(ChapterEvents.StoryOf(node)) : node.label;
            _label.color = available ? C.gold : C.text;
            Button.interactable = available;
            AvailableGlow.SetActive(available);
            CurrentMarker.SetActive(run.currentNode == NodeId);
            Icon.color = run.cleared.Contains(NodeId) && run.currentNode != NodeId ? new Color(1, 1, 1, .55f) : Color.white;
        }

        public void EnterNode()
        {
            if (Button.interactable) _enter?.Invoke(NodeId);
        }
    }
}
