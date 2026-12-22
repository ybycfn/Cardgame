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
        [SerializeField] private Shader _fusionLightShader;
        [SerializeField] private Battle25DLayout _stageLayout;

        internal Battle25DLayout StageLayout
        {
            get => _stageLayout;
            set => _stageLayout = value;
        }

        private Battle25DStage _worldStage;
        private FusionEffect _fusionEffect;
        private float _fusionZoom;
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
            if (_fusionLightShader && _fusionLightShader.isSupported)
                _fusionEffect = new FusionEffect(_worldStage, _fusionLightShader);

            _legacyBoard = _cells[0].transform.parent;
            _legacyBoard.gameObject.SetActive(false);
            _background.enabled = false;
            _cancelColor = _cancelSurface.color;
            _cancelSurface.color = new Color(0, 0, 0, .001f);
            _hintPosition = _hintLabel.rectTransform.anchoredPosition;
            if (!_stageLayout || _stageLayout.Panorama)
                _hintLabel.rectTransform.anchoredPosition = new Vector2(0, _worldStage.Paired ? -286 : -236);
            _hintSurface = transform.Find("SelectionHintSurface") as RectTransform;
            if (_hintSurface)
            {
                _hintSurfacePosition = _hintSurface.anchoredPosition;
                _hintSurfaceActive = _hintSurface.gameObject.activeSelf;
                _hintSurface.anchoredPosition = _hintLabel.rectTransform.anchoredPosition;
            }
            Canvas.ForceUpdateCanvases();
            FrameWorldStage();
            if (_worldStage.LargeCards) BuildLaneGuides();
        }

        private void CloseWorldStage()
        {
            if (!_worldStage) return;

            _fusionEffect?.Reset();
            _fusionEffect = null;
            _fusionZoom = 0;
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
            float drawerScale = _worldStage.Grid ? Mathf.Lerp(1f, 1.43f, _drawerProgress) : 1f;
            if (_worldStage.Grid && _fusionZoom <= .001f)
                _worldCamera.transform.position = _stageLayout.CameraPose.position - _worldCamera.transform.up * (2.17f * _drawerProgress * fit);
            _worldStage.Frame((_stageLayout && !_stageLayout.Panorama ? 1f : fit * 1.08f) * drawerScale);
            _worldCamera.orthographicSize *= 1 - _fusionZoom;
        }

        private void LateUpdate()
        {
            if (!_worldStage) return;

            FrameWorldStage();
            if (_worldStage.Grid && _hintSurface)
            {
                float y = Mathf.Lerp(-510f, -194f, _drawerProgress);
                _hintLabel.rectTransform.anchoredPosition = _hintSurface.anchoredPosition = new Vector2(0, y);
            }
            if (_worldStage.LargeCards) RefreshLaneGuides();
            if (_display != null && (_battle.HoldingLamp || _battle.Lockkeeper))
                RefreshLampMarkers();
            foreach (var entry in _unitViews)
            {
                if (entry.Value && _worldStage.TryPiece(entry.Key, out Piece piece))
                {
                    // 数值随卡面一起突进、缩放和融合，避免停留在原格。
                    Transform face = piece.Portrait;
                    entry.Value.anchoredPosition = ProjectWorld(face.position);
                    float width = Vector2.Distance(entry.Value.anchoredPosition,
                        ProjectWorld(face.TransformPoint(CardWidth, 0, 0)));
                    entry.Value.localScale = Vector3.one * (width / 104f);
                }
            }
        }

        private readonly Text[,,] _slotLabels = new Text[2, 3, 2];
        private readonly RectTransform[] _laneTitles = new RectTransform[3];

        private Text Guide(string caption, int size, Color tint)
        {
            var label = Instantiate(_roundLabel, _unitLayer, false);
            label.name = caption;
            label.text = caption;
            label.fontSize = size;
            label.resizeTextForBestFit = false;
            label.fontStyle = FontStyle.Normal;
            label.color = tint;
            label.raycastTarget = false;
            label.rectTransform.sizeDelta = new Vector2(120, 38);
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(5, 10, 26, 207);
            outline.effectDistance = new Vector2(1, -1);
            return label;
        }

        private void BuildLaneGuides()
        {
            string[] titles = { "左  路", "中  路", "右  路" };
            for (int lane = 0; lane < 3; lane++)
            {
                RectTransform bar = Ui.Decoration(_unitLayer, "UI_顶部底", 0, 0, _worldStage.Grid ? 252 : 438, 40).rectTransform;
                _laneTitles[lane] = bar;
                Text title = Guide(titles[lane], 23, new Color32(255, 235, 193, 255));
                title.transform.SetParent(bar, false);
                title.rectTransform.anchoredPosition = Vector2.zero;
                Ui.Decoration(title.transform, "UI_装饰条-右", _worldStage.Grid ? 87 : 136, 0, _worldStage.Grid ? 84 : 178, 21);
                Ui.Decoration(title.transform, "UI_装饰条-右", _worldStage.Grid ? -87 : -136, 0, _worldStage.Grid ? 84 : 178, 21).rectTransform.localScale = new Vector3(-1, 1, 1);
                for (int side = 0; side < 2; side++)
                for (int row = 0; row < 2; row++)
                {
                    Color tint = side == 0 ? new Color32(185, 222, 255, 209) : new Color32(255, 210, 196, 209);
                    _slotLabels[side, lane, row] = Guide(row == 0 ? "前  排" : "后  排", 21, tint);
                }
            }
            RefreshLaneGuides();
        }

        private void RefreshLaneGuides()
        {
            for (int lane = 0; lane < 3; lane++)
            {
                RectTransform title = _laneTitles[lane];
                if (title.gameObject.activeSelf == _anim) title.gameObject.SetActive(!_anim);
                Vector3 center = Vector3.zero;
                for (int side = 0; side < 2; side++)
                for (int row = 0; row < 2; row++)
                {
                    Cell cell = _worldStage.At(side, lane, row);
                    center += cell.Center;
                    Text slot = _slotLabels[side, lane, row];
                    slot.enabled = !_anim && cell.Occupants == 0;
                    if (slot.enabled) slot.rectTransform.anchoredPosition = ProjectWorld(cell.Center);
                }
                if (!_anim)
                {
                    title.anchoredPosition = ProjectWorld(center * .25f);
                    if (_worldStage.Grid) title.localScale = Vector3.one * Mathf.Lerp(1f, .70f, _drawerProgress);
                }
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

        private void PrepareWorldUnitLabels(RectTransform view, UnitPresenter presenter)
        {
            // 立绘与边框由场景模型渲染，保留预制体上的属性、名字和词条。
            presenter.RightHalf.transform.parent.gameObject.SetActive(false);
            if (_worldStage.LargeCards)
            {
                // 立绘放大后给数字和词条留固定边距，避免挡住角色。
                foreach (Text stat in new[] { presenter.Attack, presenter.Health })
                {
                    var icon = (RectTransform)stat.transform.parent;
                    icon.localScale = Vector3.one * .70f;
                    icon.anchoredPosition = new Vector2(stat == presenter.Attack ? -36 : 36, -35);
                }
                var plate = (RectTransform)presenter.Name.transform.parent;
                plate.sizeDelta = new Vector2(135, 20);
                plate.anchoredPosition = new Vector2(0, -61);
                plate.localScale = Vector3.one * .75f;
                presenter.Name.rectTransform.sizeDelta = new Vector2(132, 20);
                presenter.Name.resizeTextMaxSize = 16;
                for (int i = 0; i < presenter.Keywords.Length; ++i)
                {
                    RectTransform badge = presenter.Keywords[i].rectTransform;
                    badge.localScale = Vector3.one * .62f;
                    badge.anchoredPosition = new Vector2(-34 + 26 * (i / 5), 36 - 13 * (i % 5));
                }
            }
            foreach (Graphic graphic in view.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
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
            Vector3 impact = _worldStage.LargeCards ? piece.Portrait.position - _worldCamera.transform.forward * .14f : piece.Cell.Center;
            StartCoroutine(_worldStage.Burst(impact, color, 8, .26f));
            if (!blocked) StartCoroutine(_worldStage.ImpactSlash(impact));
        }

        private IEnumerator WorldFusion(Ev battleEvent)
        {
            Battle25DStage stage = _worldStage;
            int subjectId = battleEvent.I("aUid");
            int materialId = battleEvent.I("bUid");
            Unit result = FindUnit(battleEvent.I("uid"));
            Sound("fuse");
            if (stage.TryPiece(subjectId, out Piece subject) && stage.TryPiece(materialId, out Piece material))
            {
                if (_fusionEffect != null && result != null)
                {
                    yield return PlayFusionEffect(subject, material, result, battleEvent.B("boss"), subjectId, materialId);
                    yield break;
                }
                yield return stage.AnimateFusion(subject, material);
            }

            if (!_shown || !stage) yield break;
            RemoveWorldUnit(subjectId);
            RemoveWorldUnit(materialId);
            if (result != null)
            {
                ShowFusionResult(result, battleEvent.B("boss"));
                if (stage.TryPiece(result.uid, out Piece visual))
                    yield return stage.RevealFusion(visual);
            }
        }

        private void ShowFusionResult(Unit result, bool boss)
        {
            RebuildUnitView(result);
            if (!boss)
                SetInfo(result.name, new[] { $"攻{result.atk} 血{result.hp}/{result.maxHp}", CardView.KwLines(result.kws) });
            // Keep the central lane clear during the reveal. The hand hint is hidden during playback.
            Floatie($"{result.name} · {result.atk} 攻 / {result.hp} 血", boss ? C.red : C.gold, 0, -249, 28);
            UpdateHud();
        }

        private static CanvasGroup LabelFade(RectTransform label)
        {
            if (!label) return null;
            return label.TryGetComponent<CanvasGroup>(out var group) ? group : label.gameObject.AddComponent<CanvasGroup>();
        }

        private IEnumerator PlayFusionEffect(Piece subject, Piece material, Unit result, bool boss,
            int subjectId, int materialId)
        {
            Battle25DStage stage = _worldStage;
            Transform camera = _worldCamera.transform;
            Vector3 home = camera.position;
            Vector3 offset = Vector3.ProjectOnPlane(subject.Portrait.position - home, camera.forward);
            Piece product = stage.Put(result);
            RectTransform oldLabel = GetView(subjectId), sourceLabel = GetView(materialId);
            CanvasGroup fade = LabelFade(sourceLabel);
            // Status plates render above the world. Fade only those crossing the raised portrait.
            var overlaps = new List<(CanvasGroup group, float alpha)>();
            Vector3 peak = subject.Portrait.position + camera.up * .33f;
            foreach (var entry in _unitViews)
            {
                if (entry.Key == materialId || entry.Key == subjectId || !entry.Value ||
                    !stage.TryPiece(entry.Key, out Piece other)) continue;
                Vector3 delta = other.Portrait.position - peak;
                if (!stage.LargeCards && (Mathf.Abs(Vector3.Dot(delta, camera.right)) > 1.2f ||
                    Mathf.Abs(Vector3.Dot(delta, camera.up)) > 1f)) continue;
                CanvasGroup group = LabelFade(entry.Value);
                overlaps.Add((group, group.alpha));
            }
            bool swapped = false, landed = false;
            float t = 0;
            while (_shown && stage && stage == _worldStage)
            {
                // Hold one frame at peak brightness even if a slow frame crosses the swap.
                if (!swapped && t >= FusionEffect.Swap)
                {
                    t = FusionEffect.Swap;
                    swapped = true;
                    if (oldLabel) oldLabel.gameObject.SetActive(false);
                    ShowFusionResult(result, boss);
                }
                if (!landed && t >= FusionEffect.Land)
                {
                    Sound("land");
                    landed = true;
                }

                _fusionEffect.Sample(t, material, subject, product);
                float focus = Mathf.SmoothStep(0, 1, t / .27f) *
                    (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.93f, FusionEffect.Duration, t)));
                _fusionZoom = (stage.LargeCards ? .12f : .085f) * focus;
                camera.position = home + offset * _fusionZoom;
                if (fade) fade.alpha = 1 - Mathf.InverseLerp(.19f, .38f, t);
                foreach (var (group, alpha) in overlaps)
                    if (group) group.alpha = alpha * (1 - focus);
                if (t >= FusionEffect.Duration) break;
                yield return null;
                t = Mathf.Min(t + Time.deltaTime, FusionEffect.Duration);
            }
            if (!stage || stage != _worldStage) yield break;
            RemoveWorldUnit(subjectId);
            RemoveWorldUnit(materialId);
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
