// UI 构建工具 + 美术资源加载（资源清单的唯一来源是 CardGame.Core.ArtIds）
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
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
        // 稀有度：常见 / 罕见 / 稀有 / 史诗
        public static readonly Color[] RarityColor =
        {
            new Color32(175, 175, 175, 255),
            new Color32(120, 180, 240, 255),
            new Color32(240, 200, 90, 255),
            new Color32(220, 130, 235, 255),
        };

        public static readonly string[] RarityName = { "常见", "罕见", "稀有", "史诗" };

        public static Color Rarity(int r)
        {
            return RarityColor[Mathf.Clamp(r, 0, RarityColor.Length - 1)];
        }

        public static string RarityText(int r)
        {
            return RarityName[Mathf.Clamp(r, 0, RarityName.Length - 1)];
        }

        // 词条 / 地形 的图标资源名（统一走 ArtIds）
        public static string KwIcon(Kw k) { return ArtIds.KwIcon(k); }
        public static string TerrainArt(TerrainKind k) { return ArtIds.TerrainOverlay(k); }

        private static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        private static Font _font;
        private static Material _keyed;

        public static Font Font
        {
            get
            {
                if (_font == null)
                {
                    _font = Resources.Load<Font>("Fonts/GameFont");
                    if (_font == null) _font = Font.CreateDynamicFontFromOSFont(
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
                    _keyed = Resources.Load<Material>("UI/UIAlphaKeyed");
                    if (_keyed != null) return _keyed;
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

        /// <summary>
        /// 全部美术资源都放在 Assets/Resources/Art/ 下的同一层目录，
        /// 文件名 = ArtIds 里的槽位名。替换素材时用同名 PNG 覆盖即可，代码零改动。
        /// </summary>
        public const string ArtDir = "Art/";
        internal static System.Func<string, Sprite> ArtOverride { get; set; }

        public static Sprite Spr(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            Sprite replacement = ArtOverride?.Invoke(name);
            if (replacement) return replacement;
            Sprite sp;
            if (_sprites.TryGetValue(name, out sp)) return sp;
            sp = Resources.Load<Sprite>(ArtDir + name);
            if (sp == null) Debug.LogWarning("[美术资源缺失] " + ArtDir + name + "（见 菜单 CardGame/美术/导出美术需求清单）");
            _sprites[name] = sp;
            return sp;
        }

        private static bool IsKeyed(string name)
        {
            return ArtIds.Keyed.Contains(name);
        }

        public static void SetLabel(Text t, string text)
        {
            if (t != null) t.text = text;
        }

        // ---------------- 交互 / 视觉状态 ----------------
        public static Button On(GameObject go, System.Action callback)
        {
            Graphic graphic = go.GetComponent<Graphic>();
            if (graphic == null)
            {
                Image hit = go.AddComponent<Image>();
                hit.color = Color.clear;
                graphic = hit;
            }
            graphic.raycastTarget = true;
            Button button = go.GetComponent<Button>();
            if (button == null) button = go.AddComponent<Button>();
            button.targetGraphic = graphic;
            button.transition = Selectable.Transition.None;
            button.onClick.RemoveAllListeners();
            if (callback != null) button.onClick.AddListener(new UnityEngine.Events.UnityAction(callback));
            return button;
        }

        public static void SetSprite(Image image, string artId)
        {
            image.sprite = Spr(artId);
            image.material = !string.IsNullOrEmpty(artId) && IsKeyed(artId) ? Keyed : null;
        }

        public static void SetKeyword(Image badge, Kw kw)
        {
            // 使用短中文词条，复用标签以支持护盾消耗和融合后的刷新。
            Text label = badge.GetComponentInChildren<Text>(true);
            if (!label)
            {
                SetSprite(badge, "UI_随从文字底");
                label = new GameObject("Keyword", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                label.gameObject.layer = badge.gameObject.layer;
                label.transform.SetParent(badge.transform, false);
                label.rectTransform.sizeDelta = badge.rectTransform.sizeDelta;
                label.font = Font;
                label.fontSize = Mathf.RoundToInt(badge.rectTransform.sizeDelta.y * .75f);
                label.alignment = TextAnchor.MiddleCenter;
                label.raycastTarget = false;
            }
            label.text = kw == Kw.Fork ? "分叉" : Kws.Name(kw);
        }

        public static Image Decoration(Transform parent, string id, float x, float y, float width, float height)
        {
            var image = new GameObject(id, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchoredPosition = new Vector2(x, y);
            image.rectTransform.sizeDelta = new Vector2(width, height);
            image.raycastTarget = false;
            SetSprite(image, id);
            return image;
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
