using System;
using CardGame.Core;
using CardGame.WhiteTide;
using static CardGame.Core.ChapterEvents;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CardGame.UI
{
    public sealed partial class EventExploration : MonoBehaviour
    {
        private GameRoot _app;
        private ChapterEvent _story;
        private Run Run => _app.Run;

        internal void Initialize(GameRoot app, ChapterEvent story)
        {
            _app = app;
            _story = story;
        }

        [Serializable]
        public class Point
        {
            public Transform marker;
            public Transform approach;
            public string label;
            [TextArea(2, 5)] public string description;
            [NonSerialized] public bool done;
        }

        [SerializeField] private string _title, _place;
        [SerializeField] private Texture2D _illustration;
        [SerializeField] private Texture2D _resolutionIllustration;
        [SerializeField] private Rect _illustrationUV = new(0, 0, 1, 1);
        [SerializeField] private ChapterPlayer _player;
        [SerializeField] private ChapterWorldView _world;
        [SerializeField] private Camera _camera;
        [SerializeField] private SpriteRenderer _backdrop;
        [SerializeField, Tooltip("第一项是主事件，其余为环境调查。")] private Point[] _points;

        private int _completed;
        private string _result;
        private bool Finished => _completed == _points.Length;

        private EventAmbience _audio;
        private Room _room;
        private Journal _journal;
        private Point _inspecting, _near, _hover;
        private Vector2 _pointer = new(-2000, -2000);
        private bool _touch;
        private float _time;

        private void Start()
        {
            _player.Initialize(_world);
            _player.Place(_player.Position);
            _audio = EventAmbience.Enter(_app, this, _story);
            _room = new Room(this, Resources.Load<EventLighting>("ChapterOneEvents/Lighting"));
            _journal = new Journal(this);
            Explore();
            _room.Animate(0);
            _journal.Draw();
        }

        private void OnDestroy()
        {
            _journal?.Dispose();
            _room?.Dispose();
        }

        private void Explore()
        {
            _journal.Close();
            _inspecting = _hover = null;
            _near = Nearest();
            Halt();
        }

        private void Update()
        {
            float dt = TideControls.Delta;
            var k = Keyboard.current;
            _pointer = TideControls.ReadPointer(ref _touch, _pointer, out bool down, out _, out bool right);
            if (Mathf.Abs(_pointer.x) > 960 || Mathf.Abs(_pointer.y) > 540) down = false;
            if (!_journal.Input(k, down, right))
            {
                _hover = _journal.Pick(_pointer);
                bool confirm = k != null && (k.eKey.wasPressedThisFrame ||
                    k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame);
                if (Finished && confirm) { End(); return; }
                if (down) Go(_hover, _room.ToWorld(_pointer) / Pixels);
                if (!_journal.Open)
                {
                    Walk(dt, k, right || k?.escapeKey.wasPressedThisFrame == true);
                    _near = Nearest();
                    if (!_journal.Open && confirm && _near != null) Interact(_near);
                }
            }
            // A choice may already have returned to the map or started the elite encounter.
            if (!isActiveAndEnabled) return;
            if (!_audio.Guide)
            {
                _time += dt;
                _room.Animate(dt);
                if (_room.Step) _audio.Play(TideCue.Step, 0, Foot.x / 1200);
            }
            _journal.Draw();
        }

        private void Page(string stage, string title, string body, Action back = null, Point detail = null, bool resolutionArt = false)
            => _journal.Page(stage, title, body, back, detail, resolutionArt);

        private void Option(string title, string description, Action choose)
            => _journal.Option(title, description, choose);

        private void Interact(Point point)
        {
            if (point.done || _journal.Open || Nearest() != point) return;
            Halt();
            _inspecting = point;
            _facing = Marker(point).x < Foot.x ? -1 : 1;
            _audio.Play(TideCue.Welcome, Array.IndexOf(_points, point) + 1);
            if (point == _points[0]) Choices();
            else
            {
                Page("环境线索", point.label, point.description, detail: point);
                Option("收起线索", "记住这里留下的痕迹。", () => Complete(point));
            }
        }

        private static string CardName(string id) => DB.Cards[id].name;

        private void Choices()
        {
            Page("事件选择", _title, _points[0].description, Explore);
            switch (_story)
            {
                case ChapterEvent.Cradle:
                    Option("带走姐姐 · " + CardName(Sister), "她把半条围巾留在了摇篮里。", () =>
                        Resolve("姐姐握住你的指尖，一路都在回头。", Sister));
                    Option("带走弟弟 · " + CardName(Brother), "他把姐姐的名字念了一遍又一遍。", () =>
                        Resolve("弟弟攥紧了那条空荡荡的衣袖。", Brother));
                    Option("不拆散他们", $"消耗 {TwinsCost} 点心火，让两只小手继续相握。", () =>
                        Resolve("两团微光依偎着，一起落进你的掌心。", Sister, Brother, TwinsCost));
                    break;
                case ChapterEvent.Altar:
                    Option("投入一只余灵为薪", $"献祭一只随从，换取「{CardName(Inscription)}」。", () => PickSpirit(0));
                    Option("以自己的心火喂它", $"消耗 {FireCost} 点心火，换取「{CardName(Catalyst)}」。", () => Confirm(null));
                    Option("转身离去", "不献祭，无收益，直接返回地图。", LeaveEmpty);
                    break;
                case ChapterEvent.Echo:
                    Option("坐下来，陪他吃完", "从永久余灵和稀有词条中任选一项。", PickGift);
                    Option("告诉他真相，劝他放手", $"获得「{CardName(Hearth)}」和 {Warmth} 余温，守夜人开局失去 {WatchmanDamage} 点心火。", () =>
                        Resolve("他放下筷子。窗外的雪，终于又落了下来。", Hearth));
                    Option("悄悄取走桌上的遗物", $"获得 {ChapterEvents.Gold} 金币与「{CardName(Relic)}」，随后进入{DB.Encounters[Elite].name}。", () =>
                        Resolve("门闩落下。遗物的守卫拦住了你的去路。", Relic));
                    break;
            }
        }

        private void PickSpirit(int page)
        {
            var minions = Run.deck.FindAll(c => c.IsMinion);
            Page("献火", "选择献祭的余灵", "祭台张开了口。你身旁的余灵往后退了一步。\n\n确认后，这张牌将永久离开本局卡组。", Choices);
            if (minions.Count == 0)
            {
                Option("收回手", "没有可以献祭的余灵。", Choices);
                return;
            }
            int pages = (minions.Count + 1) / 2;
            for (int i = 2 * page; i < Math.Min(2 * page + 2, minions.Count); i++)
            {
                CardInst card = minions[i];
                Option($"{i + 1}  {card.name}", $"{card.cost} 费    攻击 {card.atk}    生命 {card.hp}    等级 {card.level}",
                    () => Confirm(card));
            }
            if (pages > 1)
                Option(page + 1 == pages ? "回到第一页" : "下一页", $"第 {page + 1} / {pages} 页", () => PickSpirit((page + 1) % pages));
        }

        private void Confirm(CardInst spirit)
        {
            int cost = spirit == null ? FireCost : 0;
            string price = spirit == null ? $"消耗 {cost} 点心火" : $"移除「{spirit.name}」  {spirit.atk}/{spirit.hp}";
            string reward = spirit == null ? Catalyst : Inscription;
            Page("献火确认", "要把火交给它吗？", $"将{price}，换取一张「{CardName(reward)}」。\n\n火舌已经舔到了你的指尖。", Choices, resolutionArt: true);
            Option("确认献火", price, () => Resolve("石缝里的火光一闪，祭台安静了下来。", reward, cost: cost, sacrifice: spirit));
            Option("收回手", "取消献火，重新选择。", Choices);
        }

        private void PickGift()
        {
            Page("回声的馈赠", "留下哪一份记忆？", "最后一口汤喝完，桌上只剩两样东西。你可以带走其中一样。", Choices);
            Option("永久余灵", $"获得「{CardName(Companion)}」。", () => Resolve("回声披上外衣，跟在你身后。", Companion));
            Option("稀有词条", $"获得「{CardName(Inscription)}」。", () => Resolve("那句迟来的道别，凝成了一枚印记。", Inscription));
        }

        private void LeaveEmpty()
        {
            TryResolve(Run, _story, out _);
            End();
        }

        private void Resolve(string narration, string card, string second = null, int cost = 0, CardInst sacrifice = null)
        {
            if (!TryResolve(Run, _story, out var result, card, second, cost, sacrifice))
            {
                _audio.Play(TideCue.Error);
                Page("暂时无法选择", _title, result, Choices);
                Option("重新选择", "返回事件选项。", Choices);
                if (Run.deck.Count >= Rules.DeckMax) Option("放弃奖励", "不消耗资源，直接返回地图。", LeaveEmpty);
                return;
            }
            _result = result;
            _audio.Play(TideCue.Give, (int)_story);
            if (_story == ChapterEvent.Echo && card == Relic)
            {
                Page("精英遭遇", DB.Encounters[Elite].name, narration + "\n\n" + result);
                Option("进入战斗", "击退守卫后继续探索。", _app.StartEventBattle);
                return;
            }
            Settle(narration);
        }

        internal void EliteDefeated() => Settle("守卫倒下了。你攥紧遗物，回到那张餐桌旁。");

        private void Settle(string narration)
        {
            Page("事件结算", _title, narration + "\n\n" + _result, resolutionArt: true);
            Option(_completed + 1 == _points.Length ? "查看出口" : "继续探索", "本次选择已完成。", () => Complete(_points[0]));
        }

        private void Complete(Point point)
        {
            if (point.done) return;
            point.done = true;
            _completed++;
            _room.Pulse(point);
            _audio.Play(TideCue.Give, _completed);
            if (_completed < _points.Length) Explore();
            else
            {
                Page("探索完成", "要离开这里吗？", "所有交互对象都已调查完毕。\n\n" + _result);
                Option("离开事件", "返回第一章地图。", End);
                Option("再走走", "随时可以从右上角离开。", Explore);
            }
        }

        private void End()
        {
            Halt();
            _app.ShowMap();
        }

        private void OnDrawGizmosSelected()
        {
            if (!_world || _world.Walkways == null || _points == null) return;
            Gizmos.color = new Color(.4f, .92f, 1f, .25f);
            foreach (var area in _world.Walkways)
                if (area) Gizmos.DrawCube(area.position, area.localScale);
            Gizmos.color = Color.yellow;
            foreach (Point point in _points)
            {
                if (!point.marker || !point.approach) continue;
                Gizmos.DrawLine(point.marker.position, point.approach.position);
                Gizmos.DrawWireSphere(point.approach.position, Reach);
            }
        }
    }
}
