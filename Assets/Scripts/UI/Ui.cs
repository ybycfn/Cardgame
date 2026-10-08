// 资源清单 + UI 构建工具（对应 Cocos 工程的 UIFactory.ts）
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardGame.UI
{
    /// <summary>点击回调（对应 Cocos 的 Node.EventType.TOUCH_END）</summary>
    public class Clickable : MonoBehaviour, IPointerClickHandler
    {
        public System.Action OnClick;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (OnClick != null) OnClick();
        }
    }

    /// <summary>整棵子树置灰（记录原始颜色，可还原）</summary>
    public class Tinter : MonoBehaviour
    {
        private Graphic[] _graphics;
        private Color[] _base;
        private bool _cached;

        private void Cache()
        {
            _graphics = GetComponentsInChildren<Graphic>(true);
            _base = new Color[_graphics.Length];
            for (int i = 0; i < _graphics.Length; i++) _base[i] = _graphics[i].color;
            _cached = true;
        }

        public void SetGray(bool gray)
        {
            if (!_cached) Cache();
            for (int i = 0; i < _graphics.Length; i++)
            {
                if (_graphics[i] == null) continue;
                Color b = _base[i];
                _graphics[i].color = gray
                    ? new Color(b.r * 0.42f, b.g * 0.42f, b.b * 0.42f, b.a)
                    : b;
            }
        }
    }

    public static class C
    {
        public static readonly Color text = new Color32(235, 228, 210, 255);
        public static readonly Color dim = new Color32(160, 150, 130, 255);
        public static readonly Color red = new Color32(230, 80, 70, 255);
        public static readonly Color green = new Color32(120, 220, 120, 255);
        public static readonly Color gold = new Color32(240, 200, 90, 255);
        public static readonly Color blue = new Color32(120, 180, 240, 255);
        public static readonly Color dark = new Color32(20, 16, 14, 230);
        public static readonly Color white = Color.white;
    }

    public static class Ui
    {
        public static readonly Color[] RarityColor =
        {
            new Color32(170, 170, 170, 255),
            new Color32(120, 180, 240, 255),
            new Color32(240, 200, 90, 255),
        };

        public static readonly string[] RarityName = { "常见", "罕见", "稀有" };

        public static readonly Dictionary<Kw, string> KwIcon = new Dictionary<Kw, string>
        {
            { Kw.Guard, "图标_词条_守卫" },
            { Kw.Battlecry, "图标_词条_战吼" },
            { Kw.Deathrattle, "图标_词条_亡语" },
            { Kw.Shield, "图标_词条_圣盾" },
            { Kw.Lifesteal, "图标_词条_吸血" },
            { Kw.Reborn, "图标_词条_复生" },
            { Kw.Windfury, "图标_词条_风怒" },
            { Kw.Fork, "图标_词条_分叉攻击" },
        };

        public static readonly Dictionary<TerrainKind, string> TerrainArt = new Dictionary<TerrainKind, string>
        {
            { TerrainKind.Lava, "战场_地形_熔岩" },
            { TerrainKind.Thorns, "战场_地形_荆棘" },
            { TerrainKind.Holy, "战场_地形_圣光" },
        };

        // P0：角色立绘
        public static readonly string[] P0 =
        {
            "我方_01_松鼠斥候", "我方_02_腐尸鸦", "我方_03_石甲龟", "我方_04_野狼", "我方_05_圣盾甲虫",
            "我方_06_疾风隼", "我方_07_吸血蝠", "我方_08_荆棘熊", "我方_09_双头蛇", "我方_10_幼龙",
            "敌方_11_哥布林杂兵", "敌方_12_石像守卫", "敌方_13_疾风狼", "敌方_14_毒蛛", "敌方_15_恶魔爪牙",
            "敌方_16_BOSS_融合暴君",
        };

        // P1P2：UI / 战场 / 地图 / 图标
        public static readonly string[] P1P2 =
        {
            "UI_回合结束按钮", "UI_面板底板", "UI_通用按钮",
            "地图_标记_当前位置", "地图_地图背景", "地图_节点_BOSS", "地图_节点_起点", "地图_节点_营地", "地图_节点_战斗",
            "服务牌_17_融合催化剂", "服务牌_18_铭刻守卫", "服务牌_19_铭刻吸血", "服务牌_20_熔岩倾泻", "服务牌_21_圣光洗礼",
            "结算_胜利插图", "结算_失败插图",
            "卡背_融合双兽", "卡框_服务牌卡框", "卡框_随从卡框",
            "特效_发光漩涡", "头像_玩家首领",
            "图标_词条_分叉攻击", "图标_词条_风怒", "图标_词条_复生", "图标_词条_圣盾",
            "图标_词条_守卫", "图标_词条_亡语", "图标_词条_吸血", "图标_词条_战吼",
            "图标_费用水晶", "图标_攻击兽爪", "图标_血量红心",
            "图标_意图_BOSS融合", "图标_意图_将部署", "图标_意图_将攻击",
            "营地_营地背景", "战场_背景_BOSS", "战场_背景_普通",
            "战场_地形_荆棘", "战场_地形_熔岩", "战场_地形_圣光", "战场_格子地块",
        };

        // 原画是 24 位无 alpha 的 PNG。只有"纯黑底 / 近黑底"的图标、边框、节点标记、
        // 地形叠加才交给 UIAlphaKeyed 着色器按键控抠底；
        // 其余是整幅手绘插画（人物立绘、服务牌原画、背景、地块），必须保持不透明，
        // 否则画面暗部（约 0.06~0.10 亮度）会被当成背景抠掉，立绘会碎成噪点。
        private static readonly HashSet<string> KeyedArt =
            new HashSet<string>
            {
                // 卡框（中间镂空，靠暗色卡体垫底）
                "卡框_随从卡框", "卡框_服务牌卡框",
                // 数值 / 资源图标
                "图标_费用水晶", "图标_攻击兽爪", "图标_血量红心",
                // 词条图标
                "图标_词条_亡语", "图标_词条_分叉攻击", "图标_词条_吸血", "图标_词条_圣盾",
                "图标_词条_复生", "图标_词条_守卫", "图标_词条_战吼", "图标_词条_风怒",
                // 敌方意图
                "图标_意图_BOSS融合", "图标_意图_将攻击", "图标_意图_将部署",
                // 地图节点（悬浮在黑底圆盘上）
                "地图_节点_BOSS", "地图_节点_战斗", "地图_节点_营地", "地图_节点_起点",
                "地图_标记_当前位置",
                // 特效 / 地形叠加（地形以半透明覆盖在地块上）
                "特效_发光漩涡",
                "战场_地形_熔岩", "战场_地形_荆棘", "战场_地形_圣光",
                // 按钮：图形外圈是黑底
                "UI_回合结束按钮", "UI_通用按钮",
            };

        private static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        private static Font _font;
        private static Material _keyed;

        public static Font Font
        {
            get
            {
                if (_font == null)
                {
                    _font = Font.CreateDynamicFontFromOSFont(
                        new[] { "Microsoft YaHei", "微软雅黑", "SimHei", "黑体", "Noto Sans CJK SC", "PingFang SC", "Arial Unicode MS", "Arial" },
                        42);
                }
                return _font;
            }
        }

        public static Material Keyed
        {
            get
            {
                if (_keyed == null)
                {
                    Shader sh = Shader.Find("CardGame/UIAlphaKeyed");
                    if (sh != null)
                    {
                        _keyed = new Material(sh);
                        _keyed.name = "UIAlphaKeyed (shared)";
                    }
                }
                return _keyed;
            }
        }

        public static Sprite Spr(string name)
        {
            Sprite sp;
            if (_sprites.TryGetValue(name, out sp)) return sp;
            sp = Resources.Load<Sprite>("Art/P0/" + name);
            if (sp == null) sp = Resources.Load<Sprite>("Art/P1P2/" + name);
            if (sp == null) Debug.LogWarning("[美术资源加载失败] " + name);
            _sprites[name] = sp;
            return sp;
        }

        private static bool IsKeyed(string name)
        {
            return KeyedArt.Contains(name);
        }

        // ---------------- 节点工具 ----------------
        public static RectTransform Node(Transform parent, string name = "node", float x = 0, float y = 0)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            go.layer = 5; // UI
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(100f, 100f);
            return rt;
        }

        public static Image Pic(Transform parent, string frameName, float w, float h, float x = 0, float y = 0)
        {
            RectTransform rt = Node(parent, "s_" + frameName, x, y);
            rt.sizeDelta = new Vector2(w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = Spr(frameName);
            img.type = Image.Type.Simple;
            img.raycastTarget = false;
            if (IsKeyed(frameName))
            {
                Material m = Keyed;
                if (m != null) img.material = m;
            }
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color color, float x = 0, float y = 0, bool bold = false)
        {
            RectTransform rt = Node(parent, "label", x, y);
            rt.sizeDelta = new Vector2(600f, size * 1.6f);
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        public static void SetLabel(Text t, string text)
        {
            if (t != null) t.text = text;
        }

        public static Image Box(Transform parent, float w, float h, Color color, float x = 0, float y = 0)
        {
            RectTransform rt = Node(parent, "box", x, y);
            rt.sizeDelta = new Vector2(w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>描边框（对应 mkFrameRect）</summary>
        public static RectTransform Frame(Transform parent, float w, float h, Color color, float thickness = 4f, float x = 0, float y = 0)
        {
            RectTransform root = Node(parent, "frameRect", x, y);
            root.sizeDelta = new Vector2(w, h);
            Box(root, w, thickness, color, 0, h / 2f - thickness / 2f);
            Box(root, w, thickness, color, 0, -h / 2f + thickness / 2f);
            Box(root, thickness, h - thickness * 2f, color, -w / 2f + thickness / 2f, 0);
            Box(root, thickness, h - thickness * 2f, color, w / 2f - thickness / 2f, 0);
            return root;
        }

        public static RectTransform Panel(Transform parent, float w, float h, float x = 0, float y = 0)
        {
            return Pic(parent, "UI_面板底板", w, h, x, y).rectTransform;
        }

        public static Image Btn(Transform parent, string text, float w, float h, System.Action cb, float x = 0, float y = 0, int fontSize = 26)
        {
            Image img = Pic(parent, "UI_通用按钮", w, h, x, y);
            img.name = "btn_" + text;
            Label(img.transform, text, fontSize, new Color32(245, 238, 220, 255), 0, 0, true);
            On(img.gameObject, cb);
            return img;
        }

        /// <summary>全屏点击拦截层（弹窗底）</summary>
        public static Image Blocker(Transform parent, int alpha = 160, System.Action onClick = null)
        {
            Image img = Box(parent, 2400, 1400, new Color(0f, 0f, 0f, alpha / 255f));
            img.name = "blocker";
            img.raycastTarget = true;
            if (onClick != null) On(img.gameObject, onClick);
            return img;
        }

        /// <summary>艺术图：单图直接放；双图（融合体）左右分屏</summary>
        public static RectTransform Art(Transform parent, string[] artIds, float size, float x = 0, float y = 0)
        {
            RectTransform holder = Node(parent, "art", x, y);
            holder.sizeDelta = new Vector2(size, size);
            if (artIds == null || artIds.Length == 0) return holder;

            if (artIds.Length <= 1)
            {
                Pic(holder, artIds[0], size, size);
                return holder;
            }

            float half = size / 2f;
            MakeHalf(holder, artIds[0], -1, size, half);
            MakeHalf(holder, artIds[1], 1, size, half);
            return holder;
        }

        private static void MakeHalf(Transform holder, string art, int dir, float size, float half)
        {
            RectTransform m = Node(holder, "half", dir * half / 2f, 0f);
            m.sizeDelta = new Vector2(half, size);
            m.gameObject.AddComponent<RectMask2D>();
            Pic(m, art, size, size, -dir * half / 2f, 0f);
        }

        // ---------------- 交互 / 视觉状态 ----------------
        public static Clickable On(GameObject go, System.Action cb)
        {
            // Ui.Node 生成的裸节点只有 RectTransform、没有任何 Graphic，
            // 射线检测永远打不中它，挂在它身上的 Clickable 也就收不到事件。
            // 这里补一层全透明 Image 作为点击目标（alpha=0 不影响显示，但 Raycast 有效）。
            Graphic g = go.GetComponent<Graphic>();
            if (g == null)
            {
                Image hit = go.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                g = hit;
            }
            g.raycastTarget = true;
            Clickable c = go.GetComponent<Clickable>();
            if (c == null) c = go.AddComponent<Clickable>();
            c.OnClick = cb;
            return c;
        }

        public static void SetAlpha(Graphic g, float a)
        {
            if (g == null) return;
            Color c = g.color;
            c.a = a;
            g.color = c;
        }

        public static void SetGray(GameObject go, bool gray)
        {
            if (go == null) return;
            Tinter t = go.GetComponent<Tinter>();
            if (t == null) t = go.AddComponent<Tinter>();
            t.SetGray(gray);
        }
    

        /// <summary>两点之间的连线（用于地图路径）</summary>
        public static Image Line(Transform parent, Vector2 a, Vector2 b, float thickness, Color color)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Image img = Box(parent, len, thickness, color, (a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f);
            img.name = "line";
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ang);
            return img;
        }

        /// <summary>立即摘除并销毁全部子节点（避免同帧新旧内容重叠）</summary>
        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                GameObject go = t.GetChild(i).gameObject;
                go.SetActive(false);
                go.transform.SetParent(null, false);
                Object.Destroy(go);
            }
        }
}
}
