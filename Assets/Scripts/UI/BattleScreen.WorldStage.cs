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
    public partial class BattleScreen
    {
        [SerializeField] private Shader _stageShader;
        [SerializeField] private Battle25DLayout _stageLayout;

        internal Battle25DLayout StageLayout
        {
            get => _stageLayout;
            set => _stageLayout = value;
        }

        private Battle25DStage _worldStage;
        private Camera _worldCamera;
        private CameraPose _savedCamera;
        private Transform _legacyBoard;
        private Color _cancelColor;
        private RectTransform _hintSurface;
        private Vector2 _hintPosition, _hintSurfacePosition;
        private bool _hintSurfaceActive;

        private readonly struct CameraPose
        {
            private readonly Vector3 _position;
            private readonly Quaternion _rotation;
            private readonly float _size, _near, _far;
            private readonly bool _orthographic;
            private readonly CameraClearFlags _clear;
            private readonly Color _background;

            internal CameraPose(Camera camera)
            {
                _position = camera.transform.position;
                _rotation = camera.transform.rotation;
                _size = camera.orthographicSize;
                _near = camera.nearClipPlane;
                _far = camera.farClipPlane;
                _orthographic = camera.orthographic;
                _clear = camera.clearFlags;
                _background = camera.backgroundColor;
            }

            internal void Restore(Camera camera)
            {
                camera.transform.SetPositionAndRotation(_position, _rotation);
                camera.orthographicSize = _size;
                camera.nearClipPlane = _near;
                camera.farClipPlane = _far;
                camera.orthographic = _orthographic;
                camera.clearFlags = _clear;
                camera.backgroundColor = _background;
            }
        }

        private void OpenWorldStage()
        {
            _worldCamera = Camera.main;
            if (!_stageShader || !_worldCamera) return;

            _savedCamera = new CameraPose(_worldCamera);
            _worldStage = new GameObject("Battle units and effects").AddComponent<Battle25DStage>();
            if (_worldStage.gameObject.scene != gameObject.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(_worldStage.gameObject, gameObject.scene);
            Sprite chapterPanorama = ChapterTwo.Contains(_enc.id)
                ? Resources.Load<Sprite>(Ui.ArtDir + (_enc.bossBg ? "背景_战场_封灯船闸" : "背景_战场_封灯渡")) : null;
            Sprite backdrop = chapterPanorama ? chapterPanorama : _background.sprite;
            _worldStage.Open(_worldCamera, _stageShader, backdrop ? backdrop.texture : null,
                .68f, _enc.bossBg, _stageLayout);
            if (chapterPanorama && _stageLayout) _stageLayout.UsePanorama(chapterPanorama.texture);

            _legacyBoard = _cells[0].transform.parent;
            _legacyBoard.gameObject.SetActive(false);
            _background.enabled = false;
            _cancelColor = _cancelSurface.color;
            _cancelSurface.color = new Color(0, 0, 0, .001f);
            _hintPosition = _hintLabel.rectTransform.anchoredPosition;
            if (!_stageLayout || _stageLayout.Panorama)
                _hintLabel.rectTransform.anchoredPosition = new Vector2(0, -222);
            _hintSurface = transform.Find("SelectionHintSurface") as RectTransform;
            if (_hintSurface)
            {
                _hintSurfacePosition = _hintSurface.anchoredPosition;
                _hintSurfaceActive = _hintSurface.gameObject.activeSelf;
                _hintSurface.anchoredPosition = _hintLabel.rectTransform.anchoredPosition;
            }
            Canvas.ForceUpdateCanvases();
            FrameWorldStage();
        }

        private void CloseWorldStage()
        {
            if (!_worldStage) return;

            _worldStage.Close();
            _worldStage = null;
            if (_background) _background.enabled = true;
            if (_legacyBoard) _legacyBoard.gameObject.SetActive(true);
            if (_cancelSurface) _cancelSurface.color = _cancelColor;
            if (_hintLabel) _hintLabel.rectTransform.anchoredPosition = _hintPosition;
            if (_hintSurface)
            {
                _hintSurface.anchoredPosition = _hintSurfacePosition;
                _hintSurface.gameObject.SetActive(_hintSurfaceActive);
            }
            if (_worldCamera) _savedCamera.Restore(_worldCamera);
            _worldCamera = null;
        }

        private void OnDisable()
        {
            CloseWorldStage();
        }

        private void FrameWorldStage()
        {
            if (!_worldStage) return;

            if (!_canvas) _canvas = _unitLayer.GetComponentInParent<Canvas>();
            // Match the height of the 16:9 HUD area if the window is narrow.
            float fit = Mathf.Max(1, _worldCamera.pixelHeight / (1080f * _canvas.scaleFactor));
            _worldStage.Frame(_stageLayout && !_stageLayout.Panorama ? 1f : fit * 1.08f);
        }

        private void LateUpdate()
        {
            if (!_worldStage) return;

            FrameWorldStage();
            if (_display != null && (_battle.HoldingLamp || _battle.Lockkeeper))
                RefreshLampMarkers();
            foreach (var entry in _unitViews)
            {
                if (entry.Value && _worldStage.TryPiece(entry.Key, out Piece piece))
                    entry.Value.anchoredPosition = ProjectWorld(StatPoint(piece.Cell, _worldCamera));
            }
        }

        private Vector2 ProjectWorld(Vector3 position)
        {
            Vector2 screen = _worldCamera.WorldToScreenPoint(position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_unitLayer, screen, null, out Vector2 local);
            return local;
        }

        /// <summary>The original background button also receives pointer clicks on the world board.</summary>
        public void SelectBattleBackdrop()
        {
            if (!CanInteract) return;
            if (_worldStage && Mouse.current != null)
            {
                Cell cell = _worldStage.Pick(Mouse.current.position.ReadValue());
                if (cell != null)
                {
                    SelectCell((int)cell.Side, cell.Lane, cell.Row);
                    return;
                }
            }
            CancelSelection();
        }

        private void InspectWorldEnemy(Vector2 screenPosition)
        {
            EventSystem events = EventSystem.current;
            if (!_worldStage || !events) return;

            var pointer = new PointerEventData(events) { position = screenPosition };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            if (hits.Count == 0 || hits[0].gameObject != _cancelSurface.gameObject) return;

            Cell cell = _worldStage.Pick(screenPosition);
            if (cell != null && cell.Side == Side.Enemy)
                OnEnemyCellClick(cell.Lane, cell.Row);
        }

        private static void PrepareWorldUnitLabels(RectTransform view, UnitPresenter presenter)
        {
            presenter.ArtworkLeft.enabled = false;
            presenter.ArtworkRight.enabled = false;

            var plate = new GameObject("Unit status", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            plate.SetParent(view, false);
            plate.sizeDelta = new Vector2(128, 42);
            plate.anchoredPosition = new Vector2(0, -13);
            plate.GetComponent<Image>().color = new Color32(11, 18, 31, 242);

            Image attackIcon = presenter.Attack.transform.parent.GetComponent<Image>();
            Image healthIcon = presenter.Health.transform.parent.GetComponent<Image>();
            MoveUnitLabel(presenter.Name, plate, new Vector2(0, 10), new Vector2(124, 21), 15);
            MoveUnitLabel(presenter.Attack, plate, new Vector2(-32, -10), new Vector2(60, 22), 16);
            MoveUnitLabel(presenter.Health, plate, new Vector2(32, -10), new Vector2(60, 22), 16);
            if (attackIcon) attackIcon.enabled = false;
            if (healthIcon) healthIcon.enabled = false;

            if (presenter.Keywords.Length > 0 && presenter.Keywords[0].transform.parent is RectTransform keywords && keywords != view)
                keywords.anchoredPosition = new Vector2(0, -45);
            foreach (Graphic graphic in view.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
        }

        private static void MoveUnitLabel(Text label, RectTransform plate, Vector2 position, Vector2 size, int fontSize)
        {
            var rect = label.rectTransform;
            rect.SetParent(plate, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.fontSize = fontSize;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = fontSize;
        }

        private static void UpdateWorldUnitLabels(UnitPresenter presenter, Unit unit)
        {
            presenter.Attack.text = "攻 " + unit.atk;
            presenter.Health.text = "血 " + Mathf.Max(0, unit.hp);
        }

        private void WorldArrival(Unit unit)
        {
            if (!_worldStage.TryPiece(unit.uid, out Piece visual)) return;
            StartCoroutine(_worldStage.Burst(visual.Cell.Center, Ice, 9, .35f));
            StartCoroutine(Settle(visual.Root, .22f, .87f));
        }

        private bool WorldStrike(int source, Vector3 target)
        {
            if (!_worldStage || !_worldStage.TryPiece(source, out Piece attacker)) return false;

            StartCoroutine(_worldStage.StrikeUntilContact(attacker.Root, target,
                _attackImpactTime, Mathf.Max(.08f, _attackDuration - _attackImpactTime)));
            return true;
        }

        private Vector3 WorldTarget(int uid, int side, int lane)
        {
            if (_worldStage.TryPiece(uid, out Piece piece)) return piece.Cell.Center;
            return _worldStage.HeroTarget(side, Mathf.Clamp(lane, 0, 2));
        }

        private void WorldImpact(int uid, bool blocked)
        {
            if (!_worldStage || !_worldStage.TryPiece(uid, out Piece piece)) return;

            Color color = blocked ? Ice : Impact;
            StartCoroutine(_worldStage.FlashHit(piece, color));
            StartCoroutine(_worldStage.Burst(piece.Cell.Center, color, 8, .26f));
            if (!blocked) StartCoroutine(_worldStage.ImpactSlash(piece.Cell.Center));
        }

        private IEnumerator WorldFusion(Ev battleEvent)
        {
            Battle25DStage stage = _worldStage;
            int subjectId = battleEvent.I("aUid");
            int materialId = battleEvent.I("bUid");
            Sound("fuse");
            if (stage.TryPiece(subjectId, out Piece subject) && stage.TryPiece(materialId, out Piece material))
                yield return stage.AnimateFusion(subject, material);

            if (!_shown || !stage) yield break;
            RemoveWorldUnit(subjectId);
            RemoveWorldUnit(materialId);
            Unit result = FindUnit(battleEvent.I("uid"));
            if (result != null)
            {
                RebuildUnitView(result);
                Banner(result.name + " · " + result.atk + " 攻 / " + result.hp + " 血",
                    battleEvent.B("boss") ? C.red : C.gold);
                UpdateHud();
                if (stage.TryPiece(result.uid, out Piece visual))
                    yield return stage.RevealFusion(visual);
            }
        }

        private void RemoveWorldUnit(int uid)
        {
            _worldStage.Remove(uid);
            if (!_unitViews.TryGetValue(uid, out RectTransform view)) return;

            _unitViews.Remove(uid);
            if (view)
            {
                view.gameObject.SetActive(false);
                Destroy(view.gameObject);
            }
        }
    }
}
