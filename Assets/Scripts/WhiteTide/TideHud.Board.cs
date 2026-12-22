using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using Act = CardGame.WhiteTide.WhiteTide.Act;
using Hit = CardGame.WhiteTide.WhiteTide.Hit;

namespace CardGame.WhiteTide
{
    internal sealed partial class TideHud
    {
        private sealed class BeastView
        {
            internal RectTransform Root,Lock;
            internal RawImage Art,Tag;
            internal TideGlyph Edge;
            internal Text State;
            internal float Lift;
        }
        private sealed class Watch
        {
            internal RectTransform Root,Plate,Token;
            internal TideGlyph Edge,Emblem,Paper;
            internal Text Total,Condition,Detail;
            internal readonly TideGlyph[] Pips=new TideGlyph[7];
        }
        private readonly Watch[] _watch=new Watch[3];
        private readonly BeastView[] _hand=new BeastView[4];
        private RectTransform _tactics,_drag,_forecast;
        private CanvasGroup _planningPage;
        private Text _tip,_wind,_debit,_before,_after,_risk,_forecastLabel,_numeral,_pairRule;
        private ButtonView _ring,_undo,_reset;
        private RawImage _preview;
        private TideRun _scratch;
        private int _aim=-1,_lastSelected=-1;
        private bool _wasArranging;
        private static Rect BeastCrop(int i)
            => new(i%2*.5f+.003f,i/2==0 ? .503f : .003f,.494f,.494f);

        private void BuildPlanning(Transform parent)
        {
            _tactics=Group(parent,"布牌守灯",0,0);
            _planningPage=Fader(_tactics);
            Mark(_tactics,InkMark.FadeUp,0,-342,1920,396,A(Night,.94f));
            _forecast=Group(_tactics,"潮汐",0,455);
            Panel(_forecast,0,0,434,62,A(Night,.87f),Bronze,false);
            Mark(_forecast,InkMark.Hour,-174,0,29,29,Gold);
            _forecastLabel=Words(_forecast,"",17,0,350,24,Pale);
            for(int i=0;i<3;i++)
            {
                var v=_watch[i]=new Watch();
                v.Root=Group(_tactics,TideRun.Names[i],0,0);
                v.Plate=Group(v.Root,"守灯位置",0,221,350,134);
                var r=v.Plate;
                Mark(r,InkMark.Fillet,1,-4,354,138,A(Shadow,.56f));
                v.Paper=Mark(r,InkMark.Fillet,0,0,350,134,A(Base,.95f));
                v.Edge=Mark(r,InkMark.Frame,0,0,350,134,Bronze);
                Mark(r,InkMark.Tip,0,-77,18,21,Gold);
                Keycap(r,i==0?"A":i==1?"S":"D",-136,29);
                Words(r,TideRun.Names[i],-54,29,102,29,Milk,Left);
                v.Total=Words(r,"",72,29,148,28,Pale,Right);
                for(int n=0;n<7;n++)
                    v.Pips[n]=Box(r,0,-1,10,6,Gold);
                v.Condition=Words(r,"",-73,-34,152,22,Cool,Left);
                v.Detail=Words(r,"",70,-34,162,21,Pale,Right);
                v.Token=Group(v.Root,"留名",0,0);
                v.Emblem=Mark(v.Token,InkMark.Kite+i,0,0,39,39,A(Night,.9f));
            }
            for(int i=0;i<4;i++)
            {
                var v=_hand[i]=new BeastView();
                Vector2 p=WhiteTide.Slot(i);
                var root=v.Root=Group(_tactics,TideRun.Beasts[i],p.x,p.y,204,249);
                Mark(root,InkMark.Fillet,1,-6,209,254,A(Shadow,.86f));
                Mark(root,InkMark.Fillet,0,0,204,249,Base);
                v.Art=Art(root,_g.beasts,0,22,188,188,BeastCrop(i));
                Mark(root,InkMark.FadeUp,0,-23,188,104,Night);
                v.Edge=Mark(root,InkMark.Frame,0,0,204,249,Bronze);
                Mark(root,InkMark.Fillet,-69,91,54,59,A(Night,.96f));
                Mark(root,InkMark.Edge,-69,91,54,59,Gold);
                Words(root,TideRun.Fire[i].ToString(),-69,91,51,38,Pale);
                Mark(root,InkMark.Fillet,72,96,32,34,A(Night,.76f));
                Words(root,(i+1).ToString(),72,96,29,19,Milk);
                Words(root,TideRun.Beasts[i],0,-51,183,27,Milk,Centre,false,0,true);
                v.State=Words(root,"",0,-92,181,21,Gold);
                v.Lock=Group(_tactics,"出守",0,0);
                Panel(v.Lock,0,0,76,76,Base,Gold,false);
                v.Tag=Art(v.Lock,_g.beasts,0,0,62,62,BeastCrop(i));
            }

            Panel(_tactics,-676,-371,391,246,A(Night,.83f),A(Bronze,.83f));
            Mark(_tactics,InkMark.Burner,-815,-292,37,37,Gold);
            _debit=Words(_tactics,"",-653,-292,268,25,Pale,Left);
            Rule(_tactics,-676,-326,323,A(Bronze,.84f));
            _before=Words(_tactics,"",-676,-355,340,22,Milk);
            _pairRule=Words(_tactics,"",-676,-404,340,22,Gold);
            _after=Words(_tactics,"",-676,-450,344,21,Dim);
            _undo=Button(_tactics,Hit.Undo,"撤回  Z",578,-288,166,58,23);
            _reset=Button(_tactics,Hit.Reset,"重排  R",777,-288,166,58,23);
            _risk=Words(_tactics,"",678,-362,403,24,Milk,Centre,false,0,true);
            _ring=Button(_tactics,Hit.Bell,"鸣 钟 迎 潮",678,-447,366,86,31,true,InkMark.Bell);
            _wind=Words(_tactics,"",678,-515,338,18,Dim);
            Mark(_tactics,InkMark.Fillet,0,-197,899,50,A(Night,.78f));
            Mark(_tactics,InkMark.Leaf,-416,-197,9,9,Gold);
            Mark(_tactics,InkMark.Leaf,416,-197,9,9,Gold);
            _tip=Words(_tactics,"",0,-197,807,23,Milk);
            _drag=Group(_tactics,"拖动",0,0);
            Panel(_drag,0,0,108,108,Base,Gold);
            _preview=Art(_drag,_g.beasts,0,0,86,86,BeastCrop(0));
            _numeral=Words(_drag,"",0,-75,154,23,Milk,Centre,false,0,true);
        }

        private void DrawPlanning()
        {
            bool visible=_g.Tactics;
            Show(_tactics,visible);
            if(!visible){_wasArranging=false;return;}
            _planningPage.alpha=_wasArranging ? Max(_planningPage.alpha,TideWorld.Ease(0,.46f,_g.Age)) : TideWorld.Ease(0,.46f,_g.Age);
            int s=_g.Selected, lamp=_g.FocusLamp;
            int card=_g.Hover>=Hit.Card1&&_g.Hover<=Hit.Card4 ? _g.Hover-Hit.Card1 : -1;
            bool update=_changed||!_wasArranging||_aim!=lamp||_lastSelected!=s||_seenHover!=(int)_g.Hover;
            if(_scratch==null||R.Route!=_scratch.Route)_scratch=new TideRun(R.Route);
            if(update)
            {
                bool preview=lamp>=0&&s>=0&&_scratch.Preview(R,s,lamp);
                BoardText(preview?_scratch:R,preview,s,lamp,card);
                _aim=lamp;_lastSelected=s;
            }
            _wasArranging=true;
            for(int i=0;i<3;i++)
            {
                var v=_watch[i];
                Vector2 spot=_world.At(TideWorld.Lamp(i));
                Place(v.Root,spot);
                if(!R.Lost(i))_g.Register(Hit.LampA+i,spot+Vector2.up*69,435,451);
            }
            for(int i=0;i<4;i++)
            {
                var v=_hand[i];
                float want=(s==i||card==i)&&!_g.Reduced?17:0;
                v.Lift=Lerp(v.Lift,want,1-Exp(-Max(0,_g.TimeNow-_elapsed)*21));
                Vector2 pos=WhiteTide.Slot(i);
                Place(v.Root,pos+Vector2.up*v.Lift);
                _g.Register(Hit.Card1+i,pos+Vector2.up*7,213,268);
            }
            Show(_drag,_g.Dragging&&s>=0&&lamp<0);
            if(_g.Dragging&&s>=0&&lamp<0)
            {
                _preview.uvRect=BeastCrop(s);
                _numeral.text=TideRun.Beasts[s];
                Place(_drag,_g.Pointer+new Vector2(56,88));
            }
            _g.Register(Hit.TideChart,_forecast.anchoredPosition,434,62);
            _forecastLabel.color=_g.Hover==Hit.TideChart ? Cool:Pale;
            Active(_undo,R.CanUndo);
            Active(_reset,R.HasFormation);
            Active(_ring);
        }

        private void BoardText(TideRun board,bool preview,int selected,int lamp,int card)
        {
            _forecastLabel.text=R.Wave==2?"终潮    守至天明":
                "下潮需求     "+R.Demand(0,1)+"    /    "+R.Demand(1,1)+"    /    "+R.Demand(2,1);
            for(int i=0;i<3;i++)
            {
                var v=_watch[i];
                bool lost=board.Lost(i);
                bool focused=lamp==i;
                bool fail=board.Failing(i);
                bool pair=TideRun.IsPair(board.Occupants(i));
                int heat=board.Power(i),need=board.Demand(i);
                v.Edge.color=lost?Ghost:focused?Milk:fail?Blue:Gold;
                v.Paper.color=focused?Lake:A(Base,.95f);
                v.Emblem.color=lost?A(Dim,.48f):A(Night,.89f);
                v.Total.text=lost?"灯灭":board.TopUp(i)>0 ? heat+"+"+board.TopUp(i)+" / "+need+" 火" : heat+" / "+need+" 火";
                v.Total.fontSize=board.TopUp(i)>0?24:28;
                v.Total.color=lost?Ghost:fail?Cool:Gold;
                for(int j=0;j<7;j++)
                {
                    var pip=v.Pips[j];
                    Show(pip,j<need&&!lost);
                    if(j>=need||lost)continue;
                    float width=295f/need;
                    pip.rectTransform.sizeDelta=new Vector2(width-5,6);
                    Place(pip.rectTransform,new Vector2((j-(need-1)*.5f)*width,-1));
                    pip.color=j<heat?Gold:j<heat+board.TopUp(i)?Cool:Rgb(0x435d69);
                }
                bool wick=R.Choice(i)==TideRun.Promise.Wick;
                v.Condition.text=lost?"已失名":fail?"缺 "+board.Deficit(i)+" 火":
                    board.TopUp(i)>0?"手炉补 "+board.TopUp(i):"火力足够";
                v.Condition.color=lost?Ghost:fail?Ember:board.TopUp(i)>0?Cool:Pale;
                bool wing=board.Station(3)>=0&&Abs(i-board.Station(3))==1;
                v.Detail.text=lost?"":board.Priority==i?"优先补火":pair?"合守 +1":
                    wing&&wick?"灯芯与隼 +2":wing?"疾风隼 +1":wick?"灯芯 +1":"无灯芯";
            }

            for(int i=0;i<4;i++)
            {
                var v=_hand[i];
                int at=board.Station(i);
                bool focus=i==selected||card==i;
                v.Art.color=at>=0&&!focus ? Rgb(0xa7b5bb) : Color.white;
                v.Edge.color=i==selected?Milk:card==i?Gold:at>=0?Blue:Bronze;
                v.State.text=i==selected?"选择一盏灯":at>=0?"守 · "+TideRun.Names[at]:
                    i==3?"邻灯各 +1 火":"守灯 +"+TideRun.Fire[i]+" 火";
                v.State.color=i==selected?Milk:at>=0?Cool:Gold;
                Show(v.Lock,at>=0);
                if(at>=0)
                {
                    bool right=(board.Occupants(at)&((1<<i)-1))!=0;
                    if(v.Lock.parent!=_watch[at].Root)v.Lock.SetParent(_watch[at].Root,false);
                    Place(v.Lock,new Vector2(right?101:-101,-27));
                    v.Tag.color=preview&&selected==i ? A(Color.white,.68f):Color.white;
                }
            }
            _debit.text=(preview?"预演":"余温")+"   "+R.Warmth+"   →   "+(R.Warmth-board.Reserved);
            _before.text=board.Reserved>0?"本潮自动补火，消耗 "+board.Reserved+" 余温":"手炉只补能填满的缺口";
            _pairRule.text=board.Pair!=0?"合守生效，本灯多 1 火":"两牌同守一灯，多 1 火";
            _after.text="每潮限一对，同一对只用一次";
            _risk.text=board.AtRisk==0 ? "所有亮灯都能守住" : board.AtRisk+" 位渡客将失名";
            _risk.color=board.AtRisk==0?Pale:Ember;
            _wind.text="空格键鸣钟";
            _tip.color=Milk;
            if(_g.Hover==Hit.TideChart)_tip.text="点击查看三潮水势    ·    快捷键 Q";
            else if(preview)
            {
                _tip.text="预演中    ·    落在"+TideRun.Names[lamp]+"的灯上    ·    右键取消";
                _tip.color=Cool;
            }
            else if(lamp>=0&&selected>=0)
            {
                _tip.text=R.CanSend(selected,lamp) switch
                {
                    TideRun.Placement.Closed=>"这盏灯已经熄灭",
                    TideRun.Placement.Full=>"这盏灯已经有两只守兽",
                    TideRun.Placement.OldPair=>"这两张牌已合守过，请换一对",
                    TideRun.Placement.AlreadyFused=>"每潮只能有一对守兽合守",
                    _=>"这张牌正在守这盏灯"
                };
                _tip.color=Ember;
            }
            else if(selected>=0)
                _tip.text="选一盏灯    ·    A  左灯     S  中灯     D  右灯    ·    右键取消";
            else if(card==3)_tip.text="疾风隼本灯加 1 火，相邻的灯也各加 1 火";
            else if(card>=0&&R.Station(card)>=0)_tip.text="再次选牌可以换灯，右键点击收回";
            else if(lamp>=0&&!R.Lost(lamp))_tip.text=R.Priority==lamp?
                "再次点灯，恢复按缺口从小到大补火":"直接点灯，手炉会优先补这盏灯";
            else _tip.text=R.Placed==0?"点击兽牌，再点灯派驻    ·    火力达到潮力即可留名":
                "右键收回兽牌    ·    直接点灯可优先补火    ·    鸣钟后结算";
        }
    }
}
