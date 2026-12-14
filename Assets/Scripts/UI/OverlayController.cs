using System.Collections;
using UnityEngine;

namespace CardGame.UI
{
    public sealed class OverlayController : MonoBehaviour
    {
        [Header("场景中的弹窗实例")]
        public PopupView Reward, Event, EventResult, Chest, Altar, Detail, Fuse, Result, Deck, Toast;
        private Coroutine _toast;

        public bool HasModal
        {
            get
            {
                foreach (PopupView view in Views())
                    if (view != Toast && view.gameObject.activeSelf) return true;
                return false;
            }
        }

        public PopupView[] Views()
        {
            return new[] { Reward, Event, EventResult, Chest, Altar, Detail, Fuse, Result, Deck, Toast };
        }

        public void CloseAll()
        {
            StopAllCoroutines();
            _toast = null;
            foreach (PopupView view in Views()) if (view) view.Close();
        }

        public void ShowToast(string message, float y)
        {
            if (_toast != null) StopCoroutine(_toast);
            Toast.Body.text = message;
            Toast.Content.anchoredPosition = new Vector2(0, y);
            Toast.Open();
            _toast = StartCoroutine(HideToast());
        }

        private IEnumerator HideToast()
        {
            yield return new WaitForSecondsRealtime(1.2f);
            Toast.Close();
            _toast = null;
        }
    }
}
