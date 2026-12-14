using System.Collections;
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static CardGame.UI.Battle25DStage;

namespace CardGame.UI
{
    public sealed partial class Battle25DPrototype : MonoBehaviour
    {
        [SerializeField] private Camera _stageCamera;
        [SerializeField] private Shader _stageShader;
        private Battle25DStage _stage;

        private Battle _battle;
        private bool _playing;
        private int _selectedCard = -1;
        private int _fusionSubject = -1;
        private Cell _hovered;
        private string _notice;
        private float _noticeUntil;

        private readonly Dictionary<int, PieceView> _pieces = new Dictionary<int, PieceView>();
        private readonly List<PieceView> _retired = new List<PieceView>();

        private sealed class PieceView
        {
            public Piece Visual;
            public RectTransform Label;
            public Text Stats;
            public Unit State;
        }

        private void Awake()
        {
            if (!_stageCamera || !_stageShader)
            {
                Debug.LogError("Battle25DPrototype needs a camera and its stage shader.", this);
                enabled = false;
                return;
            }

            var stageRoot = new GameObject("Battle stage");
            stageRoot.transform.SetParent(transform, false);
            _stage = stageRoot.AddComponent<Battle25DStage>();
            _stage.Open(_stageCamera, _stageShader, Ui.Spr(ArtIds.BgBattle)?.texture);
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.volume = .55f;
            BuildHud();
            Restart();
        }

        private void Restart()
        {
            if (_playing) return;

            ClearQueuedEffects();
            var run = Run.Create();
            run.deck.Clear();
            foreach (string id in new[] { "squirrel", "squirrel", "wolf", "turtle" })
                run.deck.Add(DB.MakeInst(id));

            _battle = new Battle(run, DB.Encounters["n1"]);
            _battle.TakeEvents();
            _notice = null;
            ClearSelection();
            ApplySnapshot(BattleSnapshot.Capture(_battle), true);
        }

        private void ClearSelection()
        {
            _selectedCard = -1;
            _fusionSubject = -1;
        }

        private void Update()
        {
            if (_battle == null) return;

            _stage.Frame();
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                Mouse.current?.rightButton.wasPressedThisFrame == true)
                ClearSelection();

            _hovered = null;
            Mouse mouse = Mouse.current;
            if (!_playing && mouse != null && !(EventSystem.current?.IsPointerOverGameObject() ?? false))
            {
                _hovered = _stage.Pick(mouse.position.ReadValue());
                if (_hovered != null && mouse.leftButton.wasPressedThisFrame)
                    SelectCell(_hovered);
            }

            UpdateInteraction();
        }

        private void SelectCard(int iid)
        {
            if (_playing || _battle.over != BattleResult.None) return;
            CardInst card = _battle.hand.Find(entry => entry.iid == iid);
            if (card == null || !_battle.CanPlayMinion(card))
            {
                Announce("能量不足");
                return;
            }
            _notice = null;
            _fusionSubject = -1;
            _selectedCard = _selectedCard == iid ? -1 : iid;
        }

        private void SelectCell(Cell cell)
        {
            if (_playing || _battle.over != BattleResult.None || cell.Side != Side.Player) return;
            Unit unit = _battle.UnitAt(cell.Side, cell.Lane, cell.Row);
            if (_selectedCard != -1)
            {
                if (unit == null && _battle.PlayMinion(_selectedCard, cell.Lane, cell.Row))
                    CommitAction();
                return;
            }

            if (unit == null)
            {
                ClearSelection();
                return;
            }

            if (_fusionSubject == unit.uid)
            {
                ClearSelection();
                return;
            }

            if (_fusionSubject != -1)
            {
                if (_battle.Fuse(_fusionSubject, unit.uid))
                    CommitAction();
                else
                    Announce(_battle.energy < _battle.FuseCost() ? "能量不足，无法融合" : "请选择相邻且可以融合的随从");
                return;
            }

            if (unit.CanBeMaterial)
            {
                _notice = null;
                _fusionSubject = unit.uid;
            }
        }

        private void EndTurn()
        {
            if (_playing || _battle.over != BattleResult.None) return;
            _battle.EndTurn();
            CommitAction();
        }

        private void CommitAction()
        {
            ClearSelection();
            _notice = null;
            StartCoroutine(PlayEvents(_battle.TakeEvents()));
        }

        private IEnumerator PlayEvents(List<Ev> events)
        {
            _playing = true;
            _endTurn.interactable = false;
            _restart.interactable = false;
            int impactLane = 1;
            foreach (Ev battleEvent in events)
            {
                BattleSnapshot state = battleEvent.State;
                switch (battleEvent.t)
                {
                    case "fuse":
                        PlaySound("Fuse");
                        if (_stage.TryPiece(battleEvent.I("aUid"), out Piece subject) &&
                            _stage.TryPiece(battleEvent.I("bUid"), out Piece material))
                            yield return _stage.AnimateFusion(subject, material);

                        ApplySnapshot(state, true);
                        if (_pieces.TryGetValue(battleEvent.I("uid"), out PieceView result))
                        {
                            Announce($"{result.State.name}   {result.State.atk} 攻 / {result.State.hp} 血");
                            yield return _stage.RevealFusion(result.Visual);
                        }
                        break;
                    case "strike":
                        impactLane = battleEvent.I("laneTo");
                        if (_pieces.TryGetValue(battleEvent.I("uid"), out PieceView attacker))
                        {
                            Vector3 target = HeroPoint(attacker.State.side.Other(), impactLane);
                            if (_stage.TryPiece(battleEvent.I("tUid"), out Piece defender))
                                target = defender.Cell.Center;
                            yield return _stage.StrikeUntilContact(attacker.Visual.Root, target);
                        }
                        break;
                    case "deploy":
                        ApplySnapshot(state, true);
                        if (_stage.TryPiece(battleEvent.I("uid"), out Piece arrival))
                        {
                            PlaySound("Land");
                            StartCoroutine(_stage.Burst(arrival.Cell.Center, Ice, 9, 0.35f));
                            yield return Settle(arrival.Root, 0.22f, 0.86f);
                        }
                        break;
                    case "unitDmg":
                    case "heroDmg":
                    case "shieldPop":
                        ShowHit(battleEvent, impactLane);
                        ApplySnapshot(state, false);
                        yield return new WaitForSeconds(0.19f);
                        break;
                    case "die":
                        ApplySnapshot(state, false);
                        break;
                }
            }
            _playing = false;
            ApplySnapshot(BattleSnapshot.Capture(_battle), true);
        }

        private void ApplySnapshot(BattleSnapshot state, bool updateHand)
        {
            _retired.Clear();
            foreach (PieceView piece in _pieces.Values)
                if (!state.units.Exists(unit => unit.uid == piece.State.uid && !unit.dead))
                    _retired.Add(piece);

            foreach (PieceView piece in _retired)
            {
                _pieces.Remove(piece.State.uid);
                _stage.Remove(piece.State.uid);
                piece.Label.gameObject.SetActive(false);
                Destroy(piece.Label.gameObject);
            }

            foreach (Unit unit in state.units)
            {
                if (unit.dead) continue;
                if (!_pieces.TryGetValue(unit.uid, out PieceView piece))
                {
                    piece = MakeView(unit);
                    _pieces.Add(unit.uid, piece);
                }
                piece.State = unit;
                piece.Stats.text = $"{unit.atk} 攻   {unit.hp} 血";
            }

            _playerHealth.text = $"我方心火  {state.playerHeroHp}";
            _enemyHealth.text = $"敌方心火  {state.enemyHeroHp}";
            _round.text = $"第 {state.round} 回合";
            _energy.text = $"{state.energy} / {state.energyCap}";
            _intent.text = state.intent.deploys.Count > 0
                ? $"敌方下回合增援  {state.intent.deploys.Count}"
                : $"敌方可行动  {state.intent.attackers}";
            _endTurn.interactable = !_playing && state.over == BattleResult.None;
            _restart.interactable = !_playing;
            if (updateHand) SyncHand(state.hand);
        }

        private static Vector3 HeroPoint(Side side, int lane)
        {
            return new Vector3((Mathf.Clamp(lane, 0, 2) - 1) * 2.32f, 0.35f, side == Side.Player ? -4.25f : 4.25f);
        }

        private void Announce(string message)
        {
            _notice = message;
            _noticeUntil = Time.unscaledTime + 2f;
        }

        private void UpdateInteraction()
        {
            Unit hoveredUnit = _hovered == null ? null : _battle.UnitAt(_hovered.Side, _hovered.Lane, _hovered.Row);
            bool canUseHovered = hoveredUnit != null && _fusionSubject != -1 && _battle.CanFuse(_fusionSubject, hoveredUnit.uid);
            foreach (Cell cell in _stage.Cells)
            {
                Unit unit = _battle.UnitAt(cell.Side, cell.Lane, cell.Row);
                bool open = !_playing && cell.Side == Side.Player && _selectedCard != -1 && unit == null;
                bool target = !_playing && unit != null && _fusionSubject != -1 && _battle.CanFuse(_fusionSubject, unit.uid);
                bool selected = !_playing && unit != null && unit.uid == _fusionSubject;
                bool hover = !_playing && cell == _hovered && cell.Side == Side.Player;
                Color? highlight = selected || (target && hover) || (open && hover) ? Gold :
                    target || open ? Ice : hover ? new Color32(174, 213, 226, 255) : (Color?)null;
                _stage.Highlight(cell, highlight);
            }

            foreach (KeyValuePair<int, Image> card in _handFrames)
                card.Value.color = card.Key == _selectedCard ? Gold : HandFrame;

            if (_playing) _hint.text = "战斗结算中";
            else if (_battle.over != BattleResult.None) _hint.text = _battle.over == BattleResult.Win ? "胜利 · 雪夜已守住" : "战败 · 可重新开始";
            else if (canUseHovered)
            {
                FusePreview preview = _battle.FusePreview(_fusionSubject, hoveredUnit.uid);
                _hint.text = $"{preview.name}   {preview.atk} 攻 / {preview.hp} 血   ·   消耗 {preview.cost} 能量";
            }
            else if (_notice != null && Time.unscaledTime < _noticeUntil) _hint.text = _notice;
            else if (_selectedCard != -1) _hint.text = "选择我方发亮的空格";
            else if (_fusionSubject != -1) _hint.text = "选择相邻随从作为融合素材";
            else _hint.text = "选择手牌再点空格 · 点击相邻两只随从可融合";
        }

        private void LateUpdate()
        {
            if (_battle == null) return;
            foreach (PieceView piece in _pieces.Values)
            {
                SetScreenPosition(piece.Label, StatPoint(piece.Visual.Cell, _stageCamera));
            }
        }
    }
}
