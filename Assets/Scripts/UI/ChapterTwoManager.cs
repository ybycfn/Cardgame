using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CardGame.UI
{
    [DisallowMultipleComponent]
    public sealed partial class ChapterTwoManager : MonoBehaviour, IApp
    {
        [Header("封灯渡场景引用")]
        [SerializeField] private ChapterWorldView _world;
        [SerializeField] private ChapterPlayer _player;
        [SerializeField] private Transform _campSpawn;
        [SerializeField] private Camera _worldCamera, _battleCamera;
        [SerializeField] private GameObject _battleFrame;
        [SerializeField] private BattleScreen _battleScreen;
        [SerializeField] private ChapterBattleWeaponView _weaponView;
        [SerializeField] private OverlayController _overlays;
        [Header("按挑战顺序拖入场景中的主线交互点")]
        [SerializeField] private ChapterInteractionPoint[] _mainRoute;
        [SerializeField, Min(.1f)] private float _interactionRadius = 1.85f;

        private static readonly string[] ShrineLampNames = { "岸灯", "缆灯", "舱灯" };

        private readonly List<CardInst> _reserve = new List<CardInst>();
        private readonly HashSet<ChapterInteractionPoint> _discovered = new HashSet<ChapterInteractionPoint>();
        private ChapterInteractionPoint[] _points;
        private Vector2 _battlePosition;
        private int _battleIndex;
        private int _featuredCompanionIid = -1;
        private string _attemptSnapshot;
        private string _attemptNode;
        private string _failedNode;
        private ChapterWeapon _weapon;
        private bool _shrineTaken, _cacheTaken, _hasKey, _shortcutOpened, _registryRead, _worldVisible;
        private bool _gateParleySeen;
        private int _shrineProgress;
        private string _notice;

        public Run Run { get; private set; }
        public OverlayController Overlays => _overlays;
        public RectTransform LayerPopup => (RectTransform)_overlays.transform;
        public MonoBehaviour Host => this;

        private bool Complete => _battleIndex >= _mainRoute.Length;
        private ChapterInteractionPoint Goal => Complete ? null : _mainRoute[_battleIndex];

        private void Start()
        {
            SaveSystem.LoadMeta();
            Run = CardGame.Core.Run.CreateChapterTwo();
            CardInst companion = Run.deck.Find(card => card.defId == "turtle");
            if (companion != null)
            {
                companion.name = "石甲龟·砾";
                _featuredCompanionIid = companion.iid;
            }
            _points = _world.GetComponentsInChildren<ChapterInteractionPoint>(true);
            _player.Initialize(_world);
            _player.Place(PointOf(_campSpawn));
            _reserve.Add(DB.MakeInst("beetle"));
            _battleScreen.BindWeaponView(_weaponView);
            BindHud();
            BindDialogue();
            ShowWorld("沿北路去残堤。营地里可以再和抄名人说话。");
            OpenDialogue("chapter_intro");
        }

        private Vector2 PointOf(Transform target) => _world.ToMap(target.position);

        private void Update()
        {
            if (!_worldVisible) return;
            Keyboard keys = Keyboard.current;
            if (DialogueOpen)
            {
                ReadDialogueInput(keys);
                return;
            }
            if (keys != null)
            {
                if (keys.tabKey.wasPressedThisFrame || (keys.escapeKey.wasPressedThisFrame && _bag.gameObject.activeSelf))
                    SetBag(!_bag.gameObject.activeSelf);
                if (!_bag.gameObject.activeSelf)
                {
                    if (keys.fKey.wasPressedThisFrame)
                    {
                        GuideToMain();
                        return;
                    }
                    float step = Mathf.Min(Time.deltaTime, .05f);
                    Vector2 motion = _player.Move(ReadDirection(keys), keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed, step);
                    if (keys.eKey.wasPressedThisFrame) Interact();
                    if (_worldVisible) PresentWorld(motion, step, false);
                    return;
                }
            }
            _player.Stop();
            PresentWorld(Vector2.zero, Time.deltaTime, false);
        }

        private static Vector2 ReadDirection(Keyboard keys)
        {
            float x = (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0) -
                (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0);
            float y = (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0) -
                (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0);
            return Vector2.ClampMagnitude(new Vector2(x, y), 1);
        }

        private void PresentWorld(Vector2 motion, float step, bool snap)
        {
            Vector2 position = _player.Position;
            foreach (ChapterInteractionPoint point in _points)
                if (point.DiscoveryMarker && point.gameObject.activeInHierarchy &&
                    (position - PointOf(point.transform)).sqrMagnitude <= 25f)
                    _discovered.Add(point);
            ChapterInteractionPoint action = DialogueOpen || _bag.gameObject.activeSelf ? null : FindNearbyAction();
            _player.Animate(motion, step);
            _world.Follow(position, motion, step, snap);
            UpdateWorldHud(action);
        }

        private void ShowWorld(string notice)
        {
            _overlays.CloseAll();
            _battleScreen.Hide();
            if (DialogueOpen) CloseDialogue();
            _worldVisible = true;
            _battleCamera.enabled = false;
            _worldCamera.enabled = true;
            _battleFrame.SetActive(false);
            _world.gameObject.SetActive(true);
            _world.ShowGoal(Goal);
            _hud.gameObject.SetActive(true);
            SetBag(false);
            _notice = notice;
            _player.Stop();
            PresentWorld(Vector2.zero, 0f, true);
        }

        private void GuideToMain()
        {
            if (Complete || !_worldVisible || DialogueOpen) return;
            Vector2 goal = PointOf(Goal.transform);
            Vector2 approach = goal - Vector2.up * 1.15f;
            _player.Place(_world.CanStand(approach, _player.Radius) ? approach : goal);
            SetBag(false);
            _notice = _failedNode != null ? "已回到上一场失利的地点。按 E 重新挑战，或继续探索。" :
                PendingGateParley ? "已回到封灯船闸。按 E 与封灯官交谈。" :
                "已回到当前主线位置。按 E 开战，也可以转身继续探索。";
            PresentWorld(Vector2.zero, 0f, true);
        }

        private bool PendingGateParley => Goal && Goal.BattleNode == ChapterTwo.Gate && !_gateParleySeen;

        private ChapterInteractionPoint FindNearbyAction()
        {
            ChapterInteractionPoint nearest = null;
            float bestDistance = _interactionRadius * _interactionRadius;
            Vector2 position = _player.Position;
            foreach (ChapterInteractionPoint point in _points)
            {
                if (!point.isActiveAndEnabled || !IsAvailable(point)) continue;
                float distance = (position - PointOf(point.transform)).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                nearest = point;
            }
            return nearest;
        }

        private bool IsAvailable(ChapterInteractionPoint point) => point.Kind switch
        {
            ChapterInteractionKind.Battle => point == Goal,
            ChapterInteractionKind.Key => !_hasKey,
            ChapterInteractionKind.ShoreLamp or ChapterInteractionKind.MooringLamp or ChapterInteractionKind.CabinLamp =>
                _shrineProgress < ShrineLampNames.Length,
            _ => true
        };

        private string ActionLabel(ChapterInteractionPoint point) => point.Kind switch
        {
            ChapterInteractionKind.Battle => PendingGateParley ? "与封灯官交谈" : "挑战 · " + point.Label,
            ChapterInteractionKind.Shrine when _shrineTaken => "阅读守渡人的留言",
            ChapterInteractionKind.Shrine when _shrineProgress == ShrineLampNames.Length => "借引渡灯 · 进入试守",
            ChapterInteractionKind.Cache when _cacheTaken => "查看断索",
            ChapterInteractionKind.Shortcut when _shortcutOpened => "查看捷径",
            ChapterInteractionKind.ShoreLamp or ChapterInteractionKind.MooringLamp or ChapterInteractionKind.CabinLamp =>
                ((int)point.Kind - (int)ChapterInteractionKind.ShoreLamp < _shrineProgress ? "查看已点亮的" : "点亮") + point.Label,
            _ => point.Label
        };

        private void Interact()
        {
            if (!_worldVisible || DialogueOpen || _bag.gameObject.activeSelf) return;
            ChapterInteractionPoint point = FindNearbyAction();
            if (!point) return;
            switch (point.Kind)
            {
                case ChapterInteractionKind.Battle:
                    if (PendingGateParley && OpenDialogue("gate_parley"))
                    {
                        _gateParleySeen = true;
                        _notice = "封灯官在闸门前等候。对白结束后，可按 E 挑战。";
                    }
                    else BeginBattle(point.BattleNode, _weapon);
                    break;
                case ChapterInteractionKind.Camp:
                    Run.heroHp = Run.heroMax;
                    _notice = "北门营地 · 心火恢复至 " + Run.heroMax + "。";
                    break;
                case ChapterInteractionKind.Scribe:
                    OpenDialogue("camp_scribe");
                    break;
                case ChapterInteractionKind.Shrine:
                    InspectShrine();
                    break;
                case ChapterInteractionKind.ShrineClue:
                    _notice = "旧渡路牌 · 沿暖灯向西可到旧灯祠。";
                    OpenDialogue("ferry_sign");
                    break;
                case ChapterInteractionKind.ShoreLamp:
                case ChapterInteractionKind.MooringLamp:
                case ChapterInteractionKind.CabinLamp:
                    LightShrineLamp((int)point.Kind - (int)ChapterInteractionKind.ShoreLamp);
                    break;
                case ChapterInteractionKind.Cache:
                    RecoverCache();
                    break;
                case ChapterInteractionKind.Key:
                    _hasKey = true;
                    _world.TakeKey();
                    _notice = "获得渡船钥匙。东北的锁栈桥可通往船闸平台。";
                    break;
                case ChapterInteractionKind.Shortcut:
                    if (_hasKey && !_shortcutOpened)
                    {
                        _shortcutOpened = true;
                        _world.OpenShortcut();
                        RevealShortcutOnMap();
                    }
                    _notice = _shortcutOpened ? "栈桥已开通。可沿东北侧绕到船闸。" : "铁锁旁刻着渡船的旧徽记。钥匙可能还在铁索关。";
                    break;
                case ChapterInteractionKind.Registry:
                    _registryRead = true;
                    _notice = "查看了渡口名册。";
                    OpenDialogue("registry");
                    break;
            }
        }

        private void InspectShrine()
        {
            if (_shrineTaken)
            {
                OpenDialogue("shrine_reward");
            }
            else if (_shrineProgress == ShrineLampNames.Length)
            {
                BeginBattle(Battle.ShrineTrialId, ChapterWeapon.FerryLamp, Battle.CreateShrineTrial());
            }
            else
            {
                _notice = "祠前铭文可再次查看。三盏灯分布在祠前。";
                OpenDialogue("shrine_inscription");
            }
        }

        private void LightShrineLamp(int lamp)
        {
            if (lamp < _shrineProgress)
            {
                _notice = ShrineLampNames[lamp] + "已经点亮。继续想想渡船下一步要做什么。";
                return;
            }
            if (lamp != _shrineProgress)
            {
                _shrineProgress = 0;
                _world.ShowShrineLamps(_shrineProgress);
                _notice = "三灯熄灭。祠前铭文还在，看看渡船抵岸后，乘客怎样安全上船。";
                return;
            }
            _shrineProgress++;
            _world.ShowShrineLamps(_shrineProgress);
            _notice = _shrineProgress == ShrineLampNames.Length
                ? "三灯齐亮。到祠前借引渡灯，试着替守渡人守住一回合。"
                : ShrineLampNames[lamp] + "已点亮 · " + _shrineProgress + "/" + ShrineLampNames.Length;
        }

        private void RecoverCache()
        {
            if (!_cacheTaken)
            {
                _cacheTaken = true;
                _world.TakeCacheReward();
                _reserve.Add(DB.MakeInst("falcon"));
                if (_weapon == ChapterWeapon.None) _weapon = ChapterWeapon.IronHook;
                _notice = "获得断潮钩和疾风隼。按 Tab 整备，用低费牌铺路，再跨一路融合。";
            }
            else _notice = "绷断的铁索上还挂着渡客的结绳。";
        }

        private void BeginBattle(string node, ChapterWeapon weapon, EncounterDef encounter = null)
        {
            _battlePosition = _player.Position;
            _attemptSnapshot = JsonUtility.ToJson(Run);
            _attemptNode = node;
            _worldVisible = false;
            _hud.gameObject.SetActive(false);
            _world.gameObject.SetActive(false);
            _worldCamera.enabled = false;
            _battleCamera.enabled = true;
            _battleFrame.SetActive(true);
            if (encounter == null) Run.MoveTo(node);
            _overlays.CloseAll();
            int featuredCompanion = node == ChapterTwo.Lamp || node == ChapterTwo.Gate ? _featuredCompanionIid : -1;
            _battleScreen.Show(this, node, weapon, encounter, featuredCompanion);
        }

        public void OnBattleEnd(bool win, string nodeId)
        {
            if (_attemptSnapshot == null || nodeId != _attemptNode) return;
            string snapshot = _attemptSnapshot;
            _attemptSnapshot = _attemptNode = null;
            if (nodeId == Battle.ShrineTrialId)
            {
                ResolveShrineTrial(win, snapshot);
                return;
            }
            if (!win)
            {
                Run restored = JsonUtility.FromJson<Run>(snapshot);
                restored.heroHp = restored.heroMax;
                Run = restored;
                _failedNode = nodeId;
                _player.Place(PointOf(_campSpawn));
                ShowWorld("退回北门营地 · 探索所得与装备保留。可以改牌再探索，或按 F 返回同一场战斗。");
                return;
            }

            _failedNode = null;
            _player.Place(_battlePosition);
            _battleIndex++;
            if (Complete)
            {
                ShowWorld(_registryRead ? "抵达南岸 · 抄名人沿着栈桥逐个喊名，这次每个人都答应了。" :
                    "抵达南岸 · 两声渡铃过后，北岸的渡客踏上了栈桥。");
                OpenDialogue(_registryRead ? "ending_named" : "ending_crossing");
            }
            else if (nodeId == ChapterTwo.Lamp)
            {
                bool lit = Run.lampScore >= ChapterTwo.Current.holdRequired;
                string notice = lit ? "备用灯亮了。封灯官的第一道灯咒推迟到第 3 回合。" :
                    "灯没能稳住。船闸已经可达，封灯官第 2 回合就会放出灯咒。";
                CardInst companion = Run.Find(_featuredCompanionIid);
                int guardTurns = _battleScreen.CompanionLampTurns;
                if (companion != null && guardTurns > 0)
                {
                    string experience = $"在旧灯台守灯 {guardTurns} 回合。";
                    companion.text += "\n" + experience;
                    notice += " " + companion.name + experience;
                }
                ShowWorld(notice);
                OpenDialogue(lit ? "watch_lit" : "watch_dark");
            }
            else ShowWorld("残堤已清。沿主路去旧灯台，也可以先去灯祠或铁索关整备。");
        }

        private void ResolveShrineTrial(bool win, string snapshot)
        {
            Run = JsonUtility.FromJson<Run>(snapshot);
            _player.Place(_battlePosition);
            if (win)
            {
                _shrineTaken = true;
                _world.TakeShrineReward();
                _reserve.Add(DB.MakeInst("holyCard"));
                if (_weapon == ChapterWeapon.None) _weapon = ChapterWeapon.FerryLamp;
            }
            ShowWorld(win ? "试守完成 · 获得引渡灯和圣光洗礼。按 Tab 整备，带着它们去主线。"
                : "中前排未守住。三灯仍亮，按 E 可再试。试着让石甲龟换到前排挡住守卫。");
            if (win) OpenDialogue("shrine_reward");
        }
    }
}
