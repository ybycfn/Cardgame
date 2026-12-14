using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;
using static CardGame.UI.ChapterWorldUi;

namespace CardGame.UI
{
    public sealed partial class ChapterTwoManager
    {
        [Header("探索界面")]
        [SerializeField] private RectTransform _hud, _interactionPrompt, _worldStatusPanel, _worldControlsPanel;
        [SerializeField] private Text _quest, _questHint, _status, _notification, _nearbyLabel;
        [SerializeField] private Button _routeButton, _nearbyButton, _bagButton;

        [Header("渡口地图")]
        [SerializeField] private RectTransform _mapBody, _mapPlayer, _mapGoal, _mapCamp;
        [SerializeField] private RectTransform[] _mapPaths, _mapShortcut;

        [Header("背包与牌组")]
        [SerializeField] private RectTransform _bag, _bagCards;
        [SerializeField] private Text _bagStatus, _weaponStatus, _deckTitle;
        [SerializeField] private Button _lampButton, _hookButton, _closeBagButton;

        private void BindHud()
        {
            _routeButton.onClick.AddListener(GuideToMain);
            _nearbyButton.onClick.AddListener(Interact);
            _bagButton.onClick.AddListener(() => SetBag(true));
            _closeBagButton.onClick.AddListener(() => SetBag(false));
            _lampButton.onClick.AddListener(() => Equip(ChapterWeapon.FerryLamp));
            _hookButton.onClick.AddListener(() => Equip(ChapterWeapon.IronHook));

            LayoutPaths(_world.Walkways, _mapPaths);
            LayoutPaths(_world.ShortcutWalkways, _mapShortcut);
            _mapCamp.anchoredPosition = MapPoint(PointOf(_campSpawn));
            foreach (ChapterInteractionPoint point in _points)
            {
                RectTransform marker = point.DiscoveryMarker;
                if (!marker) continue;
                marker.anchoredPosition = MapPoint(PointOf(point.transform));
                marker.gameObject.SetActive(false);
            }
        }

        private void LayoutPaths(Transform[] walkways, RectTransform[] markers)
        {
            Rect bounds = _world.MapBounds;
            Vector2 factor = new Vector2(_mapBody.rect.width / bounds.width, _mapBody.rect.height / bounds.height);
            for (int i = 0; i < Mathf.Min(walkways.Length, markers.Length); i++)
            {
                if (!walkways[i] || !markers[i]) continue;
                Rect area = _world.BoundsOf(walkways[i]);
                markers[i].anchoredPosition = MapPoint(area.center);
                markers[i].sizeDelta = Vector2.Scale(area.size, factor);
            }
        }

        private Vector2 MapPoint(Vector2 world)
        {
            Rect bounds = _world.MapBounds;
            Vector2 normalized = (world - bounds.min) / bounds.size;
            return Vector2.Scale(normalized - Vector2.one * .5f, _mapBody.rect.size);
        }

        private void RevealShortcutOnMap()
        {
            foreach (RectTransform path in _mapShortcut) path.gameObject.SetActive(true);
        }

        private void UpdateWorldHud(ChapterInteractionPoint action)
        {
            _quest.text = Complete ? "主线完成 · 抵达南岸" :
                "主线  " + (_battleIndex + 1) + "/" + _mainRoute.Length + "   " + Goal.Label;
            _questHint.text = Complete ? "渡客已经过河。你仍可探索未走过的岔路。" : Goal.Advice;
            _status.text = "心火 " + Run.heroHp + "/" + Run.heroMax + "    ·    装备 " + WeaponName(_weapon);
            _notification.text = _notice;
            _routeButton.interactable = !Complete;
            UpdateInteractionPrompt(action);
            _mapPlayer.anchoredPosition = MapPoint(_player.Position);
            _mapGoal.gameObject.SetActive(!Complete);
            if (!Complete) _mapGoal.anchoredPosition = MapPoint(PointOf(Goal.transform));
            foreach (ChapterInteractionPoint point in _discovered) point.DiscoveryMarker.gameObject.SetActive(true);
        }

        private void UpdateInteractionPrompt(ChapterInteractionPoint action)
        {
            _interactionPrompt.gameObject.SetActive(action);
            if (!action) return;

            Vector3 screen = _world.ScreenPoint(action.PromptPosition);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_hud, screen, null, out Vector2 position);
            Rect area = _hud.rect;
            Vector2 padding = _interactionPrompt.sizeDelta * .5f + Vector2.one * 12f;
            _interactionPrompt.anchoredPosition = new Vector2(
                Mathf.Clamp(position.x, area.xMin + padding.x, area.xMax - padding.x),
                Mathf.Clamp(position.y, area.yMin + padding.y, area.yMax - padding.y));
            _nearbyLabel.text = "E   " + ActionLabel(action);
        }

        private void SetBag(bool open)
        {
            if (open && DialogueOpen) return;
            _bag.gameObject.SetActive(open);
            if (!open) return;
            _player.Stop();
            _interactionPrompt.gameObject.SetActive(false);
            RefreshBag();
        }

        private void Equip(ChapterWeapon weapon)
        {
            if ((weapon == ChapterWeapon.FerryLamp && _shrineTaken) || (weapon == ChapterWeapon.IronHook && _cacheTaken))
                _weapon = weapon;
            RefreshBag();
        }

        private void RefreshBag()
        {
            _weaponStatus.text = "当前装备  " + WeaponName(_weapon);
            _bagStatus.text = _hasKey ? "渡船钥匙 · " + (_shortcutOpened ? "捷径已开启" : "可开启东北栈桥") : "尚未找到渡船钥匙";
            _lampButton.interactable = _shrineTaken && _weapon != ChapterWeapon.FerryLamp;
            _hookButton.interactable = _cacheTaken && _weapon != ChapterWeapon.IronHook;
            Ui.Clear(_bagCards);
            _deckTitle.text = "牌组  " + Run.deck.Count + " 张";
            DrawCards(Run.deck, -145, true);
            DrawCards(_reserve, 147, false);
        }

        private void DrawCards(List<CardInst> cards, float x, bool inDeck)
        {
            int minionCount = Run.deck.FindAll(c => c.IsMinion).Count;
            for (int index = 0; index < cards.Count; index++)
            {
                CardInst card = cards[index];
                string suffix = card.IsMinion ? "   " + card.atk + "/" + card.hp : "";
                var button = Button(_bagCards, card.cost + "  " + card.name + suffix, new Vector2(x, 192 - index * 31),
                    new Vector2(241, 28), () => MoveCard(card, inDeck));
                button.interactable = !inDeck || (Run.deck.Count > 8 && (!card.IsMinion || minionCount > 1));
            }
        }

        private void MoveCard(CardInst card, bool inDeck)
        {
            if (inDeck)
            {
                if (Run.deck.Count <= 8 || (card.IsMinion && Run.deck.FindAll(c => c.IsMinion).Count <= 1)) return;
                if (Run.deck.Remove(card)) _reserve.Add(card);
            }
            else if (Run.deck.Count < Rules.DeckMax && _reserve.Remove(card)) Run.deck.Add(card);
            RefreshBag();
        }

        private static string WeaponName(ChapterWeapon weapon) => weapon switch
        {
            ChapterWeapon.FerryLamp => "引渡灯",
            ChapterWeapon.IronHook => "断潮钩",
            _ => "空武器槽"
        };
    }
}
