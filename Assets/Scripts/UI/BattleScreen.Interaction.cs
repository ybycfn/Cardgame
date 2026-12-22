using System.Collections;
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CardGame.UI
{
    public partial class BattleScreen
    {
        [Header("出牌反馈与敌方预备区")]
        [SerializeField] private BattleFeedback _feedback;
        [SerializeField] private IntentCardView[] _intentCards;
        [SerializeField] private Text _intentSummary;
        [SerializeField, Range(0.1f, 0.25f)] private float _attackImpactTime = 1f / 6f;
        [SerializeField, Range(0.28f, 0.5f)] private float _attackDuration = 0.35f;
        [SerializeField] private float _dealDuration = 0.22f;
        private BattleSnapshot _display;
        private readonly Dictionary<int, HandCard> _handSlots = new Dictionary<int, HandCard>();
        private float _attackRecoverAt;
        private Coroutine _shake;

        [Header("可收起的手牌区")]
        [SerializeField] private Button _handDrawerButton;
        [SerializeField] private Text _handDrawerLabel;
        [SerializeField] private Image _handDrawerBackground;
        private CanvasGroup _handDrawerGroup;
        private bool _drawerEnabled, _drawerOpen;
        private float _drawerProgress;

        private bool HandVisible => !_drawerEnabled || (_drawerOpen && _drawerProgress >= .85f);

        private void InitHandDrawer()
        {
            _drawerEnabled = _worldStage && _worldStage.Grid && _handDrawerButton;
            _drawerOpen = !_drawerEnabled;
            _drawerProgress = _drawerOpen ? 1f : 0f;
            if (!_handDrawerGroup) _handDrawerGroup = _handLayer.GetComponent<CanvasGroup>();
            if (!_handDrawerGroup) _handDrawerGroup = _handLayer.gameObject.AddComponent<CanvasGroup>();
            if (_handDrawerButton)
            {
                _handDrawerButton.gameObject.SetActive(_drawerEnabled);
                _handDrawerButton.onClick.RemoveListener(ToggleHandDrawer);
                _handDrawerButton.onClick.AddListener(ToggleHandDrawer);
            }
            RefreshHandDrawer(0);
        }

        public void ToggleHandDrawer()
        {
            if (!_drawerEnabled || !CanInteract) return;
            if (_drawerOpen && _mode.kind != ModeKind.Idle) CancelSelection();
            SetHandDrawer(!_drawerOpen);
            Sound(_drawerOpen ? "select" : "cancel");
        }

        private void SetHandDrawer(bool open)
        {
            if (!_drawerEnabled) return;
            _drawerOpen = open;
            if (!open)
            {
                _fanHover = -1;
                foreach (HandCard card in _fan) if (card) card.Hovered = false;
                ApplyFanLayers(-1);
            }
            RefreshHandDrawer(0);
        }

        private void RefreshHandDrawer(float dt)
        {
            if (!_handDrawerGroup) return;
            _drawerProgress = Mathf.MoveTowards(_drawerProgress, _drawerOpen ? 1f : 0f, dt * 5f);
            float opacity = Mathf.SmoothStep(0f, 1f, _drawerProgress);
            _handDrawerGroup.alpha = opacity;
            _handDrawerGroup.blocksRaycasts = HandVisible;
            _handDrawerGroup.interactable = HandVisible;
            if (_handDrawerBackground)
            {
                Color tint = _handDrawerBackground.color;
                tint.a = opacity;
                _handDrawerBackground.color = tint;
                _handDrawerBackground.raycastTarget = false;
            }
            if (_drawerEnabled && _handDrawerLabel && _display != null)
                _handDrawerLabel.text = $"手牌 {_display.hand.Count}/{Rules.HandMax}    {(_drawerOpen ? "收起 ▾" : "展开 ▴")}";
        }

        private bool CanInteract
        {
            get { return _shown && _battle != null && !_anim && !_ended && _battle.over == BattleResult.None
                    && _app != null && !_app.Overlays.HasModal; }
        }

        private void Sound(string cue) { if (_feedback) _feedback.Play(cue); }

        private void RefreshControls()
        {
            bool allowed = CanInteract;
            if (_hintLabel) _hintLabel.enabled = !_anim && !_ended;
            if (_worldStage && _hintSurface) _hintSurface.gameObject.SetActive(_hintLabel.enabled);
            Button end = _endBtn.GetComponent<Button>();
            if (end) end.interactable = allowed && _mode.kind == ModeKind.Idle;
            Ui.SetGray(_endBtn.gameObject, !allowed || _mode.kind != ModeKind.Idle);
            if (_handDrawerButton && _drawerEnabled) _handDrawerButton.interactable = allowed;
            foreach (HandCard card in _fan) if (card) card.InteractionEnabled = allowed && HandVisible;
            if (_battle != null) UpdateExplorationWeapon();
        }

        private void ReadBattleInput()
        {
            if (!CanInteract) return;
            bool cancel = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool right = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
            if (cancel && _mode.kind == ModeKind.Idle && _drawerEnabled && _drawerOpen) SetHandDrawer(false);
            else if (cancel || (right && _mode.kind != ModeKind.Idle)) CancelSelection();
            else if (right && _fanHover >= 0 && _fanHover < _fan.Count)
            {
                HandCard hovered = _fan[_fanHover];
                foreach (KeyValuePair<int, HandCard> pair in _handSlots)
                    if (pair.Value == hovered)
                    {
                        CardInst card = _display.hand.Find(x => x.iid == pair.Key);
                        if (card != null) Overlays.ShowCardDetail(_app, CardView.InstToData(card));
                        break;
                    }
            }
            else if (right) InspectWorldEnemy(Mouse.current.position.ReadValue());
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) EndTurn();
        }

        private Vector2 DrawSourceInHand()
        {
            Transform pile = transform.Find("HUD/Piles/DrawPile");
            return pile ? (Vector2)_handLayer.InverseTransformPoint(pile.position) : new Vector2(-720f, -290f);
        }

        private void SyncHand()
        {
            if (_display == null) return;
            _fanHover = -1;
            var keep = new HashSet<int>();
            foreach (CardInst card in _display.hand) keep.Add(card.iid);
            var removed = new List<int>();
            foreach (KeyValuePair<int, HandCard> pair in _handSlots)
                if (!keep.Contains(pair.Key)) removed.Add(pair.Key);
            foreach (int iid in removed)
            {
                RectTransform card = TakeHandCard(iid);
                if (card) StartCoroutine(SpendCardRoutine(card));
            }
            _fan.Clear();
            int count = _display.hand.Count;
            float middle = (count - 1) * 0.5f;
            // 按叠放后的总宽度缩放，避免多张手牌同时缩小又过度重叠。
            float spacing = _drawerEnabled ? .72f : HandSpacing;
            float span = 1f + Mathf.Max(0, count - 1) * spacing;
            float maxScale = _drawerEnabled ? .90f : HandCardScaleMax;
            float maxWidth = _drawerEnabled ? 1080f : HandMaxWidth;
            _handScale = Mathf.Clamp(maxWidth / (CardView.CardW * span), .5f, maxScale);
            float width = CardView.CardW * _handScale;
            float height = CardView.CardH * _handScale;
            float angle = Mathf.Clamp(3.5f * count, 6f, _drawerEnabled ? 12f : 16f);
            for (int i = 0; i < count; i++)
            {
                CardInst data = _display.hand[i];
                float t = count > 1 ? (i - middle) / middle : 0f;
                HandCard fan;
                bool created = !_handSlots.TryGetValue(data.iid, out fan) || !fan;
                if (created)
                {
                    fan = Instantiate(_handSlotPrefab, _handLayer, false);
                    fan.name = "HandSlot_" + data.iid + "_" + data.name;
                    _handSlots[data.iid] = fan;
                    int iid = data.iid;
                    Ui.On(fan.gameObject, () => OnHandClick(iid));
                    Ui.On(fan.Card.gameObject, () => OnHandClick(iid));
                    ((RectTransform)fan.transform).anchoredPosition = DrawSourceInHand() + Vector2.up * i * 8f;
                }
                RectTransform slot = (RectTransform)fan.transform;
                slot.sizeDelta = new Vector2(width, height);
                CardPresenter presenter = fan.Card.GetComponent<CardPresenter>();
                presenter.Bind(CardView.InstToData(data));
                fan.BasePos = Vector2.zero;
                fan.BaseAngle = -t * angle;
                fan.BaseScale = _handScale;
                fan.Lift = HandLift * Mathf.Max(0.75f, _handScale / 0.72f);
                fan.HoverScale = _handScale * (_drawerEnabled ? 1.14f : HandGrow);
                fan.HoverAngle = fan.BaseAngle * HandTiltKeep;
                fan.Pinned = (_mode.kind == ModeKind.Placing || _mode.kind == ModeKind.Targeting) && _mode.iid == data.iid;
                fan.Hovered = false;
                fan.InteractionEnabled = CanInteract && HandVisible;
                presenter.Selection.SetActive(fan.Pinned);
                // 清除旧的灰度后再绑定，避免复用视图时缓存旧色覆盖选择态。
                Ui.SetGray(fan.Card.gameObject, _display.energy < data.cost);
                if (created) fan.Init();
                fan.TargetPosition = new Vector2((i - middle) * width * spacing,
                    (_drawerEnabled ? -382f : HandBaseY) - t * t * HandArcDrop);
                fan.SetOrder(i);
                _fan.Add(fan);
                _handCards[data.iid] = fan.Card;
            }
            ApplyFanLayers(-1);
        }

        private RectTransform TakeHandCard(int iid)
        {
            HandCard slot;
            if (!_handSlots.TryGetValue(iid, out slot) || !slot) return null;
            RectTransform card = slot.Card;
            slot.enabled = false;
            card.SetParent(_fxLayer, true);
            card.SetAsLastSibling();
            CanvasGroup group = card.GetComponent<CanvasGroup>();
            if (!group) group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; group.interactable = false;
            slot.gameObject.SetActive(false);
            Destroy(slot.gameObject);
            _fan.Remove(slot);
            _handSlots.Remove(iid);
            _handCards.Remove(iid);
            return card;
        }

        private IEnumerator SpendCardRoutine(RectTransform card)
        {
            Vector2 from = card.anchoredPosition;
            Vector3 scale = card.localScale;
            CanvasGroup group = card.GetComponent<CanvasGroup>();
            for (float elapsed = 0f; elapsed < 0.2f; elapsed += Time.deltaTime)
            {
                if (!card) yield break;
                float k = Mathf.Clamp01(elapsed / 0.2f);
                card.anchoredPosition = from + Vector2.up * 75f * k;
                card.localScale = scale * Mathf.Lerp(1f, 0.8f, k);
                group.alpha = 1f - k;
                yield return null;
            }
            if (card) Destroy(card.gameObject);
        }

        private IEnumerator DealUnitRoutine(Unit unit, RectTransform handCard)
        {
            Vector2 destination = CellPos((int)unit.side, unit.lane, unit.row);
            if (handCard)
            {
                Vector2 target = _fxLayer.InverseTransformPoint(_unitLayer.TransformPoint(destination));
                Vector2 start = handCard.anchoredPosition;
                Vector3 startScale = handCard.localScale;
                Quaternion rotation = handCard.localRotation;
                for (float elapsed = 0f; elapsed < _dealDuration; elapsed += Time.deltaTime)
                {
                    if (!handCard || !_shown) yield break;
                    float k = Mathf.Clamp01(elapsed / _dealDuration);
                    float smooth = 1f - Mathf.Pow(1f - k, 3f);
                    handCard.anchoredPosition = Vector2.Lerp(start, target, smooth) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 28f;
                    handCard.localScale = Vector3.Lerp(startScale, Vector3.one * 0.43f, smooth);
                    handCard.localRotation = Quaternion.Slerp(rotation, Quaternion.identity, smooth);
                    yield return null;
                }
                if (handCard) Destroy(handCard.gameObject);
            }
            if (!_shown) yield break;
            RebuildUnitView(unit);
            if (_worldStage)
            {
                WorldArrival(unit);
                Sound("land");
                yield break;
            }
            RectTransform view = GetView(unit.uid);
            if (view)
            {
                if (unit.side == Side.Enemy)
                {
                    Vector2 start = destination + Vector2.up * 90f;
                    for (float elapsed = 0; elapsed < 0.18f; elapsed += Time.deltaTime)
                    {
                        if (!view) yield break;
                        float k = Mathf.Clamp01(elapsed / 0.18f);
                        view.anchoredPosition = Vector2.Lerp(start, destination, 1f - Mathf.Pow(1f - k, 3f));
                        yield return null;
                    }
                    view.anchoredPosition = destination;
                }
                view.localScale = Vector3.one * 1.08f;
                StartCoroutine(ScaleTo(view, 1f, 0.09f));
                Sound("land");
                FlashAt(destination, C.gold);
            }
        }

        private void FlashAt(Vector2 position, Color color)
        {
            if (_worldStage) return;
            Image flash = Instantiate(_highlightPrefab, _fxLayer, false);
            flash.rectTransform.anchoredPosition = _fxLayer.InverseTransformPoint(_unitLayer.TransformPoint(position));
            flash.color = new Color(color.r, color.g, color.b, 0.18f);
            foreach (Image edge in flash.GetComponentsInChildren<Image>())
                if (edge != flash) edge.color = color;
            flash.raycastTarget = false;
            StartCoroutine(FlashRoutine(flash));
        }

        private IEnumerator FlashRoutine(Image flash)
        {
            CanvasGroup group = flash.GetComponent<CanvasGroup>();
            if (!group) group = flash.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            for (float elapsed = 0f; elapsed < 0.14f; elapsed += Time.deltaTime)
            {
                if (!flash) yield break;
                group.alpha = 1f - elapsed / 0.14f;
                yield return null;
            }
            if (flash) Destroy(flash.gameObject);
        }

        private void RejectHand(int iid, string reason)
        {
            HandCard card;
            if (_handSlots.TryGetValue(iid, out card) && card) card.Reject();
            Sound("denied");
            Ui.SetLabel(_hintLabel, reason);
        }

        private void RenderIntentCards(Intent intent)
        {
            foreach (Text line in _intentLines) line.gameObject.SetActive(false);
            foreach (Image icon in _intentIcons) icon.gameObject.SetActive(false);
            for (int i = 0; i < _intentCards.Length; i++)
            {
                IntentCardView preview = _intentCards[i];
                bool shown = i < intent.deploys.Count;
                preview.gameObject.SetActive(shown);
                if (!shown) continue;
                IntentDeploy deploy = intent.deploys[i];
                preview.Bind(deploy);
                Ui.On(preview.gameObject, () =>
                {
                    if (!CanInteract) return;
                    CardDef definition = DB.AnyDef(deploy.defId);
                    if (definition == null) return;
                    CardData data = CardView.FromDef(definition);
                    data.cost = -1;
                    data.text = "下回合增援；预定位置被占用时顺延至空格。\n" + data.text;
                    Overlays.ShowCardDetail(_app, data);
                });
            }
            // 收起未使用的增援行。标题与牌列锚定顶部，摘要跟随底边。
            var panel = (RectTransform)_intentSummary.transform.parent;
            if (panel.pivot.y == 1f)
            {
                int visible = Mathf.Min(intent.deploys.Count, _intentCards.Length);
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 134f + visible * 90f);
            }
            string summary = intent.deploys.Count == 0 ? "下回合暂无增援" : "下回合增援 " + intent.deploys.Count + " 张";
            if (intent.deploys.Count > _intentCards.Length) summary += "（另有 " + (intent.deploys.Count - _intentCards.Length) + " 张）";
            summary += "\n在场 " + intent.attackers + " 名敌人";
            if (intent.willFuse) summary += "\nBOSS 将融合随从";
            string objective = ObjectiveIntent();
            if (objective.Length > 0) summary += "\n" + objective;
            if (_battle.IsShrineTrial)
                summary = intent.attackers == 0 ? objective : "石像守卫将攻击中路\n" + objective;
            Ui.SetLabel(_intentSummary, summary);
        }
    }
}
