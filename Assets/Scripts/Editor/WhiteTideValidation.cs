using System;
using System.Collections.Generic;
using CardGame.WhiteTide;
using UnityEditor;
using UnityEngine;

namespace CardGame.EditorTools
{
    /// <summary>Exercises the real scene rules without entering play mode or touching a campaign.</summary>
    public static class WhiteTideValidation
    {
        [MenuItem("CardGame/测试/验证白潮留名")]
        public static void Validate()
        {
            string report=CheckAll();
            Debug.Log(report);
        }

        public static string CheckAll()
        {
            int scenarios=0,layouts=0;
            for(int route=0;route<TideRun.RouteCount;route++)
            for(int mask=0;mask<8;mask++)
            {
                var run=New(route,mask);
                var preview=new TideRun(route);
                int starting=run.Warmth;
                for(int code=0;code<256;code++)
                {
                    int checkpoint=run.Revision;
                    bool ok=true;
                    for(int i=0;i<4;i++)
                    {
                        int slot=(code>>(i*2)&3)-1;
                        if(slot<0)continue;
                        bool valid=run.CanSend(i,slot)==TideRun.Placement.Valid;
                        int rev=run.Revision;
                        bool shown=preview.Preview(run,i,slot);
                        Require(shown==valid&&run.Revision==rev,"悬停修改了本局");
                        bool sent=run.Send(i,slot);
                        Require(valid==sent,"派驻与预演不一致");
                        if(!sent){ok=false;break;}
                        CheckPreview(run,preview);
                    }
                    if(ok)
                    {
                        CheckTotals(run);
                        layouts++;
                    }
                    if(run.HasFormation)
                    {
                        int placed=run.Placed;
                        run.Clear();
                        Require(!run.HasFormation,"重排后仍有兽牌");
                        run.Undo();
                        Require(run.Placed==placed,"无法撤回重排");
                    }
                    while(run.CanUndo)run.Undo();
                    Require(run.Warmth==starting&&!run.HasFormation&&run.Revision>=checkpoint,"撤回扣了余温");
                }

                int[] path=new int[TideRun.Waves];
                var dead=new HashSet<(int wave,int warmth,int pairs)>();
                Require(FindRescue(route,mask,path,0,dead),"无完整解，潮路 "+route+"，灯芯 "+mask);
                var final=Replay(route,mask,path,path.Length);
                Require(final.CanRescue&&final.Finished&&final.Remaining==3,"达成条件后没有船夫结局");
                int before=final.Warmth;
                Require(final.BringFerryman()&&final.Ferryman&&final.Warmth==before-2,"船费错误");
                Require(!final.BringFerryman()&&!final.CanRescue,"重复结算船费");
                scenarios++;
            }
            CheckSpecialCases();
            return $"[白潮留名] {TideRun.RouteCount} 条潮路、{scenarios} 种开局均可留住四人。" +
                   $"已核对 {layouts} 个可用首潮排法的预演、撤回与结算，以及旧组合、失名、余温优先级和重开。";
        }

        private static void Require(bool ok,string note)
        {
            if(!ok)throw new InvalidOperationException("[白潮留名] "+note);
        }

        private static TideRun New(int route,int mask)
        {
            var r=new TideRun(route);
            Require(!r.CanUndo&&!r.CanRescue&&!r.Ready&&!r.Finished&&r.Warmth==2,"开局错误");
            Require(!r.Send(0,0)&&!r.BringFerryman(),"提前派牌或付费");
            for(int i=0;i<3;i++)
            {
                var pick=(mask&(1<<i))==0?TideRun.Promise.Reserve:TideRun.Promise.Wick;
                Require(r.Meet(i,pick)&&!r.Meet(i,pick),"重复领取了同一份火种");
            }
            Require(r.Met==3&&r.Ready,"未进入布阵");
            return r;
        }

        private static bool Assign(TideRun r,int code)
        {
            for(int i=0;i<4;i++)
            {
                int slot=(code>>(i*2)&3)-1;
                if(slot>=0&&!r.Send(i,slot))return false;
            }
            return true;
        }

        private static TideRun Replay(int route,int mask,int[] path,int count)
        {
            var r=New(route,mask);
            for(int wave=0;wave<count;wave++)
            {
                Require(Assign(r,path[wave])&&r.AtRisk==0,"完整解回放失败");
                int pair=r.Pair,spent=r.Reserved,prev=r.Warmth;
                var result=r.Ring();
                Require(result.WaveIndex==wave&&result.PairMask==pair&&result.LostMask==0&&
                        result.Spent==spent&&r.Warmth==prev-spent,"结算记录不符");
                Require(!r.HasFormation&&!r.CanUndo&&(pair==0||r.PairUsed(pair)),"跨潮残留");
            }
            return r;
        }

        // Equivalent future decisions depend only on the tide, warmth and exhausted combinations.
        private static bool FindRescue(int route,int mask,int[] path,int depth,
            HashSet<(int wave,int warmth,int pairs)> dead)
        {
            TideRun r=Replay(route,mask,path,depth);
            if(r.CanRescue)return true;
            if(r.Finished||r.Warmth<TideRun.Fare)return false;
            if(!dead.Add((depth,r.Warmth,r.UsedPairs)))return false;
            for(int code=0;code<256;code++)
            {
                bool pass=Assign(r,code)&&r.AtRisk==0&&r.Warmth-r.Reserved>=TideRun.Fare;
                if(pass)
                {
                    path[depth]=code;
                    if(FindRescue(route,mask,path,depth+1,dead))return true;
                }
                while(r.CanUndo)r.Undo();
            }
            return false;
        }

        private static void CheckPreview(TideRun r,TideRun preview)
        {
            Require(preview.Reserved==r.Reserved&&preview.AtRisk==r.AtRisk&&preview.Pair==r.Pair,"预演结算错误");
            for(int i=0;i<3;i++)
                Require(preview.Power(i)==r.Power(i)&&preview.TopUp(i)==r.TopUp(i)&&
                        preview.Occupants(i)==r.Occupants(i),"预演灯火错误");
        }

        private static void CheckTotals(TideRun r)
        {
            int reserve=0,lost=0,pairs=0;
            for(int j=0;j<3;j++)
            {
                int fire=r.Choice(j)==TideRun.Promise.Wick?1:0;
                int count=0;
                for(int i=0;i<4;i++)if(r.Station(i)==j){fire+=TideRun.Fire[i];count++;}
                if(r.Station(3)>=0&&Math.Abs(j-r.Station(3))==1)fire++;
                if(count==2){fire++;pairs++;}
                Require(count<=2&&fire==r.Power(j),"火力错误");
                int amount=r.TopUp(j);
                Require(amount==0||amount==r.Deficit(j),"余温浪费");
                reserve+=amount;
                if(fire+amount<r.Demand(j))lost++;
            }
            Require(pairs<=1&&reserve==r.Reserved&&reserve<=r.Warmth&&lost==r.AtRisk,"预估失败");
        }

        private static void CheckSpecialCases()
        {
            var r=New(0,0);
            Require(r.Reserved==7&&r.TopUp(0)==3&&r.TopUp(2)==0,"未优先小缺口");
            r.Prioritize(2);
            Require(r.TopUp(2)==5&&r.TopUp(0)==3&&r.Failing(1),"未优先指定灯");
            r.Undo();
            Require(r.Priority==-1&&r.Reserved==7,"优先级撤回错误");
            r.Prioritize(2);
            var loss=r.Ring();
            Require(loss.LostMask==2&&r.Lost(1)&&!r.Send(3,1)&&r.Warmth==0,"失名后重新派驻");
            r.Ring();
            Require(r.Finished&&r.Remaining==0&&!r.CanRescue,"三灯尽灭没有提前结束");
            r=New(0,7);
            Require(r.Send(0,0)&&r.Send(3,0)&&r.Send(1,2),"合守未生效");
            Require(r.CanSend(2,0)==TideRun.Placement.Full&&r.CanSend(2,2)==TideRun.Placement.AlreadyFused,
                "满位或多次合守限制失效");
            Require(r.Send(2,1)&&r.AtRisk==0,"合法合守损失了名字");
            r.Ring();
            Require(r.Send(3,1)&&r.CanSend(0,1)==TideRun.Placement.OldPair,"跨潮重复合守");
            Require(r.Send(1,1)&&r.Send(3,0)&&r.Pair==0,"合守拆开错误");
            r=New(0,7);
            Require(r.Send(1,2)&&r.Send(2,1),"备用方案失败");
            r.Ring();
            Require(r.Warmth==0&&r.Remaining==3,"自动补火错误");
            Require(r.Send(1,0)&&r.Send(0,1)&&r.Send(3,1)&&r.Send(2,2),"第二潮派驻失败");
            r.Ring();
            Require(r.Send(0,2)&&r.Send(1,1)&&r.Send(3,1)&&r.Send(2,0),"终潮派驻失败");
            r.Ring();
            Require(r.Remaining==3&&r.Finished&&!r.CanRescue&&r.Warmth==0,"船费不足时触发第四人");
        }
    }
}
