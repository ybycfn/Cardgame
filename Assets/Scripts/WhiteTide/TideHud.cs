using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using Act = CardGame.WhiteTide.WhiteTide.Act;
using Hit = CardGame.WhiteTide.WhiteTide.Hit;

namespace CardGame.WhiteTide
{
    // Fixed reference coordinates keep screen controls and world picking in the same space.
    // The hierarchy is built once. Only changing fields and live positions are touched afterwards.
    internal sealed partial class TideHud : TidePaper
    {
        private readonly WhiteTide _g;
        private readonly TideWorld _world;
        private readonly CanvasGroup _view;
        private readonly TideGlyph _flash,_fadeIn,_bottom;
        private TideRun _lastRun;
        private int _version=-1;
        private readonly RectTransform _top,_toast,_tools;
        private readonly Text _toastMessage,_topTitle,_meta,_warmth,_toolTip;
        private readonly TideGlyph _muteIcon;
        private readonly ButtonView _book,_mute,_camera;
        private int _seenHover=-1;
        private float _elapsed;
        private TideRun R=>_g.Run;
        private bool _changed;

        private static readonly string[] Roles={"扎鸢人","巡夜人","裁衣人"};
        private static readonly string[] Objects={"纸鸢","铜铃","针线"};
        private static readonly string[] Numbers={"一","二","三","四"};
        private sealed class ButtonView
        {
            internal RectTransform Root;
            internal TideGlyph Body,Border,Icon;
            internal Text Label;
            internal Hit Id;
            internal Color Normal,Hover,Text,Edge;
            internal bool Bare;
        }
        private ButtonView Button(Transform parent,Hit id,string label,float x,float y,float w,float h,
            int size=25,bool primary=false,InkMark icon=InkMark.Fill,bool bare=false)
        {
            var b=new ButtonView {Root=Group(parent,id.ToString(),x,y,w,h),Id=id,
                Normal=primary?Rgb(0xe7b36e):A(Base,.91f),Hover=primary?Pale:Lake,
                Text=primary?Night:Pale,Edge=primary?Milk:Bronze,Bare=bare};
            if(!bare)
            {
                Mark(b.Root,InkMark.Fillet,1,-4,w+2,h+2,A(Shadow,.54f));
                b.Body=Mark(b.Root,InkMark.Fillet,0,0,w,h,b.Normal);
                b.Border=Mark(b.Root,primary?InkMark.Frame:InkMark.Edge,0,0,w,h,b.Edge);
            }
            bool hasIcon=icon!=InkMark.Fill;
            if(hasIcon)b.Icon=Mark(b.Root,icon,label==""?0:-w*.5f+42,0,33,33,b.Text);
            if(label!="") b.Label=Words(b.Root,label,hasIcon?17:0,0,w,size,b.Text);
            return b;
        }

        private bool Active(ButtonView b,bool usable=true)
        {
            Vector2 pos=_root.InverseTransformPoint(b.Root.position);
            Vector2 size=b.Root.sizeDelta;
            if(usable)_g.Register(b.Id,pos,size.x,size.y);
            bool hot=usable&&_g.Hover==b.Id;
            Color text=usable?(hot&&b.Bare ? Color.white:b.Text):Ghost;
            if(!b.Bare)
            {
                b.Body.color=hot ? b.Hover : b.Normal;
                b.Border.color=usable ? hot ? Milk : b.Edge : A(Ghost,.58f);
            }
            if(b.Label)b.Label.color=text;
            if(b.Icon)b.Icon.color=text;
            return hot;
        }

        internal TideHud(WhiteTide g,TideWorld world) : base(g.transform,"渡口 · 题签")
        {
            _g=g;_world=world;
            _flash=Box(_root,0,0,1920,1080,A(Pale,0));
            var ui=Group(_root,"可隐藏界面",0,0,1920,1080);
            _view=Fader(ui);
            _top=Group(ui,"封灯渡",0,0);
            Mark(_top,InkMark.FadeDown,0,387,1920,306,A(Night,.76f));
            _bottom=Mark(ui,InkMark.FadeUp,0,-404,1920,272,A(Night,.94f));
            Mark(_top,InkMark.Seal,-876,450,36,82,Red);
            Mark(_top,InkMark.Key,-876,450,30,76,A(Pale,.81f));
            for(int j=0;j<3;j++)Words(_top,"封灯渡"[j].ToString(),-876,475-25*j,30,22,Milk,Centre,true);
            _topTitle=Words(_top,"白潮留名",-597,463,476,71,Pale,Left,true,0,true);
            _meta=Words(_top,"",-555,400,560,23,Milk,Left,false,0,true);

            BuildWalk(ui);
            BuildPlanning(ui);
            BuildPassage(ui);
            _tools=Group(ui,"手炉与菜单",0,0);
            Panel(_tools,595,466,168,54,A(Base,.82f),Bronze,false);
            Mark(_tools,InkMark.Burner,548,467,32,32,Gold);
            _warmth=Words(_tools,"",621,466,112,23,Pale);
            _camera=Button(_tools,Hit.Hide,"",727,466,56,54,23,false,InkMark.Eye);
            _mute=Button(_tools,Hit.Sound,"",797,466,56,54,23,false,InkMark.Sound);
            _muteIcon=_mute.Icon;
            _book=Button(_tools,Hit.Guide,"",867,466,56,54,23,false,InkMark.Book);
            _toolTip=Words(_tools,"",738,409,306,22,Pale,Right,false,0,true);
            _toast=Group(ui,"回响",0,0);
            Mark(_toast,InkMark.Fillet,0,0,536,56,A(Night,.93f));
            Mark(_toast,InkMark.Edge,0,0,536,56,A(Bronze,.83f));
            _toastMessage=Words(_toast,"",0,0,506,22,Milk);
            BuildStory(ui);
            BuildWarning(ui);
            BuildGuide(ui);
            BuildChart(ui);
            _fadeIn=Box(_root,0,0,1920,1080,Night);
            Letterbox();
        }

        internal void Draw()
        {
            _changed=R!=_lastRun||R.Revision!=_version;
            var mode=_g.Mode;
            _view.alpha=_g.Hidden ? 0:1;
            _fadeIn.color=A(Night,1-TideWorld.Ease(0,.85f,_g.TimeNow));
            _flash.color=A(Pale,_world.Flash*(_g.Reduced?0:.071f));
            bool general=mode==Act.Walk||mode==Act.Arrange||mode==Act.Warning;
            Show(_top,general);
            Show(_bottom,general);
            Show(_tools,general&&mode!=Act.Warning&&!_g.Guide);
            if(_changed)
            {
                _warmth.text="余温  "+R.Warmth;
                _topTitle.text=R.Met==3 ? "第"+Numbers[Min(2,R.Wave)]+"潮" : "白潮留名";
                _meta.text=R.Met==3 ? "守住名字   "+R.Remaining+" / 3" : "询问渡客   "+R.Met+" / 3";
            }
            DrawWalk();
            DrawPlanning();
            DrawPassage();
            if(_tools.gameObject.activeSelf)
            {
                _muteIcon.Mark=_g.Muted ? InkMark.Mute:InkMark.Sound;
                bool camera=Active(_camera),audio=Active(_mute),book=Active(_book);
                _toolTip.text=book?"玩法与设置   F1":audio?_g.Muted?"开启声音   M":"静音   M":camera?"隐藏界面   H":"";
            }
            Show(_toast,_g.ToastAge<2.38f&&general);
            if(_toast.gameObject.activeSelf)
            {
                _toastMessage.text=_g.Toast;
                float pre=TideWorld.Ease(0,.2f,_g.ToastAge);
                Place(_toast,new Vector2(0,332+pre*13));
            }
            DrawStory();
            DrawWarning();
            DrawGuide();
            DrawChart();
            _lastRun=R;
            _version=R.Revision;
            _seenHover=(int)_g.Hover;
            _elapsed=_g.TimeNow;
        }
    }
}
