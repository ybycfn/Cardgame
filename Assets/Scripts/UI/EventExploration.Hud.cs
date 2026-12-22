using System;
using CardGame.Core;
using CardGame.WhiteTide;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace CardGame.UI
{
    public sealed partial class EventExploration
    {
        // Match WhiteTide's pointer space and press semantics. Dialogue and guide
        // consume input first, so a selection never clicks through onto the floor.
        private sealed partial class Journal : TidePaper
        {
            private readonly EventExploration _g;
            private readonly RectTransform _walk, _tools, _guide, _exit, _warmth;
            private readonly CanvasGroup _view;
            private readonly TideGlyph _intro;
            private readonly Text _progress, _caption, _tooltip, _motion, _warmthText, _muteLabel;
            private readonly RectTransform _eye, _mute, _help, _motionButton, _return;
            private readonly RectTransform[] _tags, _keys;
            private readonly Image[] _plates;
            private int _lastCount = -1;
            private EventAmbience Audio => _g._audio;
            private bool Guide => Audio.Guide;
            private bool Reduced => Audio.Reduced;
            internal bool Hidden { get; private set; }

            internal Journal(EventExploration game) : base(game.transform, "长夜 · 题签")
            {
                _g = game;
                var visible = Group(_root, "可隐藏界面", 0, 0);
                _view = Fader(visible);
                _walk = Group(visible, "探索", 0, 0);
                Mark(_walk, InkMark.FadeDown, 0, 464, 1920, 152, A(Night, .68f));
                Mark(_walk, InkMark.FadeUp, 0, -468, 1920, 144, A(Night, .72f));
                Label(_walk, game._title, -704, 472, 420, 34, Color.white, Left, true, 52, true);
                _progress = Label(_walk, "", -704, 424, 420, 23, Dim, Left, false, 38, true);
                _tools = Group(_walk, "余温与菜单", 0, 0);
                _warmth = Group(_tools, "余温", 432, 472);
                _warmthText = Label(_warmth, "", 0, 0, 130, 22, Dim);
                _exit = Group(_tools, "离开事件", 432, 472, 194, 46);
                Ui.Decoration(_exit, ArtIds.BtnCommon, 0, 0, 194, 46).type = Image.Type.Sliced;
                Label(_exit, "离开事件  E", 0, 0, 174, 22, Color.white);
                _eye = Tool(585, "隐藏 H", out _);
                _mute = Tool(710, "声音 M", out _muteLabel);
                _help = Tool(835, "帮助 F1", out _);
                _tooltip = Label(_tools, "", 705, 425, 370, 20, Dim, Right, false, 0, true);

                int count = game._points.Length;
                _tags = new RectTransform[count];
                _keys = new RectTransform[count];
                _plates = new Image[count];
                for (int i = 0; i < count; ++i) BuildTag(i);
                _caption = Label(_walk, "", 0, -424, 1120, 26, Color.white, Centre, false, 40, true);
                Ui.Decoration(_walk, "UI_tips底", 0, -484, 1100, 51);
                Label(_walk, "WASD 移动     Shift 快走     E 调查     鼠标点击移动或调查", 0, -484, 1080, 22, Dim);
                BuildPage(visible);

                _guide = Group(visible, "行路须知", 0, 0);
                Ui.Decoration(_guide, "UI_全屏遮罩", 0, 0, 1920, 1080);
                Ui.Decoration(_guide, "UI_半屏弹窗底", 0, 0, 936, 635);
                Label(_guide, "操作与设置", 0, 224, 600, 34, Color.white, Centre, true, 60);
                Ui.Decoration(_guide, "UI_信息分界线", 0, 163, 820, 2);
                GuideLine(104, "WASD", "方向键也能移动，按住 Shift 快走。");
                GuideLine(46, "E", "靠近后调查。金色是主事件，青色是线索。");
                GuideLine(-12, "鼠标", "点地面移动，点物件走近调查。右键取消寻路。");
                GuideLine(-70, "1 – 3", "选择对应选项。只有一项时也可按 E 确认。");
                GuideLine(-128, "H   M", "隐藏界面或切换声音。调查完三处可返回地图。");
                _motionButton = Group(_guide, "镜头", -166, -224, 284, 65);
                Ui.Decoration(_motionButton, ArtIds.BtnCommon, 0, 0, 284, 65).type = Image.Type.Sliced;
                _motion = Label(_motionButton, "", 0, 0, 256, 24, Color.white);
                _return = Group(_guide, "继续", 166, -224, 284, 65);
                Ui.Decoration(_return, ArtIds.BtnCommon, 0, 0, 284, 65).type = Image.Type.Sliced;
                Label(_return, "继续    Esc", 0, 0, 254, 26, Color.white);
                _intro = Box(_root, 0, 0, 1920, 1080, Night);
                Letterbox();
            }

            private Text Label(Transform parent, string value, float x, float y, float width, int size, Color color,
                TextAnchor align = Centre, bool bold = false, int height = 0, bool shadow = false)
            {
                Text text = Words(parent, value, x, y, width, size, color, align, false, height, shadow);
                text.font = Ui.Font;
                text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
                return text;
            }

            private RectTransform Tool(float x, string title, out Text label)
            {
                var r = Group(_tools, title, x, 472, 114, 46);
                Ui.Decoration(r, "UI_事件选择底", 0, 0, 114, 46);
                label = Label(r, title, 0, 0, 108, 21, Color.white);
                return r;
            }

            private void GuideLine(float y, string key, string message)
            {
                Label(_guide, key, -337, y, 120, 23, Color.white, Centre, true);
                Label(_guide, message, 64, y, 650, 23, Dim, Left);
            }

            private void BuildTag(int i)
            {
                string label = _g._points[i].label;
                float w = Max(156, label.Length * 26 + 58);
                var rt = _tags[i] = Group(_walk, label, 0, 0, w, 44);
                _plates[i] = Ui.Decoration(rt, "UI_事件选择底", 0, 0, w, 44);
                Label(rt, label, 12, 0, w - 44, 24, i == 0 ? Gold : Cool);
                Mark(rt, InkMark.Tip, 0, -29, 12, 14, A(i == 0 ? Gold : Cool, .7f));
                _keys[i] = Group(rt, "可调查", -w * .5f + 21, 0, 32, 32);
                Label(_keys[i], "E", 0, 0, 30, 20, Color.white, Centre, true);
            }

            private bool Hot(RectTransform r) =>
                r.gameObject.activeInHierarchy && r.rect.Contains(r.InverseTransformPoint(_root.TransformPoint(_g._pointer)));

            internal Point Pick(Vector2 pointer)
            {
                Vector2 p = _g._room.ToWorld(pointer);
                for (int i = 0; i < _tags.Length; ++i)
                {
                    Point point = _g._points[i];
                    if (point.done) continue;
                    Vector2 offset = p - _g.Destination(point) * Pixels;
                    if (Hot(_tags[i]) || Hot(_keys[i]) || _g._room.ArtArea(i).Contains(p) ||
                        (Abs(offset.x) < 70 && Abs(offset.y) < 22)) return point;
                }
                return null;
            }

            internal bool Input(Keyboard k, bool down, bool right)
            {
                bool esc = k?.escapeKey.wasPressedThisFrame == true;
                bool guide = k?.f1Key.wasPressedThisFrame == true;
                bool hide = k?.hKey.wasPressedThisFrame == true;
                bool tools = !Open && !Hidden && !Guide;
                if (k?.mKey.wasPressedThisFrame == true || tools && down && Hot(_mute))
                {
                    Audio.Muted = !Audio.Muted;
                    Audio.Play(TideCue.Page);
                    return true;
                }
                if (Guide)
                {
                    if (esc || guide || right || down && Hot(_return)) Audio.Guide = false;
                    else if (down && Hot(_motionButton)) Audio.Reduced = !Audio.Reduced;
                    else return true;
                    Audio.Play(TideCue.Page);
                    return true;
                }
                if (Hidden)
                {
                    if (down || hide || esc || k?.enterKey.wasPressedThisFrame == true ||
                        k?.spaceKey.wasPressedThisFrame == true) Hidden = false;
                    return true;
                }
                if (hide || tools && down && Hot(_eye))
                {
                    _g.Halt();
                    Hidden = true;
                    return true;
                }
                if (guide || tools && (down && Hot(_help) || esc && !_g.Travelling))
                {
                    Audio.Guide = true;
                    Audio.Play(TideCue.Page);
                    return true;
                }
                if (Open)
                {
                    PageInput(k, down, esc || right);
                    return true;
                }
                if (down && _g.Finished && Hot(_exit))
                {
                    _g.End();
                    return true;
                }
                return false;
            }

            internal void Draw()
            {
                _view.alpha = Hidden ? 0 : 1;
                _intro.color = A(Night, 1 - TideStage.Ease(0, .72f, _g._time));
                Show(_walk, !Open);
                Show(_guide, Guide);
                if (Guide)
                {
                    _motion.text = Reduced ? "减弱动态    开" : "减弱动态    关";
                    _return.localScale = Vector3.one * (Hot(_return) ? 1.04f : 1);
                    _motionButton.localScale = Vector3.one * (Hot(_motionButton) ? 1.04f : 1);
                }
                if (Open) { DrawPage(); return; }
                bool complete = _g.Finished;
                Show(_warmth, !complete);
                Show(_exit, complete);
                if (_lastCount != _g._completed)
                {
                    _lastCount = _g._completed;
                    _progress.text = _g._place + "  ·  已调查 " + _lastCount + " / " + _tags.Length;
                    _warmthText.text = "余温  " + _g.Run.warmth;
                }
                _muteLabel.text = Audio.Muted ? "静音 M" : "声音 M";
                _tooltip.text = Hot(_help) ? "操作与设置   F1" : Hot(_mute) ?
                    Audio.Muted ? "开启声音   M" : "静音   M" : Hot(_eye) ? "隐藏界面   H" : "";
                _exit.localScale = Vector3.one * (Hot(_exit) ? 1.04f : 1);
                for (int i = 0; i < _tags.Length; i++)
                {
                    Point point = _g._points[i];
                    Show(_tags[i], !point.done);
                    if (point.done) continue;
                    bool hot = point == (_g._target ?? _g._hover ?? _g._near);
                    Vector2 tag = _g._room.Tag(i);
                    float limit = 930 - _tags[i].sizeDelta.x * .5f;
                    float ceiling = tag.x > 470 ? 374 : tag.x < -430 ? 329 : 409;
                    if (tag.x > 470 && _tooltip.text.Length > 0) ceiling -= 41;
                    Place(_tags[i], new Vector2(Round(Clamp(tag.x, -limit, limit)), Round(Min(ceiling, tag.y))));
                    _plates[i].sprite = Ui.Spr(hot ? "UI_事件选择底-1" : "UI_事件选择底");
                    Show(_keys[i], _g._near == point);
                }
                _caption.text = complete ? "此处已调查完毕，按 E 返回地图" :
                    _g.Travelling ? "正在前往，右键取消" :
                    _g._near != null ? "按 E 调查 · " + _g._near.label :
                    _g._points[0].done ? "再看看四周，还有未读的线索" :
                    "";
            }
        }
    }
}
