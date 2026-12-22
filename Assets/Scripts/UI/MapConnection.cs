using UnityEngine;

namespace CardGame.UI
{
    /// <summary>路径跟随场景节点位置，拖动节点后仍保持连线。</summary>
    [ExecuteAlways]
    public sealed class MapConnection : MonoBehaviour
    {
        public RectTransform From, To;
        public float Thickness = 6;

        private void LateUpdate()
        {
            if (!From || !To) return;
            RectTransform rect = (RectTransform)transform;
            Vector2 from = transform.parent.InverseTransformPoint(From.position);
            Vector2 to = transform.parent.InverseTransformPoint(To.position);
            Vector2 delta = to - from;
            rect.anchoredPosition = (from + to) * .5f;
            rect.sizeDelta = new Vector2(Mathf.Max(0, delta.magnitude - 114), Thickness);
            rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }
    }
}
