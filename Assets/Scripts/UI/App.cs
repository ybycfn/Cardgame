// 应用层接口：屏幕组件（MapScreen/CampScreen/BattleScreen）与弹层
// 通过它访问当前 run 状态并请求流程跳转，避免组件之间互相依赖。
using CardGame.Core;
using UnityEngine;

namespace CardGame.UI
{
    public interface IApp
    {
        /// <summary>弹层容器：奖励三选一、卡牌详情、融合预览、结算与 toast 都挂在这里</summary>
        RectTransform LayerPopup { get; }

        /// <summary>当前这一局的运行状态（卡组、英雄血量、地图进度、营地）</summary>
        Run Run { get; }

        void ShowMap();
        void ShowBattle(string nodeId);
        void ShowCamp();
        void OnBattleEnd(bool win, string nodeId);
        void NewRun();

        /// <summary>用来播放动画的 MonoBehaviour 宿主</summary>
        MonoBehaviour Host { get; }
    }

    public class FusePreviewData
    {
        public string name;
        public int atk;
        public int hp;
        public Kw[] kws;
        public string[] artIds;
        public string costText;
    }
}
