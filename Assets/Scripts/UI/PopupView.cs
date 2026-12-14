using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CardGame.UI
{
    /// <summary>预先制作的弹窗；打开时只填内容，不销毁或重建排版。</summary>
    public sealed class PopupView : MonoBehaviour
    {
        public Text Title, Body, Hint, Extra;
        public Image Illustration;
        public Button Blocker;
        public Button[] Actions;
        public RectTransform Content;
        public CardPresenter CardPrefab;
        public CardPresenter[] Cards;
        public Text[] CardCaptions;

        public void Open()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public void BindAction(int index, System.Action callback, string label = null)
        {
            Button button = Actions[index];
            button.onClick.RemoveAllListeners();
            if (callback != null) button.onClick.AddListener(new UnityAction(callback));
            if (label != null) button.GetComponentInChildren<Text>(true).text = label;
        }

        public void BindBlocker(System.Action callback)
        {
            Blocker.onClick.RemoveAllListeners();
            if (callback != null) Blocker.onClick.AddListener(new UnityAction(callback));
        }
    }
}
