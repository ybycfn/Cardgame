using System;
using CardGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CardGame.UI
{
    [DisallowMultipleComponent]
    public sealed class MidtermDemoController : MonoBehaviour, IApp
    {
        [Serializable]
        private sealed class DemoConfig
        {
            public string companionCard, companionName;
            public string[] drawOrder;
            public Wave[] waves;
        }

        private enum Phase { Exploration, Companion, Battle, Result }

        [Header("路线与战斗")]
        [SerializeField] private TextAsset _configAsset;
        [SerializeField] private ChapterWorldView _world;
        [SerializeField] private ChapterPlayer _player;
        [SerializeField] private Transform _spawn;
        [SerializeField] private bool _useAuthoredExplorationBounds;
        [SerializeField] private ChapterInteractionPoint _companionPoint, _lampPoint;
        [SerializeField] private GameObject _battleStage, _litLantern;
        [SerializeField] private BattleScreen _battleScreen;
        [SerializeField] private OverlayController _overlays;

        [Header("探索 HUD")]
        [SerializeField] private GameObject _hud;
        [SerializeField] private Text _objective, _feedback, _interactLabel;
        [SerializeField] private Button _interact, _restart;
        [SerializeField] private Image _interactKeyIcon;

        [Header("可独立替换的演示素材")]
        [SerializeField] private Sprite _companionPortrait, _panelSkin;
        [SerializeField] private Image _panel;
        [SerializeField] private Texture2D _explorerTexture;
        [SerializeField] private Renderer _explorerRenderer;

        private const float UseDistance = 1.65f;
        private DemoConfig _config;
        private ChapterTwo _chapter;
        private EncounterDef _encounter;
        private Phase _phase;
        private Rect _movementBounds;
        private int _companionIid;
        private string _companionArt;
        private bool _briefed, _lit;
        private string _attemptSnapshot, _notice;

        public Run Run { get; private set; }
        public RectTransform LayerPopup => (RectTransform)_overlays.transform;
        public OverlayController Overlays => _overlays;
        public MonoBehaviour Host => this;

        private void Start()
        {
            _config = _configAsset ? JsonUtility.FromJson<DemoConfig>(_configAsset.text) : null;
            if (_config == null || _config.drawOrder == null || string.IsNullOrWhiteSpace(_config.companionName) ||
                _config.drawOrder.Length < Rules.OpeningDraw || _config.drawOrder.Length > Rules.DeckMax ||
                Array.Exists(_config.drawOrder, id => string.IsNullOrEmpty(id) || !DB.Cards.ContainsKey(id)) ||
                Array.IndexOf(_config.drawOrder, _config.companionCard) < 0 ||
                DB.Cards[_config.companionCard].type != CardType.Minion ||
                DB.Cards[_config.companionCard].cost > Battle.EnergyCapOf(1) ||
                (_config.waves != null && Array.Exists(_config.waves, InvalidWave)))
            {
                Debug.LogError("中期演示牌组、伙伴或敌方波次配置无效。", this);
                enabled = false;
                return;
            }

            _chapter = ChapterTwo.Current;
            _encounter = JsonUtility.FromJson<EncounterDef>(JsonUtility.ToJson(ChapterTwo.EncounterBy(ChapterTwo.Lamp)));
            if (_config.waves != null) _encounter.waves = _config.waves;
            _companionArt = DB.Cards[_config.companionCard].art;
            Ui.ArtOverride = ResolveArtOverride;
            if (_panelSkin)
            {
                _panel.sprite = _panelSkin;
                _panel.type = Image.Type.Sliced;
            }
            if (_explorerTexture)
            {
                var properties = new MaterialPropertyBlock();
                _explorerRenderer.GetPropertyBlock(properties);
                properties.SetTexture("_BaseMap", _explorerTexture);
                properties.SetTexture("_MainTex", _explorerTexture);
                _explorerRenderer.SetPropertyBlock(properties);
            }

            _player.Initialize(_world);
            Vector2 lamp = At(_lampPoint.transform);
            _movementBounds = _useAuthoredExplorationBounds
                ? _world.MapBounds
                : Rect.MinMaxRect(lamp.x - 5f, lamp.y - 9f, lamp.x + 5f, lamp.y + 5f);
            _interact.onClick.AddListener(Interact);
            _restart.onClick.AddListener(Restart);
            Restart();
        }

        private void OnEnable()
        {
            if (Run != null) Ui.ArtOverride = ResolveArtOverride;
        }

        private void OnDisable()
        {
            if (Ui.ArtOverride == ResolveArtOverride) Ui.ArtOverride = null;
        }

        private Sprite ResolveArtOverride(string id) => id == _companionArt ? _companionPortrait : null;
        private static bool InvalidWave(Wave wave) =>
            wave == null || wave.turn < 0 || wave.units == null ||
            Array.Exists(wave.units, unit => unit == null || string.IsNullOrEmpty(unit.defId) ||
                !DB.Enemies.ContainsKey(unit.defId) || unit.lane < 0 || unit.lane > 2 || unit.row < 0 || unit.row > 1);

        private Vector2 At(Transform location) => _world.ToMap(location.position);
        private ChapterInteractionPoint Goal => _briefed ? _lampPoint : _companionPoint;

        internal void Restart()
        {
            Run = new Run { heroHp = Rules.HeroMaxHp, heroMax = Rules.HeroMaxHp, inChapterTwo = true };
            Run.cleared.Clear();
            Run.MoveTo(ChapterTwo.Entry);
            foreach (string id in _config.drawOrder) Run.deck.Add(DB.MakeInst(id));
            CardInst companion = Run.deck.Find(card => card.defId == _config.companionCard);
            companion.name = _config.companionName;
            _companionIid = companion.iid;
            _briefed = _lit = false;
            _attemptSnapshot = null;
            _player.Place(At(_spawn));
            ShowWorld("沿着标记前行，先查看伙伴兽牌。");
        }

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            if (_phase == Phase.Companion || _phase == Phase.Result)
            {
                if (keys != null && (keys.enterKey.wasPressedThisFrame || keys.eKey.wasPressedThisFrame))
                    _overlays.Result.Actions[0].onClick.Invoke();
                return;
            }
            if (_phase != Phase.Exploration) return;

            Vector2 direction = Vector2.zero;
            bool sprint = false;
            if (keys != null)
            {
                if (keys.eKey.wasPressedThisFrame && CanInteract())
                {
                    Interact();
                    return;
                }
                direction.x = (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0) -
                    (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0);
                direction.y = (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0) -
                    (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0);
                sprint = keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed;
            }
            float step = Mathf.Min(Time.deltaTime, .05f);
            Vector2 motion = _player.Move(Vector2.ClampMagnitude(direction, 1f), sprint, step, _movementBounds);
            PresentWorld(motion, step, false);
        }

        private bool CanInteract() => !_lit && (_player.Position - At(Goal.transform)).sqrMagnitude <= UseDistance * UseDistance;

        private void ShowWorld(string notice)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            _overlays.CloseAll();
            _battleScreen.Hide();
            _battleStage.SetActive(false);
            _world.gameObject.SetActive(true);
            _litLantern.SetActive(_lit);
            _world.ShowGoal(_lit ? null : Goal);
            _hud.SetActive(true);
            _phase = Phase.Exploration;
            _notice = notice;
            _player.Stop();
            PresentWorld(Vector2.zero, 0f, true);
        }

        private void PresentWorld(Vector2 motion, float step, bool snap)
        {
            _player.Animate(motion, step);
            _world.Follow(_player.Position, motion, step, snap);
            _objective.text = _lit ? "备用灯已经点亮" : _briefed ? "前往旧灯台" : "查看伙伴兽牌";
            _feedback.text = _notice;
            _interact.gameObject.SetActive(CanInteract());
            string actionLabel = _briefed ? "开始守灯" : "查看伙伴";
            _interactLabel.text = _interactKeyIcon ? actionLabel : "E  ·  " + actionLabel;
        }

        private void Interact()
        {
            if (_phase != Phase.Exploration || !CanInteract()) return;
            _player.Stop();
            if (_briefed)
            {
                _attemptSnapshot = JsonUtility.ToJson(Run);
                Run.MoveTo(ChapterTwo.Lamp);
                _phase = Phase.Battle;
                _hud.SetActive(false);
                _world.gameObject.SetActive(false);
                _battleStage.SetActive(true);
                _battleScreen.Show(this, ChapterTwo.Lamp, encounter: _encounter, featuredCompanionIid: _companionIid,
                    useDeckOrder: true, includeChapterFollowUp: false);
                return;
            }

            _phase = Phase.Companion;
            ShowPopup(_config.companionName,
                "你的伙伴。部署这张牌后，它可以在前排抵挡敌袭。",
                $"守灯 {_chapter.holdRounds} 回合。敌袭后中前排仍有我方随从，记 1 次。累计 {_chapter.holdRequired} 次点亮备用灯。",
                "继续前往旧灯台", () =>
                {
                    _briefed = true;
                    ShowWorld("靠近前方灯台，按 E 开始守灯。");
                });
        }

        public void OnBattleEnd(bool win, string nodeId)
        {
            if (_phase != Phase.Battle || _attemptSnapshot == null || nodeId != ChapterTwo.Lamp) return;
            int score = _battleScreen.LampScore;
            int companionRounds = _battleScreen.CompanionLampTurns;
            _lit = win && score >= _chapter.holdRequired;
            if (!win) Run = JsonUtility.FromJson<Run>(_attemptSnapshot);
            _attemptSnapshot = null;

            CardInst companion = Run.Find(_companionIid);
            string experience = companionRounds > 0
                ? $"{companion.name}亲自在中前排守住了 {companionRounds} 回合。"
                : $"本次没有记入{companion.name}的个人守灯经历。";
            if (companionRounds > 0) companion.text = DB.Cards[companion.defId].text + "\n" + experience;
            string title = _lit ? "备用灯亮了" : win ? "备用灯未点亮" : "守灯失败";
            string notice = _lit ? $"备用灯已亮 · {experience}" : $"可以再试一次 · 本次守灯 {score}/{_chapter.holdRequired}。";
            _phase = Phase.Result;
            ShowPopup(title, $"守灯计数  {score}/{_chapter.holdRequired}  ·  {experience}",
                _lit ? "返回灯台，查看点亮的备用灯。" : "返回探索后，仍可在灯台重试。",
                "返回探索", () => ShowWorld(notice));
        }

        private void ShowPopup(string title, string detail, string hint, string button, Action next)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            PopupView popup = _overlays.Result;
            popup.Title.text = title;
            popup.Title.color = C.gold;
            popup.Body.text = detail;
            popup.Hint.text = hint;
            popup.Illustration.sprite = Ui.Spr(_companionArt);
            popup.Illustration.material = null;
            popup.BindAction(0, next, button);
            popup.Open();
        }
    }
}
