// 游戏入口：启动、资源准备、流程与屏幕切换（对应 Cocos 工程的 GameRoot.ts）
using CardGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CardGame.UI
{
    public class GameRoot : MonoBehaviour, IApp
    {
        private RectTransform _layerScreen;
        private RectTransform _layerPopup;
        private MapScreen _mapScreen;
        private CampScreen _campScreen;
        private BattleScreen _battleScreen;

        public Run Run { get; private set; }
        public RectTransform LayerPopup { get { return _layerPopup; } }
        public MonoBehaviour Host { get { return this; } }

        private void Awake()
        {
            EnsureCamera();
            EnsureEventSystem();
            BuildUi();
        }

        private void Start()
        {
            NewRun();
        }

        // ---------------- 场景基础件 ----------------
        private void EnsureCamera()
        {
            if (Camera.main != null) return;
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            go.transform.position = new Vector3(0f, 0f, -10f);
            go.AddComponent<AudioListener>();
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            GameObject go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            // 本工程启用了新输入系统（activeInputHandler = 1），必须用 InputSystemUIInputModule。
            // 它在 OnEnable 时会自动装配 DefaultInputActions，指针/点击即可正常工作。
            go.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildUi()
        {
            Canvas canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                GameObject go = new GameObject("Canvas",
                    typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = go.GetComponent<Canvas>();
            }
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            // Expand == Cocos 的 ResolutionPolicy.SHOW_ALL：任何窗口比例都完整显示 1920x1080，永不裁切
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            _layerScreen = MakeLayer(canvas.transform, "layerScreen");
            _layerPopup = MakeLayer(canvas.transform, "layerPopup");

            _mapScreen = MakeScreen<MapScreen>(_layerScreen, "MapScreen");
            _campScreen = MakeScreen<CampScreen>(_layerScreen, "CampScreen");
            _battleScreen = MakeScreen<BattleScreen>(_layerScreen, "BattleScreen");
        }

        private static RectTransform MakeLayer(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        private static T MakeScreen<T>(Transform parent, string name) where T : MonoBehaviour
        {
            RectTransform rt = MakeLayer(parent, name);
            T screen = rt.gameObject.AddComponent<T>();
            rt.gameObject.SetActive(false);
            return screen;
        }

        // ---------------- 流程 ----------------
        public void NewRun()
        {
            Run = new Run();
            ShowMap();
        }

        public void ShowMap()
        {
            BeginScreen();
            _mapScreen.Show(this);
        }

        public void ShowBattle(string nodeId)
        {
            BeginScreen();
            _battleScreen.Show(this, nodeId);
        }

        public void ShowCamp()
        {
            BeginScreen();
            _campScreen.Show(this);
        }

        public void OnBattleEnd(bool win, string nodeId)
        {
            MapNode node = MapData.NodeBy(nodeId);
            if (!win)
            {
                Overlays.ShowResultOverlay(this, false);
            }
            else if (node != null && node.kind == NodeKind.Boss)
            {
                Overlays.ShowResultOverlay(this, true);
            }
            else
            {
                Overlays.ShowRewardOverlay(this, ShowMap);
            }
        }

        // 切屏统一入口：清空弹层与残留、停掉动画、隐藏全部屏幕，
        // 之后由目标屏幕的 Show() 负责重新构建内容。
        private void BeginScreen()
        {
            Ui.Clear(_layerPopup);
            _mapScreen.Hide();
            _campScreen.Hide();
            _battleScreen.Hide();
        }
    }
}
