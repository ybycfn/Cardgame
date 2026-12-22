using UnityEngine;
using UnityEngine.UI;
using Act=CardGame.WhiteTide.WhiteTide.Act;
using Hit=CardGame.WhiteTide.WhiteTide.Hit;

namespace CardGame.WhiteTide
{
    internal sealed partial class TideHud
    {
        private RectTransform _chart;
        private ButtonView _reroute,_leaveChart;
        private readonly Text[] _columns=new Text[3],_waveName=new Text[3];
        private readonly Text[,] _demand=new Text[3,3];
        private readonly TideGlyph[,,] _scale=new TideGlyph[3,3,7];
        private Text _chartTitle,_advice;
        private bool _reading;

        private void BuildChart(Transform parent)
        {
            _chart=Group(parent,"船头的潮谱",0,0);
            Box(_chart,0,0,1920,1080,A(Night,.75f));
            Panel(_chart,0,0,1116,778,Base,Bronze);
            _chartTitle=Words(_chart,"",0,307,893,60,Pale,Centre,true);
            Rule(_chart,0,246,932,Bronze);
            Words(_chart,"所需火力",-400,184,191,24,Dim);
            for(int i=0;i<3;i++)
            {
                float x=-210+i*275;
                Mark(_chart,InkMark.Kite+i,x-69,184,37,37,Gold);
                _columns[i]=Words(_chart,"",x+21,184,173,27,Milk);
                float y=88-i*106;
                _waveName[i]=Words(_chart,"第"+Numbers[i]+"潮",-400,y,205,32,Pale);
                Box(_chart,0,y+58,966,1,A(Bronze,.42f));
                for(int j=0;j<3;j++)
                {
                    float u=-210+j*275;
                    _demand[i,j]=Words(_chart,"",u,y+12,177,33,Milk);
                    for(int n=0;n<7;n++)_scale[i,j,n]=Box(_chart,u+(n-3)*26,y-24,21,5,Bronze);
                }
            }
            Rule(_chart,0,-189,937,Bronze);
            _advice=Words(_chart,"",0,-238,1033,24,Dim);
            _reroute=Button(_chart,Hit.Route,"换一条潮路    R",-190,-316,331,67);
            _leaveChart=Button(_chart,Hit.Back,"合起潮谱   Q",190,-316,330,67,24,true);
        }

        private void DrawChart()
        {
            Show(_chart,_g.Chart);
            if(!_g.Chart){_reading=false;return;}
            _g.Register(Hit.Consume,Vector2.zero,1920,1080);
            bool early=_g.Mode==Act.Walk&&R.Met==0;
            if(!_reading||_changed)
            {
                _chartTitle.text="渡口潮谱   ·   其"+Numbers[R.Route];
                for(int i=0;i<3;i++)
                {
                    _columns[i].text=R.Choice(i)==TideRun.Promise.Unknown?Roles[i]:TideRun.Names[i];
                    bool past=i<R.Wave;
                    _waveName[i].color=past?Ghost:i==R.Wave?Gold:Milk;
                    for(int j=0;j<3;j++)
                    {
                        int fire=R.DemandAt(i,j);
                        var shade=past?Ghost:fire>=6?Ember:fire>=5?Gold:Cool;
                        _demand[i,j].text=fire.ToString();
                        _demand[i,j].color=shade;
                        for(int k=0;k<7;k++)_scale[i,j,k].color=k<fire?shade:Rgb(0x2b414a);
                    }
                }
                _advice.text=early?"答应第一位渡客之前，可以换条水路。六火以上的灯，留一对守兽给它。":
                    R.Met<3?"系入灯芯可让这盏灯每潮多一火。收入手炉的余温则能留到最难的一潮。":
                    "疾风隼守中灯时，两侧各添一火。同一对守兽在整段渡程中只能合守一次。";
                Show(_reroute.Root,early);
                Place(_leaveChart.Root,new Vector2(early?190:0,-316));
                _reading=true;
            }
            if(early)Active(_reroute);
            Active(_leaveChart);
        }
    }
}
