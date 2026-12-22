using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using Act = CardGame.WhiteTide.WhiteTide.Act;
using Hit = CardGame.WhiteTide.WhiteTide.Hit;

namespace CardGame.WhiteTide
{
    internal sealed partial class TideHud
    {
        private RectTransform _cut,_written,_record,_scroll,_cinema;
        private ButtonView _skip,_rescue,_decline,_again,_next;
        private Text _bellTitle,_cost,_message,_tale,_ending,_under,_poem,_outcome;
        private readonly RectTransform[] _echo=new RectTransform[3],_sign=new RectTransform[4];
        private readonly Text[] _reply=new Text[3],_name=new Text[4],_proof=new Text[4];
        private readonly RawImage[] _small=new RawImage[4];
        private readonly CanvasGroup[] _breath=new CanvasGroup[3];
        private CanvasGroup _ferryPage,_afterword;
        private Act _shown=(Act)(-1);
        private bool _showLoss;
        private static readonly string[] Returns={"红燕迎风","铜铃到家","冬衣有人认领","摆渡人回家"};

        private void BuildPassage(Transform parent)
        {
            _cinema=Group(parent,"钟声",0,0);
            Box(_cinema,0,516,1920,48,Night);
            Mark(_cinema,InkMark.FadeUp,0,-374,1920,224,A(Night,.78f));
            Box(_cinema,0,-506,1920,70,Night);
            _skip=Button(_cinema,Hit.Skip,"跳过    空格",821,-505,214,64,21,false,InkMark.Fill,true);
            _cut=Group(_cinema,"白潮",0,0);
            _bellTitle=Words(_cut,"",0,344,1050,78,Pale,Centre,true,0,true);
            _cost=Words(_cut,"",0,-393,1490,32,Milk,Centre,false,0,true);
            for(int i=0;i<3;i++)
            {
                _echo[i]=Group(_cut,"余音",0,0);
                _breath[i]=Fader(_echo[i]);
                _reply[i]=Words(_echo[i],"",0,0,410,42,Pale,Centre,true,0,true);
            }
            _tale=Words(_cinema,"",0,-403,1420,39,Milk,Centre,false,0,true);

            _written=Group(parent,"第四个名字",0,0);
            _ferryPage=Fader(_written);
            Mark(_written,InkMark.FadeUp,0,-197,1920,686,A(Night,.97f));
            Panel(_written,0,-265,1378,408,A(Base,.977f),Bronze);
            Art(_written,_g.ferryman,-485,-265,376,376,new Rect(0,0,1,1));
            Mark(_written,InkMark.Edge,-485,-265,364,364,A(Pale,.56f));
            Mark(_written,InkMark.FadeUp,-485,-403,376,100,A(Night,.84f));
            Words(_written,"摆渡人",-485,-418,290,28,Milk,Centre,false,0,true);
            Words(_written,"名册的背面",187,-127,788,54,Pale,Centre,true);
            Rule(_written,187,-181,749,Bronze);
            Words(_written,"“我撑了四十年的船。已经很久，没人叫过我的名字了。”",187,-232,982,28,Milk);
            _message=Words(_written,"",187,-298,944,24,Gold);
            _rescue=Button(_written,Hit.Rescue,"1    写回他的名字",-35,-388,411,79,26,true);
            _decline=Button(_written,Hit.Decline,"2    送渡客离岸",409,-388,411,79,26);

            _record=Group(parent,"留名册",0,0);
            _afterword=Fader(_record);
            Mark(_record,InkMark.FadeUp,0,-160,1920,760,A(Night,.99f));
            _scroll=Group(_record,"尾声",0,0);
            Panel(_scroll,0,0,1386,505,A(Base,.956f),Bronze);
            _ending=Words(_scroll,"",0,176,914,68,Pale,Centre,true);
            _under=Words(_scroll,"",0,100,1258,26,Milk);
            Rule(_scroll,0,54,998,Bronze);
            for(int i=0;i<4;i++)
            {
                var sign=_sign[i]=Group(_scroll,"渡客",0,0);
                Panel(sign,0,0,281,105,A(Lake,.82f),A(Bronze,.65f),false);
                _small[i]=Art(sign,i<3?_g.travelers:_g.ferryman,-85,0,84,84,
                    i<3?PortraitCrop(i):new Rect(0,0,1,1));
                _name[i]=Words(sign,i<3?TideRun.Names[i]:"沈泊",52,20,144,25,Gold);
                _proof[i]=Words(sign,Returns[i],52,-22,157,20,Milk);
            }
            _poem=Words(_scroll,"",0,-110,1104,21,Dim);
            _outcome=Words(_scroll,"",0,302,1154,31,Milk,Centre,false,0,true);
            _again=Button(_scroll,Hit.Retry,"重走此渡   R",-173,-183,302,70,25);
            _next=Button(_scroll,Hit.Next,"换一条潮路",173,-183,302,70,26,true,InkMark.Arrow);
        }

        private void DrawPassage()
        {
            Act mode=_g.Mode;
            bool splash=mode==Act.Surge,leave=mode==Act.Departure,end=mode==Act.End;
            bool newAct=_shown!=mode;
            _shown=mode;
            Show(_cinema,splash||leave);
            Show(_cut,splash);
            Show(_tale,leave);
            Show(_written,mode==Act.LastName);
            Show(_record,end);
            float t=_g.Age;
            if(splash||leave) Active(_skip,t>.75f);
            if(splash)
            {
                if(newAct||_showLoss!=_g.Struck)
                {
                    _showLoss=_g.Struck;
                    _bellTitle.text="第"+Numbers[_g.Outgoing]+"潮";
                    _cost.text=_showLoss? (_g.Last.Spent>0?"手炉燃去 "+_g.Last.Spent+" 余温    ·    ":"")+
                        (R.Remaining==3?"三盏灯火，仍照归途":"名册上还剩 "+R.Remaining+" 人"):"";
                    for(int i=0;i<3;i++)
                    {
                        bool lost=R.Lost(i);
                        bool justLost=(_g.Last.LostMask&(1<<i))!=0;
                        _reply[i].text=lost&&!justLost ? "" : TideRun.Names[i]+(lost?"  ·  失名":"  ·  留名");
                        _reply[i].color=lost?Cool:Pale;
                    }
                }
                _bellTitle.color=A(Pale,1-TideWorld.Ease(.72f,1.17f,t));
                float fade=1-TideWorld.Ease(3.15f,3.64f,t);
                _cost.color=A(Milk,TideWorld.Ease(1.85f,2.29f,t)*fade);
                for(int i=0;i<3;i++)
                {
                    float rise=TideWorld.Ease(1.19f+.177f*i,1.76f+.177f*i,t);
                    _breath[i].alpha=rise*fade;
                    Place(_echo[i],_world.At(TideWorld.Lamp(i))+Vector2.up*(152+rise*39));
                }
            }
            if(leave)
            {
                _tale.text=R.Ferryman ? "许婆婆朝船尾招了招手。  “沈泊，回来吃饭。”" :
                    R.Remaining==3 ? "船到了。岸上有人在人群里喊他们的名字。" :
                    R.Remaining>0 ? "船到了。有人抱在一起，有人擦肩而过。" : "船到了。岸上没有一个人回头。";
                float delay=R.Ferryman?1.75f:0;
                _tale.color=A(Milk,TideWorld.Ease(.26f,1,t-delay)*(1-TideWorld.Ease(3.84f,4.6f,t-delay)));
            }
            if(mode==Act.LastName)
            {
                _ferryPage.alpha=TideWorld.Ease(0,.64f,t);
                if(newAct)_message.text="手炉里还剩 "+R.Warmth+" 余温。花 2 点，就能看清那行被水洇开的字。";
                Active(_rescue); Active(_decline);
            }
            if(!end)return;
            float intro=TideWorld.Ease(0,.62f,t);
            _afterword.alpha=intro;
            Place(_scroll,new Vector2(0,-202-(1-intro)*(_g.Reduced?0:47)));
            if(newAct||_changed)
            {
                _ending.text=R.Ferryman?"第四个名字":R.Remaining==3?"满灯归岸":R.Remaining>0?"缺页的名册":"空渡";
                _under.text=R.Ferryman ? "从此，封灯渡的船夫也有了一盏等他回家的灯。" :
                    R.Remaining==3 ? "三个名字都在。名册背面，还有一行没读清的字。" :
                    R.Remaining>0 ? "船能载走所有的人，却载不回被白潮抹去的名字。" : "雪落满整本名册，像一本从未写过的新书。";
                int count=R.Ferryman?4:3;
                for(int i=0;i<4;i++)
                {
                    Show(_sign[i],i<count);
                    if(i>=count)continue;
                    Place(_sign[i],new Vector2((i-(count-1)*.5f)*313,-22));
                    bool lost=i<3&&R.Lost(i);
                    _small[i].color=lost?Rgb(0x495964):Color.white;
                    _name[i].text=lost?"佚名":i<3?TideRun.Names[i]:"沈泊";
                    _name[i].color=lost?Ghost:Gold;
                    _proof[i].text=lost?Objects[i]+"无人认领":Returns[i];
                }
                _poem.text="潮路 "+Numbers[R.Route]+"      ·      迎潮 "+R.Wave+" 次      ·      合守 "+R.PairsMade+" 次      ·      余温 "+R.Warmth;
                _outcome.text=R.Ferryman?"四人皆归":R.Remaining+" 位渡客留名";
            }
            Active(_again);Active(_next);
        }
    }
}
