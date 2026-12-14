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

            // 用与节点同字体的标牌替代原型的占位图。
            var marker = CurrentMarker.GetComponent<Image>();
            marker.sprite = null;
            marker.material = null;
            marker.color = new Color32(27, 24, 45, 245);
            marker.rectTransform.sizeDelta = new Vector2(84, 36);
            Text tag = Instantiate(_label, marker.transform, false);
            tag.rectTransform.anchoredPosition = Vector2.zero;
            tag.text = "当前";
            tag.color = C.gold;
        }

        public void Bind(Run run, bool available, System.Action<string> enter)
        {
            _enter = enter;
            _label.color = available ? C.gold : C.text;
            Button.interactable = available;
            AvailableGlow.SetActive(available);
            CurrentMarker.SetActive(run.currentNode == NodeId);
            Ui.SetGray(Icon.gameObject, !available && !run.cleared.Contains(NodeId));
        }

        public void EnterNode()
        {
            if (Button.interactable) _enter?.Invoke(NodeId);
        }
    }
}
