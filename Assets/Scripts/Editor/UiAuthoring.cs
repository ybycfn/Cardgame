// 仅供编辑器制作资源使用；运行时通过场景引用与 Prefab 工作。
using CardGame.Core;
using CardGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.EditorTools
{
    public static class UiAuthoring
    {
        private static Font Font { get { return Ui.Font; } }
        private static Material Keyed { get { return Ui.Keyed; } }
        private static Sprite Spr(string id) { return Ui.Spr(id); }
        private static bool IsKeyed(string id) { return ArtIds.Keyed.Contains(id); }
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
            return Pic(parent, ArtIds.PanelBody, w, h, x, y).rectTransform;
        }

        public static Image Btn(Transform parent, string text, float w, float h, System.Action cb, float x = 0, float y = 0, int fontSize = 26)
        {
            Image img = Pic(parent, ArtIds.BtnCommon, w, h, x, y);
            img.name = "btn_" + text;
            Text t = Label(img.transform, text, fontSize, new Color32(245, 238, 220, 255), 0, 0, true);
            // 按钮文字限制在按钮内部并自动换行 / 缩放，避免长文案溢出按钮
            RectTransform lrt = (RectTransform)t.transform;
            lrt.sizeDelta = new Vector2(w - 28f, h - 10f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(10, fontSize - 10);
            t.resizeTextMaxSize = fontSize;
            Ui.On(img.gameObject, cb);
            return img;
        }

        /// <summary>次级按钮（查看 / 取消 / 关闭 / 跳过 / 离开类）：通用按钮底图 + 浅色文字</summary>
        public static Image BtnSecondary(Transform parent, string text, float w, float h, System.Action cb, float x = 0, float y = 0, int fontSize = 22)
        {
            Image img = Pic(parent, ArtIds.BtnSecondary, w, h, x, y);
            img.name = "btn2_" + text;
            Text t = Label(img.transform, text, fontSize, new Color32(226, 232, 245, 255), 0, 0, true);
            RectTransform lrt = (RectTransform)t.transform;
            lrt.sizeDelta = new Vector2(w - 24f, h - 8f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(10, fontSize - 8);
            t.resizeTextMaxSize = fontSize;
            Ui.On(img.gameObject, cb);
            return img;
        }

        /// <summary>全屏点击拦截层（弹窗底）</summary>
        public static Image Blocker(Transform parent, int alpha = 160, System.Action onClick = null)
        {
            Image img = Box(parent, 2400, 1400, new Color(0f, 0f, 0f, alpha / 255f));
            img.name = "blocker";
            img.raycastTarget = true;
            if (onClick != null) Ui.On(img.gameObject, onClick);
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

        /// <summary>卡牌立绘（SSOT 4.3 表现）：主体立绘铺满，左下角叠一张「融合素材」小图。
        /// 单图卡牌等价于直接放一张图，融合产物才会多出角标。</summary>
        public static RectTransform ArtWithMaterial(Transform parent, string[] artIds, float size, float x = 0, float y = 0)
        {
            RectTransform holder = Node(parent, "art", x, y);
            holder.sizeDelta = new Vector2(size, size);
            if (artIds == null || artIds.Length == 0) return holder;

            Pic(holder, artIds[0], size, size);
            if (artIds.Length > 1)
            {
                float thumb = size * 0.40f;
                float ex = -size / 2f + thumb / 2f + 3f;
                float ey = -size / 2f + thumb / 2f + 3f;
                Image bg = Box(holder, thumb + 6f, thumb + 6f, new Color(0f, 0f, 0f, 0.8f), ex, ey);
                Pic(bg.transform, artIds[1], thumb, thumb);
            }
            return holder;
        }

        private static void MakeHalf(Transform holder, string art, int dir, float size, float half)
        {
            RectTransform m = Node(holder, "half", dir * half / 2f, 0f);
            m.sizeDelta = new Vector2(half, size);
            m.gameObject.AddComponent<RectMask2D>();
            Pic(m, art, size, size, -dir * half / 2f, 0f);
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

    }
}
