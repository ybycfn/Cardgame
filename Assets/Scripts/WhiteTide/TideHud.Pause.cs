using UnityEngine;
using UnityEngine.UI;
using Act = CardGame.WhiteTide.WhiteTide.Act;
using Hit = CardGame.WhiteTide.WhiteTide.Hit;

namespace CardGame.WhiteTide
{
    internal sealed partial class TideHud
    {
        private RectTransform _warning,_guide;
        private Text _dangerList,_used;
        private ButtonView _accept,_cancel,_audio,_motion,_continue,_restart,_quit;
        private bool _warned;

        private void BuildWarning(Transform parent)
        {
            _warning=Group(parent,"确认鸣钟",0,0);
            Box(_warning,0,0,1920,1080,A(Night,.72f));
            Panel(_warning,0,0,815,433,Base,Bronze);
            Words(_warning,"灯火将熄",0,135,566,61,Pale,Centre,true);
            Rule(_warning,0,77,624,Bronze);
            _dangerList=Words(_warning,"",0,25,711,29,Ember);
            Words(_warning,"鸣钟之后，他们会被亲人遗忘，余下的潮也无法挽回。",0,-35,780,24,Milk);
            _cancel=Button(_warning,Hit.Back,"回去调牌   Esc",-174,-132,298,68,24,true);
            _accept=Button(_warning,Hit.Bell,"仍然鸣钟   Enter",174,-132,298,68,24);
        }
        private void DrawWarning()
        {
            bool warn=_g.Mode==Act.Warning;
            Show(_warning,warn);
            if(!warn){_warned=false;return;}
            if(!_warned||_changed)
            {
                string names="";
                for(int i=0;i<3;i++)if(R.Failing(i))names+=(names==""?"":"、")+TideRun.Names[i];
                _dangerList.text=names+" 将失去名字";
                _warned=true;
            }
            _g.Register(Hit.Consume,Vector2.zero,1920,1080);
            Active(_accept); Active(_cancel);
        }

        private void BuildGuide(Transform parent)
        {
            _guide=Group(parent,"守渡手记",0,0);
            Box(_guide,0,0,1920,1080,A(Night,.79f));
            Panel(_guide,0,0,1224,876,Base,Bronze);
            Words(_guide,"守渡手记",0,351,680,67,Pale,Centre,true);
            Rule(_guide,0,291,954,Bronze);
            Row(_guide,214,InkMark.Kite,"问名","点船或按 Q 观潮，点灯或按 E 拜访渡客，听他们的心愿。","每人交给你一点火种。系灯芯，或把余温留给缺火的人。");
            Row(_guide,97,InkMark.Wick,"守灯","先选兽牌，再选灯。火力达到潮力，就能保住这个名字。","两牌同守额外加 1 火。每潮只可合守一灯，同一对只用一次。");
            Row(_guide,-20,InkMark.Burner,"补火","手炉自动补最小的缺口。点灯可指定优先，补不满就不花。","金格是本灯的火，蓝格是余温。鸣钟前可随时撤回、换灯。");
            Row(_guide,-137,InkMark.Bell,"迎潮","三潮之后渡船离岸。守住三人，再给船上那人留 2 余温。","选牌用 1 到 4，选灯用 A S D。右键收回，空格鸣钟，H 隐藏界面。");
            Rule(_guide,0,-216,934,Bronze);
            _used=Words(_guide,"",0,-262,1106,21,Dim);
            _audio=Button(_guide,Hit.Sound,"声音已开   M",-423,-345,230,70,23);
            _motion=Button(_guide,Hit.Motion,"标准镜头动效",-155,-345,258,70,23);
            _restart=Button(_guide,Hit.Retry,"本局重来",126,-345,224,70,24);
            _quit=Button(_guide,Hit.Quit,"退出试玩",474,358,170,62,22);
            Show(_quit.Root,!Application.isEditor&&UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings==1);
            _continue=Button(_guide,Hit.Resume,"继续   Esc",408,-345,248,70,25,true);
        }

        private void Row(Transform par,float y,InkMark icon,string title,string line1,string line2)
        {
            Mark(par,icon,-506,y,50,50,Gold);
            Words(par,title,-403,y,136,39,Pale,Centre,true);
            Words(par,line1,111,y+22,826,25,Milk,Left);
            Words(par,line2,111,y-22,826,23,Dim,Left);
        }

        private int _shownPairs=-1;
        private void DrawGuide()
        {
            Show(_guide,_g.Guide);
            if(!_g.Guide)return;
            _g.Register(Hit.Consume,Vector2.zero,1920,1080);
            _audio.Label.text=_g.Muted?"声音已关   M":"声音已开   M";
            _motion.Label.text=_g.Reduced?"已减弱镜头晃动":"标准镜头动效";
            if(_shownPairs!=R.UsedPairs)
            {
                _shownPairs=R.UsedPairs;
                string text="";
                for(int i=0;i<4;i++)
                for(int j=i+1;j<4;j++)
                    if(R.PairUsed((1<<i)|(1<<j)))text+=(text==""?"":"　·　")+TideRun.Beasts[i]+"与"+TideRun.Beasts[j];
                _used.text=text=="" ? "还没有消耗过合守组合" : "已合守过    "+text;
            }
            if(_quit.Root.gameObject.activeSelf)Active(_quit);
            Active(_audio); Active(_motion); Active(_restart); Active(_continue);
        }
    }
}
