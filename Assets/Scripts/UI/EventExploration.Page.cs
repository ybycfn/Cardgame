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
        private sealed partial class Journal
        {
            private sealed class Choice
            {
                internal RectTransform Root;
                internal Image Fill;
                internal Text Title, Body;
                internal Action Select;
            }

            private CanvasGroup _page;
            private RectTransform _sheet, _backButton, _full, _detail;
            private RawImage _detailArt, _storyArt;
            private TideGlyph _artDim;
            private Text _detailHeading, _detailBody;
            private Text _stage, _heading, _body, _health, _gold, _warmthValue, _hint;
            private readonly Choice[] _choices = new Choice[3];
            private Action _back;
            private int _count, _opened;
            private float _began;
            internal bool Open => _page.gameObject.activeSelf;

            private Text Paragraph(Transform parent, float x, float y, float width, int height, int size, Color color)
            {
                Text t = Label(parent, "", x, y, width, size, color, Left, false, height);
                t.alignByGeometry = false;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Truncate;
                t.lineSpacing = 1.19f;
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = size - 5;
                t.resizeTextMaxSize = size;
                return t;
            }

            private void BuildPage(Transform parent)
            {
                var page = Group(parent, "事件抉择", 0, 0);
                _page = Fader(page);
                Box(page, 0, 0, 1920, 1080, Rgb(0x080910));
                _sheet = Group(page, "见闻", 0, 0);

                // 全幅插画铺在通栏事件框中，标题、叙述和选项叠在原画上。
                Ui.Decoration(_sheet, "UI_半屏弹窗底", 0, 0, 1920, 808);
                _storyArt = Art(_sheet, _g._illustration, 0, 0, 1916, 804, _g._illustrationUV);
                _artDim = Box(_sheet, 0, 0, 1916, 804, A(Color.black, .18f));
                Ui.Decoration(_sheet, "UI_半屏弹窗-遮罩", 0, -172, 1916, 460);
                Ui.Decoration(_sheet, "UI_半屏弹窗-装饰", 864, -319, 136, 136);

                Ui.Decoration(_sheet, "UI_半屏弹窗-顶部", 0, 363, 1916, 80);
                _stage = Label(_sheet, "", 0, 363, 460, 34, Color.white, Centre, true, 68);
                Ui.Decoration(_sheet, "UI_装饰点", -155, 363, 15, 15);
                Ui.Decoration(_sheet, "UI_装饰点", 155, 363, 15, 15);
                _backButton = Group(_sheet, "返回", -888, 363, 116, 76);
                Ui.Decoration(_backButton, "UI_返回图标", 0, 0, 60, 60);

                Ui.Decoration(_sheet, "UI_顶部底", 0, 465, 1080, 76);
                Ui.Decoration(_sheet, ArtIds.IconHp, -410, 465, 41, 48);
                _health = Label(_sheet, "", -290, 465, 190, 27, Color.white, Left, true);
                _gold = Label(_sheet, "", 0, 465, 240, 27, Color.white, Centre, true);
                _warmthValue = Label(_sheet, "", 315, 465, 240, 27, Color.white, Centre, true);

                _full = Group(_sheet, "抉择与结算", 0, 0);
                Ui.Decoration(_full, "UI_故事图标", -866, -115, 62, 56);
                _heading = Label(_full, "", -354, -115, 944, 34, Color.white, Left, true, 54, true);
                _body = Paragraph(_full, -385, -263, 1010, 208, 27, Rgb(0xe4e4e6));
                _body.alignment = TextAnchor.UpperLeft;
                BuildDetail();
                for (int i = 0; i < _choices.Length; i++)
                {
                    var c = _choices[i] = new Choice();
                    var r = c.Root = Group(_sheet, "选项 " + (i + 1), 600, 0, 600, 150);
                    Ui.Decoration(r, "UI_事件选择底", 0, 0, 600, 150);
                    c.Fill = Ui.Decoration(r, "UI_事件选择底", 0, 0, 600, 150);
                    Ui.Decoration(r, "UI_装饰星", -249, 34, 20, 20);
                    c.Title = Label(r, "", 24, 34, 500, 30, Color.white, Left, true, 44);
                    c.Title.horizontalOverflow = HorizontalWrapMode.Wrap;
                    c.Title.verticalOverflow = VerticalWrapMode.Truncate;
                    c.Title.resizeTextForBestFit = true;
                    c.Title.resizeTextMinSize = 22;
                    c.Title.resizeTextMaxSize = 30;
                    c.Body = Paragraph(r, 24, -24, 500, 72, 24, Rgb(0xe4e4e6));
                }
                Ui.Decoration(_sheet, "UI_tips底", 0, -465, 1212, 56);
                _hint = Label(_sheet, "", 0, -465, 1120, 24, Rgb(0xe4e4e6), Centre, false, 44);
                Show(_page, false);
            }

            private void BuildDetail()
            {
                _detail = Group(_sheet, "环境线索", 0, 0);
                var frame = Ui.Decoration(_detail, ArtIds.PanelBody, -480, -37, 660, 660);
                frame.type = Image.Type.Sliced;
                _detailArt = Art(_detail, _g._backdrop.sprite.texture, -480, -37, 636, 636, new Rect(0, 0, 1, 1));
                Ui.Decoration(_detail, "UI_故事图标", 237, 169, 62, 56);
                _detailHeading = Label(_detail, "", 585, 169, 580, 34, Color.white, Left, true, 54, true);
                Ui.Decoration(_detail, "UI_信息分界线", 587, 119, 630, 2);
                _detailBody = Paragraph(_detail, 567, 24, 590, 158, 28, Rgb(0xe4e4e6));
                _detailBody.alignment = TextAnchor.UpperLeft;
            }

            internal void Close()
            {
                Show(_page, false);
                Audio.Reading = false;
                _back = null;
                _count = 0;
                foreach (Choice c in _choices)
                {
                    c.Select = null;
                    Show(c.Root, false);
                }
            }

            internal void Page(string stage, string title, string body, Action back, Point detail, bool resolutionArt)
            {
                Close();
                _opened = Time.frameCount;
                _began = _g._time;
                _back = back;
                _stage.text = stage;
                _heading.text = title;
                _body.text = body;
                int index = detail == null ? 0 : Array.IndexOf(_g._points, detail);
                Show(_full, detail == null);
                Show(_detail, detail != null);
                _artDim.color = A(Color.black, detail == null ? .18f : .65f);
                if (detail == null)
                {
                    bool alternate = resolutionArt && _g._resolutionIllustration;
                    _storyArt.texture = alternate ? _g._resolutionIllustration : _g._illustration;
                    Rect uv = alternate ? new Rect(0, 0, 1, 1) : _g._illustrationUV;
                    _storyArt.uvRect = PanoramaCrop(_storyArt.texture, uv);
                }
                else
                {
                    _storyArt.texture = _g._backdrop.sprite.texture;
                    _storyArt.uvRect = PanoramaCrop(_storyArt.texture, new Rect(0, 0, 1, 1));
                    _detailArt.uvRect = DetailCrop(index);
                    _detailHeading.text = title;
                    _detailBody.text = body;
                }
                var run = _g.Run;
                _health.text = $"{run.heroHp} / {run.heroMax}";
                _gold.text = $"金币  {run.gold}";
                _warmthValue.text = $"余温  {run.warmth}";
                Show(_backButton, back != null);
                Show(_page, true);
                Audio.Reading = true;
            }

            private Rect PanoramaCrop(Texture texture, Rect uv)
            {
                float aspect = texture.width * uv.width / (texture.height * uv.height);
                Vector2 size = _storyArt.rectTransform.sizeDelta;
                float frame = size.x / size.y;
                if (aspect > frame)
                {
                    float width = uv.width * frame / aspect;
                    uv.x += (uv.width - width) * .5f;
                    uv.width = width;
                }
                else
                {
                    float height = uv.height * aspect / frame;
                    uv.y += (uv.height - height) * .5f;
                    uv.height = height;
                }
                return uv;
            }

            private Rect DetailCrop(int index)
            {
                Rect area = _g._room.ArtArea(index);
                float h = Clamp(Max(area.width, area.height) * 1.38f, 333, 626);
                Vector2 size = new(h / 1920, h / 1080);
                Vector2 center = Vector2.Scale(area.center, new Vector2(1f / 1920, 1f / 1080)) + Vector2.one * .5f;
                Vector2 min = Vector2.Max(Vector2.zero, Vector2.Min(Vector2.one - size, center - size * .5f));
                return new Rect(min, size);
            }

            internal void Option(string title, string description, Action choose)
            {
                Choice c = _choices[_count++];
                c.Title.text = title;
                c.Body.text = description;
                c.Select = choose;
                Show(c.Root, true);
                if (_detail.gameObject.activeSelf)
                    Place(c.Root, new Vector2(587, -171));
                else for (int i = 0; i < _count; ++i)
                    Place(_choices[i].Root, new Vector2(600, -15 + ((_count - 1) * .5f - i) * 170));
                _hint.text = _count == 1 ? "按 E、回车或点击选项继续" :
                    _count == 2 ? "按数字键 1、2 或点击选项" : "按数字键 1、2、3 或点击选项";
            }

            private void DrawPage()
            {
                float f = TideStage.Ease(0, .18f, _g._time - _began);
                Place(_sheet, new Vector2(0, Reduced ? 0 : (f - 1) * 21));
                _backButton.localScale = Vector3.one * (Hot(_backButton) ? 1.04f : 1);
                for (int i = 0; i < _count; i++)
                {
                    var c = _choices[i];
                    bool hot = Hot(c.Root);
                    c.Fill.sprite = Ui.Spr(hot ? "UI_事件选择底-1" : "UI_事件选择底");
                    c.Title.color = hot ? Cool : Color.white;
                }
            }

            private void PageInput(Keyboard k, bool down, bool back)
            {
                if (Time.frameCount == _opened) return;
                if (back || down && Hot(_backButton))
                {
                    if (_back != null)
                    {
                        Audio.Play(TideCue.Undo);
                        _back();
                    }
                    return;
                }
                if (_g._time - _began < .13f) return;
                bool confirm = _count == 1 && k != null &&
                    (k.eKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame);
                for (int i = 0; i < _count; ++i)
                {
                    if (confirm || k != null && k[Key.Digit1 + i].wasPressedThisFrame || down && Hot(_choices[i].Root))
                    {
                        Audio.Play(TideCue.Page, i);
                        _choices[i].Select();
                        return;
                    }
                }
            }
        }
    }
}
