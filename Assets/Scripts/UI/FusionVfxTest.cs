using System.Collections;
using CardGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static CardGame.UI.Battle25DStage;

namespace CardGame.UI
{
    public sealed class FusionVfxTest : MonoBehaviour
    {
        [SerializeField] private Camera _stageCamera;
        [SerializeField] private Shader _stageShader, _lightShader;
        [SerializeField] private bool _loop = true;
        [SerializeField, Range(.25f, 1f)] private float _speed = 1;
        private Battle25DStage _stage;
        private FusionEffect _effect;
        private Piece _source, _subject, _product;
        private AudioSource _sound;
        private AudioClip _fuse, _land;
        private bool _original, _paused, _finished, _swapped;
        private float _time, _wait, _savedScale;
        private RectTransform _canvas, _controls;
        private Text _mode, _rate, _toggle, _repeat, _status, _left, _right;
        private Slider _timeline;
        private static readonly Color Ink = new Color32(9, 18, 30, 244);
        private static readonly Color Steel = new Color32(36, 57, 76, 255);
        private static readonly Vector2 Center = new(.5f, .5f);

        // Fixed snapshot from the lamp battle, with the damaged turtle on the right.
        private readonly Unit _mouse = new() { uid = 1, name = "松鼠斥候", atk = 1, hp = 2, artIds = new[] { "随从_松鼠斥候" } };
        private readonly Unit _turtle = new() { uid = 2, lane = 1, name = "石甲龟", atk = 1, hp = 1, artIds = new[] { "随从_石甲龟" } };
        private readonly Unit _result = new() { uid = 3, lane = 1, name = "龟鼠", atk = 2, hp = 3, fused = true,
            artIds = new[] { "随从_石甲龟", "随从_松鼠斥候" } };

        private void Awake()
        {
            _savedScale = Time.timeScale;
            _stage = gameObject.AddComponent<Battle25DStage>();
            _stage.Open(_stageCamera, _stageShader, Ui.Spr(ArtIds.BgBattle)?.texture);
            _effect = new FusionEffect(_stage, _lightShader);
            _sound = gameObject.AddComponent<AudioSource>();
            _sound.volume = .45f;
            _fuse = Resources.Load<AudioClip>("Audio/Battle/Fuse");
            _land = Resources.Load<AudioClip>("Audio/Battle/Land");
            BuildHud();
            Replay();
            _wait = .65f;
        }

        private void OnDisable()
        {
            Time.timeScale = _savedScale;
        }

        private void Clock()
        {
            // Only the original coroutines need scaled time. The new effect supports seeking.
            Time.timeScale = _original ? (_paused ? 0 : _speed) : _savedScale;
            if (_paused) _sound.Pause(); else _sound.UnPause();
        }

        public void Replay()
        {
            StopAllCoroutines();
            _stage.ClearEffects();
            _stage.ClearUnits();
            _effect.Reset();
            _sound.Stop();
            _source = _stage.Put(_mouse);
            _subject = _stage.Put(_turtle);
            _product = _stage.Put(_result);
            _time = _wait = 0;
            _paused = _finished = _swapped = false;
            Clock();
            _product.Root.gameObject.SetActive(false);
            if (!_original) _effect.Sample(0, _source, _subject, _product);
            _timeline.interactable = !_original;
        }

        public void Compare()
        {
            _original = !_original;
            Replay();
        }

        public void Seek(float seconds)
        {
            if (_original) return;
            _paused = true;
            _sound.Stop();
            _wait = 0;
            _time = Mathf.Clamp(seconds, 0, FusionEffect.Duration);
            _finished = _time >= FusionEffect.Duration;
            _effect.Sample(_time, _source, _subject, _product);
        }

        private void Toggle()
        {
            if (_finished) { Replay(); return; }
            _paused = !_paused;
            Clock();
        }

        private void ChangeRate()
        {
            _speed = _speed > .5f ? .5f : _speed > .25f ? .25f : 1;
            Clock();
        }

        private IEnumerator Original()
        {
            yield return _stage.AnimateFusion(_subject, _source);
            _subject.Root.gameObject.SetActive(false);
            _source.Root.gameObject.SetActive(false);
            _product.Root.gameObject.SetActive(true);
            _swapped = true;
            yield return _stage.RevealFusion(_product);
            Finish();
        }

        private void Finish()
        {
            _time = FusionEffect.Duration;
            _finished = true;
            _wait = 1.25f;
        }

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.rKey.wasPressedThisFrame) Replay();
                if (keys.spaceKey.wasPressedThisFrame) Toggle();
                if (keys.tabKey.wasPressedThisFrame) Compare();
                if (keys.sKey.wasPressedThisFrame) ChangeRate();
                if (keys.hKey.wasPressedThisFrame) _controls.gameObject.SetActive(!_controls.gameObject.activeSelf);
                if (keys.leftArrowKey.wasPressedThisFrame) Seek(_time - 1f / 30);
                if (keys.rightArrowKey.wasPressedThisFrame) Seek(_time + 1f / 30);
            }
            if (_paused) return;
            if (_wait > 0) { _wait -= Time.unscaledDeltaTime; return; }
            if (_finished)
            {
                if (_loop) { Replay(); _wait = .55f; }
                return;
            }
            float previous = _time;
            if (previous == 0)
            {
                if (_fuse) _sound.PlayOneShot(_fuse);
                if (_original) StartCoroutine(Original());
            }
            _time = Mathf.Min(FusionEffect.Duration, previous + Time.unscaledDeltaTime * _speed);
            if (_original) return;
            _effect.Sample(_time, _source, _subject, _product);
            if (previous < FusionEffect.Land && _time >= FusionEffect.Land && _land) _sound.PlayOneShot(_land, .65f);
            if (_time >= FusionEffect.Duration) Finish();
        }

        private void LateUpdate()
        {
            float focus = _original ? 0 : Mathf.SmoothStep(0, 1, _time / .27f) *
                (1 - Mathf.SmoothStep(0, 1, (_time - .93f) / .31f));
            var cam = _stageCamera.transform;
            var midpoint = (_source.Cell.Center + _subject.Cell.Center) * .5f;
            cam.position = midpoint + cam.up * .54f - cam.forward * 16 + cam.right * (.22f * focus);
            _stageCamera.orthographicSize = Mathf.Max(1.94f, 2.63f / _stageCamera.aspect) * (1 - .064f * focus);
            bool fused = _original ? _swapped : _time >= FusionEffect.Swap;
            Place(_left, _source.Cell, _mouse, _original ? (fused ? 0 : 1) : 1 - Mathf.InverseLerp(.19f, .38f, _time));
            Place(_right, _subject.Cell, fused ? _result : _turtle, 1);
            _right.transform.localScale = Vector3.one * (1 + (!_original && fused ? .14f *
                Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.78f, 1.03f, _time)) : 0));
            _timeline.SetValueWithoutNotify(_time);
            _toggle.text = _finished ? "再播一次" : _paused ? "继续" : "暂停";
            _mode.text = _original ? "切换新版" : "切换原版";
            _rate.text = _speed.ToString("0.##") + " 倍速";
            _repeat.text = _loop ? "循环  开" : "循环  关";
            string phase = _original ? (fused ? "显形" : "传导") :
                _time < .18f ? "聚焦" : _time < .68f ? "吸收" : _time < .82f ? "合印" : "落定";
            _status.text = $"{(_original ? "原版" : "新版")}  ·  {phase}     {_time:0.00} / 1.24 s";
        }

        private void Place(Text plate, Cell cell, Unit unit, float alpha)
        {
            Vector3 point = cell.Center - _stageCamera.transform.up * .22f;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, _stageCamera.WorldToScreenPoint(point),
                null, out Vector2 pos);
            plate.rectTransform.anchoredPosition = pos;
            plate.text = $"{unit.name}  攻 {unit.atk}  <color=#FFAD92>血 {unit.hp}</color>";
            plate.GetComponent<CanvasGroup>().alpha = alpha;
        }

        private void BuildHud()
        {
            if (!EventSystem.current)
                new GameObject("Input", typeof(EventSystem), typeof(InputSystemUIInputModule)).transform.SetParent(transform);
            var hud = new GameObject("Fusion HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            hud.transform.SetParent(transform, false);
            hud.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .65f;
            _canvas = (RectTransform)hud.transform;
            _left = Label(_canvas, "", 0, 0, 260, 20, Ice);
            _right = Label(_canvas, "", 0, 0, 260, 20, Gold);
            foreach (var plate in new[] { _left, _right })
            {
                plate.gameObject.AddComponent<CanvasGroup>();
                plate.gameObject.AddComponent<Outline>().effectColor = Ink;
            }
            _controls = Rect(_canvas, "Controls", 0, 0, 0, 0);
            _controls.anchorMin = Vector2.zero;
            _controls.anchorMax = Vector2.one;
            var top = Panel(_controls, "Header", 0, -36, 628, 56, Ink);
            top.anchorMin = top.anchorMax = new Vector2(.5f, 1);
            Label(top, "随从融合  /  演出测试", -168, 0, 268, 21, Gold);
            _status = Label(top, "", 134, 0, 348, 19, Ice);
            var bar = Panel(_controls, "Playback", 0, 68, 790, 128, Ink);
            bar.anchorMin = bar.anchorMax = new Vector2(.5f, 0);
            Command(bar, "重播", -292, Replay);
            _toggle = Command(bar, "暂停", -146, Toggle);
            _mode = Command(bar, "切换原版", 0, Compare);
            _rate = Command(bar, "倍速", 146, ChangeRate);
            _repeat = Command(bar, "循环", 292, () => _loop = !_loop);
            Label(bar, "R 重播    空格 暂停    Tab 对照    S 倍速    左右键 新版逐帧    H 隐藏面板", 0, -43, 770, 16, Ice);
            var track = Panel(bar, "Timeline", 0, 47, 716, 24, Color.clear);
            track.GetComponent<Image>().raycastTarget = true;
            Panel(track, "Track", 0, 0, 716, 4, Steel);
            _timeline = track.gameObject.AddComponent<Slider>();
            _timeline.maxValue = FusionEffect.Duration;
            _timeline.fillRect = Panel(track, "Progress", 0, 0, 0, -19, Gold);
            _timeline.handleRect = Panel(track, "Playhead", 0, 0, 8, -8, Color.white);
            _timeline.navigation = new Navigation { mode = Navigation.Mode.None };
            _timeline.onValueChanged.AddListener(Seek);
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = Center;
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        private static RectTransform Panel(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var rect = Rect(parent, name, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static Text Label(Transform parent, string value, float x, float y, float width, int size, Color color)
        {
            var label = Rect(parent, "Label", x, y, width, 42).gameObject.AddComponent<Text>();
            label.font = Ui.Font;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }

        private static Text Command(Transform bar, string name, float x, System.Action action)
        {
            var rect = Panel(bar, name, x, 4, 132, 44, Steel);
            var button = Ui.On(rect.gameObject, action);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.transition = Selectable.Transition.ColorTint;
            return Label(rect, name, 0, 0, 132, 19, Gold);
        }
    }
}
