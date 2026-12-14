using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CardGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static CardGame.UI.Battle25DStage;

namespace CardGame.UI
{
    public sealed partial class Battle25DPrototype
    {
        private static readonly Color Ink = new Color32(10, 17, 30, 238);
        private static readonly Color TextLight = new Color32(226, 236, 243, 255);
        private static readonly Color HandFrame = new Color32(69, 107, 125, 255);

        private readonly Dictionary<int, Image> _handFrames = new Dictionary<int, Image>();
        private readonly List<int> _handOrder = new List<int>();
        private RectTransform _canvas, _piecesHud, _floatingHud, _hand;
        private Text _round, _energy, _playerHealth, _enemyHealth, _intent, _hint;
        private Button _endTurn, _restart;
        private AudioSource _audio;

        private PieceView MakeView(Unit unit)
        {
            Image plate = Panel(_piecesHud, "Unit stats", new Vector2(.5f, .5f), Vector2.zero, new Vector2(100, 30), Ink);
            Text stats = Label(plate.rectTransform, "", new Vector2(.5f, .5f), Vector2.zero, new Vector2(100, 28), 17,
                unit.fused ? Gold : unit.side == Side.Player ? TextLight : new Color32(255, 204, 202, 255));
            return new PieceView { Visual = _stage.Put(unit), Label = plate.rectTransform, Stats = stats, State = unit };
        }

        private void BuildHud()
        {
            var root = new GameObject("Battle HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            _canvas = (RectTransform)root.transform;
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1f;
            var input = new GameObject("Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            input.transform.SetParent(transform, false);

            _piecesHud = FullCanvas("Projected unit labels");
            _floatingHud = FullCanvas("Combat numbers");
            Image top = Panel(_canvas, "Header", new Vector2(.5f, 1), new Vector2(0, -37), new Vector2(314, 54), Ink);
            Panel(top.rectTransform, "Header rule", new Vector2(.5f, 0), Vector2.zero, new Vector2(168, 2), new Color32(131, 167, 182, 255));
            Label(top.rectTransform, "雪 夜 遗 迹", new Vector2(.5f, .5f), new Vector2(0, 10), new Vector2(296, 30), 25, TextLight);
            _round = Label(top.rectTransform, "", new Vector2(.5f, .5f), new Vector2(0, -13), new Vector2(210, 23), 14, Ice);
            _playerHealth = HudTag("Player health", new Vector2(0, 1), new Vector2(108, -32), Ice);
            _enemyHealth = HudTag("Enemy health", Vector2.one, new Vector2(-108, -32), new Color32(249, 180, 178, 255));
            _intent = Label(_canvas, "", Vector2.one, new Vector2(-109, -62), new Vector2(204, 24), 15, TextLight);
            _hint = Label(Panel(_canvas, "Battle hint", new Vector2(.5f, 0), new Vector2(0, 161), new Vector2(470, 30), Ink).rectTransform,
                "", new Vector2(.5f, .5f), Vector2.zero, new Vector2(452, 30), 16, TextLight);

            _hand = Rect(_canvas, "Hand", new Vector2(.5f, 0), new Vector2(0, 74), new Vector2(432, 126));
            Image energy = Panel(_canvas, "Energy", Vector2.zero, new Vector2(100, 78), new Vector2(132, 68), Ink);
            Label(energy.rectTransform, "能 量", new Vector2(.5f, .5f), new Vector2(0, 14), new Vector2(120, 22), 14, Ice);
            _energy = Label(energy.rectTransform, "", new Vector2(.5f, .5f), new Vector2(0, -11), new Vector2(120, 33), 27, TextLight);
            _endTurn = Command("结束回合", new Vector2(-108, 89), new Vector2(155, 43), new Color32(102, 79, 49, 255), Gold, EndTurn);
            _restart = Command("重新开始", new Vector2(-108, 44), new Vector2(155, 30), Ink, TextLight, Restart);
        }

        private RectTransform FullCanvas(string name)
        {
            RectTransform rect = Rect(_canvas, name, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            return rect;
        }

        private Text HudTag(string name, Vector2 anchor, Vector2 position, Color accent)
        {
            Image tag = Panel(_canvas, name, anchor, position, new Vector2(177, 36), Ink);
            Panel(tag.rectTransform, "Accent", new Vector2(0, .5f), new Vector2(2, 0), new Vector2(3, 23), accent);
            return Label(tag.rectTransform, "", new Vector2(.5f, .5f), Vector2.zero, new Vector2(168, 35), 19, accent);
        }

        private Button Command(string caption, Vector2 position, Vector2 size, Color fill, Color text, UnityEngine.Events.UnityAction action)
        {
            Image plate = Panel(_canvas, caption, Vector2.right, position, size, fill);
            Button button = AddButton(plate, action);
            Label(plate.rectTransform, caption, new Vector2(.5f, .5f), Vector2.zero, size, 17, text);
            return button;
        }

        private void SyncHand(List<CardInst> hand)
        {
            List<CardInst> ordered = hand.OrderBy(card => card.cost).ThenBy(card => card.iid).ToList();
            if (_handOrder.SequenceEqual(ordered.Select(card => card.iid))) return;

            foreach (Image frame in _handFrames.Values)
            {
                frame.gameObject.SetActive(false);
                Destroy(frame.gameObject);
            }
            _handFrames.Clear();
            _handOrder.Clear();

            for (int i = 0; i < ordered.Count; i++)
            {
                CardInst card = ordered[i];
                Vector2 position = new Vector2((i - (ordered.Count - 1) * .5f) * 103, 0);
                Image frame = Panel(_hand, card.name, new Vector2(.5f, .5f), position, new Vector2(96, 132), HandFrame);
                var cover = Panel(frame.rectTransform, "Card face", new Vector2(.5f, .5f), Vector2.zero, new Vector2(91, 127), Ink);
                var portrait = Panel(cover.rectTransform, "Card art", new Vector2(.5f, .5f), new Vector2(0, 14), new Vector2(87, 93), Color.white);
                portrait.sprite = Ui.Spr(card.artIds.FirstOrDefault());
                portrait.preserveAspect = true;
                Label(cover.rectTransform, card.name, new Vector2(.5f, .5f), new Vector2(0, -40), new Vector2(90, 21), 14, TextLight);
                Label(cover.rectTransform, $"{card.atk} 攻    {card.hp} 血", new Vector2(.5f, .5f), new Vector2(0, -55), new Vector2(90, 17), 12, Ice);
                Image cost = Panel(cover.rectTransform, "Cost", new Vector2(0, 1), new Vector2(15, -14), new Vector2(24, 23), Ink);
                Label(cost.rectTransform, card.cost.ToString(), new Vector2(.5f, .5f), Vector2.zero, new Vector2(24, 23), 15, Gold);
                AddButton(frame, () => SelectCard(card.iid));
                _handFrames.Add(card.iid, frame);
                _handOrder.Add(card.iid);
            }
        }

        private static RectTransform Rect(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Panel(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            Image image = Rect(parent, name, anchor, position, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Text Label(RectTransform parent, string value, Vector2 anchor, Vector2 position,
            Vector2 size, int fontSize, Color color)
        {
            Text label = Rect(parent, "Label", anchor, position, size).gameObject.AddComponent<Text>();
            label.font = Ui.Font;
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.text = value;
            label.raycastTarget = false;
            return label;
        }

        private static Button AddButton(Image target, UnityEngine.Events.UnityAction action)
        {
            var button = target.gameObject.AddComponent<Button>();
            target.raycastTarget = true;
            button.targetGraphic = target;
            button.onClick.AddListener(action);
            return button;
        }

        private void SetScreenPosition(RectTransform label, Vector3 point)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, _stageCamera.WorldToScreenPoint(point), null, out Vector2 position);
            label.anchoredPosition = position;
        }

        private void PlaySound(string name)
        {
            var clip = Resources.Load<AudioClip>("Audio/Battle/" + name);
            if (clip) _audio.PlayOneShot(clip);
        }

        private IEnumerator FloatingFeedback(Vector3 position, string caption, Color color)
        {
            Text number = Label(_floatingHud, caption, new Vector2(.5f, .5f), Vector2.zero, new Vector2(115, 38), 26, color);
            var outline = number.gameObject.AddComponent<Outline>();
            outline.effectColor = Ink;
            outline.effectDistance = new Vector2(2, -2);
            const float duration = .43f;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                float t = elapsed / duration;
                SetScreenPosition(number.rectTransform, position + Vector3.up * (1.22f + t * .62f));
                number.color = new Color(color.r, color.g, color.b, 1f - t * .8f);
                yield return null;
            }
            Destroy(number.gameObject);
        }
    }
}
