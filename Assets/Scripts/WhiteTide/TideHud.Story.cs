using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using Act = CardGame.WhiteTide.WhiteTide.Act;
using Hit = CardGame.WhiteTide.WhiteTide.Hit;

namespace CardGame.WhiteTide
{
    internal sealed partial class TideHud
    {
        private static readonly string[] Quotes=
        {
            "“弟弟还在对岸等我。我答应过他，\n   雪停了，要教他放这只红燕子。”",
            "“这铃跟我走了二十年的夜路。\n   只怕今夜回家，敲不开自家的门。”",
            "“船夫领口那块黄布，还是我补的。\n   离岸前，给他留两点余温吧。”"
        };
        private readonly RectTransform[] _tags=new RectTransform[3];
        private readonly Text[] _role=new Text[3];
        private readonly TideGlyph[] _stamp=new TideGlyph[3],_edge=new TideGlyph[3],_tagMark=new TideGlyph[3];
        private readonly RectTransform[] _tabs=new RectTransform[3];
        private readonly Text[] _promise=new Text[3];
        private RectTransform _walk,_story,_portraitPanel,_boatSign;
        private ButtonView _look;
        private Text _caption,_visitor,_storyRole,_quote,_kept;
        private TideGlyph _insignia;
        private ButtonView _wick,_store,_back;
        private RawImage _portrait;
        private CanvasGroup _page;
        private int _visitorId=-1;

        private void BuildWalk(Transform par)
        {
            _walk=Group(par,"渡客",0,0);
            for(int i=0;i<3;i++)
            {
                _stamp[i]=Mark(_walk,InkMark.Kite+i,0,0,39,39,A(Night,.89f));
                var rt=_tags[i]=Group(_walk,Roles[i],0,0);
                Mark(rt,InkMark.Fillet,1,-4,175,53,A(Shadow,.49f));
                Mark(rt,InkMark.Fillet,0,0,174,53,A(Base,.93f));
                _edge[i]=Mark(rt,InkMark.Edge,0,0,174,53,Bronze);
                _tagMark[i]=Mark(rt,InkMark.Kite+i,-55,0,32,32,Gold);
                _role[i]=Words(rt,Roles[i],16,0,110,26,Milk);
                Mark(rt,InkMark.Tip,0,-38,22,23,Gold);
                _tabs[i]=Group(rt,"灯愿",0,48);
                Mark(_tabs[i],InkMark.Fillet,0,0,126,34,A(Lake,.97f));
                _promise[i]=Words(_tabs[i],"",0,0,114,20,Pale);
            }
            _boatSign=Group(_walk,"船上的潮谱",0,0);
            Panel(_boatSign,0,0,137,44,A(Base,.9f),Bronze,false);
            Keycap(_boatSign,"Q",-41,0,29,18);
            Words(_boatSign,"观潮",19,0,87,23,Pale);
            _caption=Words(_walk,"",0,-404,1510,30,Milk,Centre,false,0,true);
            Rule(_walk,-406,-405,170,Bronze);
            Rule(_walk,406,-405,170,Bronze);
            Keycap(_walk,"WASD",-352,-478,80,18);
            Words(_walk,"移动",-274,-478,66,22,Dim);
            Keycap(_walk,"E",-181,-478);
            Words(_walk,"走近交谈",-103,-478,108,22,Dim);
            Mark(_walk,InkMark.Leaf,1,-478,7,7,Bronze);
            Words(_walk,"也可直接点击灯笼或栈桥",205,-478,340,22,Dim);
        }

        private void DrawWalk()
        {
            bool on=_g.Mode==Act.Walk;
            Show(_walk,on);
            if(!on)return;
            for(int i=0;i<3;i++)
            {
                var lamp=_world.At(TideWorld.Lamp(i));
                bool hot=_g.FocusLamp==i,met=R.Choice(i)!=TideRun.Promise.Unknown;
                float bob=_g.Reduced?0:Sin(_g.TimeNow*1.71f+i*1.64f)*3.6f;
                Place(_tags[i],new Vector2(Round(lamp.x),Round(lamp.y+(hot?201:192)+bob)));
                Place(_stamp[i].rectTransform,lamp);
                _edge[i].color=hot?Milk:met?Gold:Bronze;
                _tagMark[i].color=met?Gold:Cool;
                _role[i].color=met||hot?Pale:Milk;
                _role[i].text=met ? TideRun.Names[i] : Roles[i];
                Show(_tabs[i],met);
                if(met)_promise[i].text=R.Choice(i)==TideRun.Promise.Wick ? "灯芯 +1" : "余温 +2";
            }
            Vector2 boat=_world.Ferry;
            Vector2 label=boat+Vector2.up*95;
            bool hover=_g.Hover==Hit.TideChart;
            Show(_boatSign,hover||Abs(_g.Foot.x+285)<203||R.Met==0&&!_g.Travelling);
            Place(_boatSign,new Vector2(Round(label.x),Round(label.y)));
            _g.Register(Hit.TideChart,boat+Vector2.up*22,306,185);
            _caption.text=hover?"船上有一本潮谱，点船可查看三潮的水势":_g.Travelling ? "雪深路滑，循灯而行" :
                _g.Near>=0&&R.Choice(_g.Near)==TideRun.Promise.Unknown ?
                    _g.Near==0?"按 E 听扎鸢人说话":_g.Near==1?"按 E 听巡夜人说话":"按 E 听裁衣人说话":
                R.Met==0 ? "白潮将至，先去问问三位渡客的名字" :
                R.Met==1 ? "还有两盏灯，等你去留名" : "问过最后一位渡客，便可布牌守灯";
        }

        private void BuildStory(Transform par)
        {
            _story=Group(par,"火种",0,0);
            _page=Fader(_story);
            Box(_story,0,0,1920,1080,A(Night,.49f));
            Mark(_story,InkMark.FadeUp,0,-170,1920,740,A(Night,.84f));
            _portraitPanel=Group(_story,"渡客心愿",0,0);
            var card=_portraitPanel;
            Panel(card,0,0,1380,564,A(Base,.986f),Bronze);
            _portrait=Art(card,_g.travelers,-408,0,536,536,new Rect(0,0,1f/3,1));
            Mark(card,InkMark.FadeLeft,-186,0,94,536,Base);
            Mark(card,InkMark.FadeUp,-408,-172,536,192,A(Night,.82f));
            Mark(card,InkMark.Edge,-408,0,522,522,A(Pale,.46f));
            _insignia=Mark(card,InkMark.Kite,-615,-209,51,51,Gold);
            _storyRole=Words(card,"",-489,-210,166,28,Milk,Left,false,0,true);

            _visitor=Words(card,"",72,179,310,73,Pale,Left,true);
            _kept=Words(card,"",440,179,340,22,Dim,Right);
            Rule(card,257,122,704,Bronze);
            _quote=Words(card,"",271,51,712,32,Milk,Left,false,119);
            Words(card,"这点火种，替我收好。",190,-54,544,24,Gold,Left);
            Box(card,269,-89,698,1,A(Bronze,.42f));
            _wick=Button(card,Hit.Wick,"",86,-172,340,122,24,false);
            _store=Button(card,Hit.Store,"",450,-172,340,122,24,false);
            Choice(_wick,"系入灯芯","每潮为这盏灯加 1 火","1",InkMark.Wick);
            Choice(_store,"收入手炉","获得 2 余温，可补任一灯","2",InkMark.Burner);
            _look=Button(card,Hit.TideChart,"观潮   Q",-589,322,182,56,22);
            _back=Button(card,Hit.Back,"暂别   Esc",589,322,182,56,22,false);
            Words(card,"若灯熄灭，渡客仍能过河，却会被亲人遗忘。",0,-344,1052,26,Milk,Centre,false,0,true);
        }

        private void Choice(ButtonView b,string heading,string detail,string key,InkMark icon)
        {
            Mark(b.Root,icon,-126,23,39,39,Gold);
            Words(b.Root,heading,0,23,190,30,Pale);
            Words(b.Root,detail,0,-25,320,22,Dim);
            Keycap(b.Root,key,133,23,29,18);
        }

        private static Rect PortraitCrop(int index)
            => new(index/3f+.0019f,.004f,1f/3-.0038f,.992f);

        private void DrawStory()
        {
            Show(_story,_g.Speaking);
            if(!_g.Speaking){_visitorId=-1;return;}
            int i=_g.Visitor;
            if(_visitorId!=i)
            {
                _visitorId=i;
                _portrait.uvRect=PortraitCrop(i);
                _visitor.text=TideRun.Names[i];
                _storyRole.text=Roles[i];
                _insignia.Mark=InkMark.Kite+i;
                _kept.text="第"+Numbers[R.Met]+"位渡客    ·    余温 "+R.Warmth;
                _quote.text=Quotes[i];
            }
            float x=TideWorld.Ease(0,.32f,_g.Age);
            _page.alpha=x;
            Place(_portraitPanel,new Vector2(0,-48-(1-x)*(_g.Reduced?0:44)));
            Active(_back); Active(_wick); Active(_store); Active(_look);
        }
    }
}
