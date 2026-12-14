// 游戏入口：启动、资源准备、流程与屏幕切换
using System;
using CardGame.Core;
using UnityEngine;

namespace CardGame.UI
{
    public class GameRoot : MonoBehaviour, IApp
    {
        [Header("场景引用：直接在 Hierarchy 中编辑界面")]
        [SerializeField] private RectTransform _layerPopup;
        [SerializeField] private MapScreen _mapScreen;
        [SerializeField] private CampScreen _campScreen;
        [SerializeField] private BattleScreen _battleScreen;
        [SerializeField] private OverlayController _overlays;
        [SerializeField] private bool _saveProgress = true;

        internal event Action ChapterCompleted;

        public OverlayController Overlays { get { return _overlays; } }
        public Run Run { get; private set; }
        public RectTransform LayerPopup { get { return _layerPopup; } }
        public MonoBehaviour Host { get { return this; } }

        private void Awake()
        {
            SaveSystem.LoadMeta();
            if (!_layerPopup || !_mapScreen || !_campScreen || !_battleScreen || !_overlays)
            {
                Debug.LogError("GameRoot 缺少场景引用，请在 Inspector 中绑定界面组件。", this);
                enabled = false;
            }
        }

        private void Start()
        {
            NewRun();
        }

        // ---------------- 流程 ----------------
        public void NewRun()
        {
            Run = CardGame.Core.Run.Create(ChapterOneMap.NewMap("cardgame.chapterOne.lastForks"));
            ShowMap();
        }

        public void ShowMap()
        {
            HideScreens();
            if (_saveProgress) SaveSystem.SaveRun(Run);
            _mapScreen.Show(this);
        }

        public void ShowBattle(string nodeId)
        {
            HideScreens();
            _battleScreen.Show(this, nodeId);
        }

        public void ShowCamp()
        {
            HideScreens();
            _campScreen.Show(this);
        }

        /// <summary>节点入口：按节点类型分发到战斗 / 事件 / 祭坛 / 宝箱 / 营地</summary>
        public void EnterNode(string nodeId)
        {
            if (!_mapScreen.isActiveAndEnabled || _overlays.HasModal || !Run.TryAdvance(nodeId)) return;
            MapNode node = Run.NodeBy(nodeId);

            switch (node.kind)
            {
                case NodeKind.Camp:
                    ShowCamp();
                    break;
                case NodeKind.Event:
                    HideScreens();
                    CardGame.UI.Overlays.ShowEventOverlay(this, ShowMap);
                    break;
                case NodeKind.Altar:
                    HideScreens();
                    CardGame.UI.Overlays.ShowAltarOverlay(this, ShowMap);
                    break;
                case NodeKind.Chest:
                    HideScreens();
                    CardGame.UI.Overlays.ShowChestOverlay(this, ShowMap);
                    break;
                case NodeKind.Start:
                    ShowMap();
                    break;
                default:                 // Battle / Elite / Boss
                    ShowBattle(nodeId);
                    break;
            }
        }

        public void OnBattleEnd(bool win, string nodeId)
        {
            MapNode node = Run.NodeBy(nodeId);
            if (_saveProgress) SaveSystem.SaveRun(Run);

            if (!win)
            {
                CardGame.UI.Overlays.ShowResultOverlay(this, false, awardUnlock: _saveProgress);
                return;
            }
            if (node != null && node.kind == NodeKind.Boss)
            {
                CardGame.UI.Overlays.ShowResultOverlay(this, true, ChapterCompleted, _saveProgress);
                return;
            }
            if (Run.EncounterOf(nodeId)?.isElite == true)
            {
                CardGame.UI.Overlays.ShowEliteRewardOverlay(this, ShowMap);
                return;
            }
            CardGame.UI.Overlays.ShowRewardOverlay(this, ShowMap);
        }

        // 切屏只隐藏既有界面；编辑器中的排版和引用始终保留。
        internal void HideScreens()
        {
            _overlays.CloseAll();
            _mapScreen.Hide();
            _campScreen.Hide();
            _battleScreen.Hide();
        }
    }
}
