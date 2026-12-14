using UnityEngine;

namespace CardGame.UI
{
    public class HandCard : MonoBehaviour
    {
        public RectTransform Card;   // 真正被抬起的卡面（命中区的子节点）
        public Vector2 BasePos;      // 卡面在命中区里的基准位置（通常是 0）
        public float BaseAngle;      // 扇形里的倾角
        public float BaseScale;
        public float Lift;           // 完全抬起的高度
        public float HoverScale;     // 完全抬起时的缩放
        public float HoverAngle;     // 完全抬起时的倾角（保留扇形斜角，不摆正）
        public bool Pinned;          // 已选中（部署 / 指定目标中）：移入待出位置并摆正

        public bool InteractionEnabled = true;
        public Vector2 TargetPosition;
        public Vector2 PreparedOffset = new Vector2(0f, 135f);
        public float PreparedScale = 1.08f;

        private bool _hovered;
        private float _k;
        private float _pin, _shakeTime;
        private bool _initialized;
        private int _layer;

        public bool Hovered { get { return _hovered; } set { _hovered = value; } }

        public void Init()
        {
            _initialized = true;
            _k = 0f; _pin = 0f;
            TargetPosition = ((RectTransform)transform).anchoredPosition;
            Apply();
        }

        public void SetOrder(int order) { _layer = order; }
        public void Reject() { _shakeTime = 0.16f; }

        /// <summary>回到建卡时的叠放层级（鼠标离开这张卡时用）。</summary>
        public void RestoreLayer()
        {
            if (transform.GetSiblingIndex() != _layer) transform.SetSiblingIndex(_layer);
        }

        /// <summary>
        /// 鼠标是否落在这张牌的“折起位 ∪ 抬起位”范围里。
        /// 卡面抬起后会离开折起位，若只测折起位，鼠标跟着抬起的卡面往上走就会失去命中，
        /// 卡面落回去又再次命中，于是来回抖动；所以抬起后把范围并到抬起位，命中就不会断。
        /// </summary>
        public bool HitTest(Vector2 p, float cardW, float cardH)
        {
            if (!InteractionEnabled || Card == null) return false;
            Vector2 c = ((RectTransform)transform).anchoredPosition;
            Vector2 cardCenter = c + Card.anchoredPosition;
            float halfW = Mathf.Max(cardW, CardView.CardW * Card.localScale.x) * 0.5f;
            float halfH = CardView.CardH * Card.localScale.y * 0.5f;
            float lo = Mathf.Min(c.y - cardH * 0.5f, cardCenter.y - halfH);
            float hi = Mathf.Max(c.y + cardH * 0.5f, cardCenter.y + halfH);

            if (Mathf.Abs(p.x - cardCenter.x) > halfW) return false;
            return p.y >= lo && p.y <= hi;
        }

        private void Update()
        {
            if (!_initialized || Card == null) return;
            float blend = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            _k = Mathf.Lerp(_k, _hovered && InteractionEnabled ? 1f : 0f, blend);
            _pin = Mathf.Lerp(_pin, Pinned ? 1f : 0f, blend);
            RectTransform slot = (RectTransform)transform;
            slot.anchoredPosition = Vector2.Lerp(slot.anchoredPosition, TargetPosition, blend);
            _shakeTime = Mathf.Max(0, _shakeTime - Time.unscaledDeltaTime);
            Apply();
        }

        private void Apply()
        {
            if (Card == null) return;
            Vector2 pos = BasePos + Vector2.up * Mathf.Lerp(Lift * _k, 0f, _pin) + PreparedOffset * _pin;
            if (_shakeTime > 0f) pos.x += Mathf.Sin(_shakeTime * 120f) * 9f * (_shakeTime / 0.16f);
            Card.anchoredPosition = pos;
            Card.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(Mathf.Lerp(BaseAngle, HoverAngle, _k), 0f, _pin));
            float s = Mathf.Lerp(Mathf.Lerp(BaseScale, HoverScale, _k), BaseScale * PreparedScale, _pin);
            Card.localScale = new Vector3(s, s, 1f);
        }
    }

}
