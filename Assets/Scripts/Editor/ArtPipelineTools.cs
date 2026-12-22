// ─────────────────────────────────────────────────────────────
// 美术占位图生成 + 美术需求清单导出（编辑器工具）
//
// 现状：demo 内所有美术资源都是 AI 生成的占位素材，最终要换成正式美术。
// 本工具做三件事：
//   1. 按 CardGame.Core.ArtIds.All 批量生成「带名字的占位图」，
//      保证 demo 里没有空白图，并且一眼能看出这一格该画什么。
//   2. 导出美术需求清单（CSV 给表格工具，Markdown 给人看）。
//   3. 检查哪些槽位还缺图。
//
// 替换素材：把同名 PNG 覆盖到 Assets/Resources/Art/ 下即可，代码零改动
//          （导入设置由 ArtImportPostprocessor 统一处理）。
//
// 注意：编辑器脚本不能引用 System.Drawing（本项目 API 兼容级别是 .NET Standard 2.1），
//      这里用「临时相机 + 世界空间 Canvas + RenderTexture」把文字渲染成纹理。
//      临时物件全部 HideAndDontSave，用完立刻销毁，不会进工程、也不会弄脏场景。
// ─────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CardGame.Core;
using CardGame.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.EditorTools
{
    public static class ArtPipelineTools
    {
        public const string ArtFolder = "Assets/Resources/Art";
        private const string ManifestDir = "参考文档";
        private const string CsvPath = ManifestDir + "/美术需求清单.csv";
        private const string MdPath = ManifestDir + "/美术需求清单.md";

        /// <summary>
        /// 交付文件名 → 槽位名 的别名表。
        /// 美术按自己的工作名交付时，不用先改名也能一键导入；
        /// 键统一按小写比较（本表中的键不含 ASCII 字母，故直接写入即可）。
        /// </summary>
        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>
        {
            { "卡框_服务", "卡框_服务牌" },
            { "按钮_按钮底", "UI_按钮_通用" },
            { "按钮_结束回合", "UI_按钮_回合结束" },
            { "通用弹窗_底板", "UI_面板_底板" },
            { "图标_地图节点_起点", "图标_节点_起点" },
            { "图标_地图节点_普通战斗", "图标_节点_战斗" },
            { "图标_地图节点_精英战斗", "图标_节点_精英" },
            { "图标_地图节点_随机事件", "图标_节点_事件" },
            { "图标_地图节点_营地", "图标_节点_营地" },
            { "图标_地图节点_融合祭坛", "图标_节点_祭坛" },
            { "图标_地图节点_宝箱", "图标_节点_宝箱" },
            { "图标_地图节点_首领", "图标_节点_首领" },
        };

        // ───────────────────────── 菜单 ─────────────────────────

        [MenuItem("CardGame/美术/生成占位图（仅缺失）", false, 10)]
        public static void GenerateMissing() { Generate(false); }

        [MenuItem("CardGame/美术/生成占位图（覆盖全部）", false, 11)]
        public static void GenerateAll() { Generate(true); }

        [MenuItem("CardGame/美术/导出美术需求清单", false, 30)]
        public static void ExportManifest() { WriteManifest(); }

        [MenuItem("CardGame/美术/检查缺失资源", false, 50)]
        public static void CheckMissing() { Report(); }

        [MenuItem("CardGame/美术/导入替换素材（选择文件夹）", false, 40)]
        public static void ImportReplacements()
        {
            string start = Path.GetFullPath(Path.Combine(Application.dataPath, "../"));
            string dir = EditorUtility.OpenFolderPanel("选择美术素材文件夹（按文件名自动匹配槽位）", start, "");
            if (string.IsNullOrEmpty(dir)) return;
            ImportFolder(dir);
        }

        [MenuItem("CardGame/美术/导入替换素材（项目根/美术素材）", false, 41)]
        public static void ImportReplacementsFromDefault()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../美术素材"));
            if (!Directory.Exists(dir))
            {
                Debug.LogWarning("[美术] 默认素材目录不存在：\n  " + dir + "\n请改用菜单「导入替换素材（选择文件夹）」。");
                return;
            }
            ImportFolder(dir);
        }


        // ───────────────────────── 占位图生成 ─────────────────────────

        private static void Generate(bool overwrite)
        {
            Directory.CreateDirectory(ArtFolder);

            List<ArtSlot> todo = new List<ArtSlot>();
            foreach (ArtSlot s in ArtIds.All)
            {
                if (!overwrite && File.Exists(PathOf(s.file))) continue;
                todo.Add(s);
            }
            if (todo.Count == 0)
            {
                Debug.Log("[美术] 没有需要生成的占位图（全部已存在）。");
                return;
            }

            int withText = 0;
            PlaceholderPainter painter = null;
            try
            {
                painter = new PlaceholderPainter();
                foreach (ArtSlot s in todo)
                {
                    int w, h;
                    ParseSize(s.size, out w, out h);
                    bool keyed = ArtIds.Keyed.Contains(s.file);
                    Color bg = keyed ? Color.black : CategoryBg(s.category);

                    bool corner = w > 200 && (keyed || IsBackdrop(s.category));
                    bool noLabel = s.file == ArtIds.BtnCommon || s.file == ArtIds.BtnEndTurn || s.file == ArtIds.PanelBody;
                    bool hasText;
                    Texture2D tex = painter.Paint(bg, s.file, "占位图 · 待替换", corner, noLabel, w, h, out hasText);
                    if (hasText) withText++;

                    byte[] png = tex.EncodeToPNG();
                    UnityEngine.Object.DestroyImmediate(tex);
                    File.WriteAllBytes(PathOf(s.file), png);
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[美术] 生成占位图失败：" + e);
            }
            finally
            {
                if (painter != null) painter.Dispose();
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log(string.Format("[美术] 已生成 {0} 张占位图（{1} 张带文字标注）→ {2}",
                todo.Count, withText, ArtFolder));
            if (withText < todo.Count)
                Debug.LogWarning("[美术] 有 " + (todo.Count - withText) + " 张没能渲染出文字（只有色块 + 指纹），不影响替换流程。");
        }

        // ───────────────────────── 清单导出 ─────────────────────────

        private static void WriteManifest()
        {
            List<string> cats = new List<string>();
            foreach (ArtSlot s in ArtIds.All)
                if (!cats.Contains(s.category)) cats.Add(s.category);

            // —— CSV（带 BOM，Excel 打开中文不乱码）——
            StringBuilder csv = new StringBuilder();
            csv.AppendLine("槽位文件名,分类,建议尺寸,是否抠底,用途与美术要求,当前状态");
            foreach (ArtSlot s in ArtIds.All)
            {
                csv.Append(Esc(s.file)).Append(',')
                   .Append(Esc(s.category)).Append(',')
                   .Append(Esc(s.size)).Append(',')
                   .Append(ArtIds.Keyed.Contains(s.file) ? "是" : "").Append(',')
                   .Append(Esc(s.note)).Append(',')
                   .Append(File.Exists(PathOf(s.file)) ? "占位图" : "缺失")
                   .AppendLine();
            }
            WriteText(CsvPath, csv.ToString());

            // —— Markdown（给人看 / 直接发给美术）——
            StringBuilder md = new StringBuilder();
            md.AppendLine("# 美术需求清单");
            md.AppendLine();
            md.AppendLine("> 本文件由 Unity 菜单 `CardGame/美术/导出美术需求清单` 自动生成，请勿手改。");
            md.AppendLine();
            md.AppendLine("- 槽位总数：**" + ArtIds.All.Length + "** 张（分类：" + string.Join(" / ", cats.ToArray()) + "）");
            md.AppendLine("- 命名规范：`{分类}_{子类}_{名称}`，**全中文、无序号、无空格**");
            md.AppendLine("- 放置目录：`Assets/Resources/Art/`，**单层目录，不要建子文件夹**");
            md.AppendLine("- 替换方式：用**同名 PNG** 覆盖即可，代码和导入设置都不用改");
            md.AppendLine("- 标注「✔」= 需要抠底：请给**纯黑底、不带透明通道**的图，游戏内用亮度键控把黑底抠成透明（发光 / 描边都能保留）");
            md.AppendLine();
            md.AppendLine("## 如何替换素材（一键替换）");
            md.AppendLine();
            md.AppendLine("1. 美术按上表的 **文件名** 交付（png / jpg / psd 都可以），目录结构随意，可以按分类建子文件夹。");
            md.AppendLine("2. 打开 Unity 菜单 `CardGame/美术/导入替换素材（选择文件夹）`，选中交付目录：");
            md.AppendLine("   - 按「文件名 = 槽位名」自动匹配（大小写不敏感），统一落成同名 PNG 覆盖占位图；");
            md.AppendLine("   - 文件名对不上的会被列在 Console 里，不影响其它素材导入；");
            md.AppendLine("   - 也可以先把素材放进 `参考文档/美术素材/`，再用菜单 `CardGame/美术/导入替换素材（参考文档/美术素材）`。");
            md.AppendLine("3. 导入后**不需要改任何代码、也不需要改导入设置**：脚本按 `Resources.Load<Sprite>(\"Art/槽位名\")` 取图。");
            md.AppendLine("4. 换完跑一次 `CardGame/美术/检查缺失资源`：提示「76 个槽位都有图」即全部就位，缺哪张会直接列名字。");
            md.AppendLine();
            md.AppendLine("命名规范小结：`{分类}_{子类}_{名称}`，全中文、不写序号、不写空格、不带尺寸后缀；");
            md.AppendLine("「融合产物」不是独立素材——它复用两张素材，卡面自动「主体立绘 + 左下角素材小图」。");
            md.AppendLine();

            foreach (string cat in cats)
            {
                List<ArtSlot> list = ArtIds.ByCategory(cat);
                md.AppendLine("## " + cat + "（" + list.Count + "）");
                md.AppendLine();
                md.AppendLine("| 文件名 | 建议尺寸 | 抠底 | 用途与美术要求 |");
                md.AppendLine("| --- | --- | :-: | --- |");
                foreach (ArtSlot s in list)
                {
                    md.Append("| `").Append(s.file).Append("` | ").Append(s.size).Append(" | ")
                      .Append(ArtIds.Keyed.Contains(s.file) ? "✔" : "").Append(" | ")
                      .Append(s.note).AppendLine(" |");
                }
                md.AppendLine();
            }
            WriteText(MdPath, md.ToString());

            AssetDatabase.Refresh();
            Debug.Log("[美术] 清单已导出：\n  " + CsvPath + "\n  " + MdPath);
        }

        private static void Report()
        {
            List<string> missing = new List<string>();
            foreach (ArtSlot s in ArtIds.All)
                if (!File.Exists(PathOf(s.file))) missing.Add(s.file);

            if (missing.Count == 0)
                Debug.Log("[美术] 检查通过：" + ArtIds.All.Length + " 个槽位都有图。");
            else
                Debug.LogWarning("[美术] 缺失 " + missing.Count + " / " + ArtIds.All.Length + " 张：\n  "
                    + string.Join("\n  ", missing.ToArray()));
        }

        // ───────────────────────── 小工具 ─────────────────────────
        // 随从12个V2 与旧交付目录有同名原画。合并导入时优先取目录末尾版本号较大的文件，
        // 仅选择旧目录仍可显式回退。版本相同时沿用原先的最后一份。
        private static int DeliveryVersion(string path)
        {
            string folder = Path.GetFileName(Path.GetDirectoryName(path));
            int marker = folder.LastIndexOf("V", StringComparison.OrdinalIgnoreCase);
            return marker >= 0 && int.TryParse(folder.Substring(marker + 1), out int version) ? version : 0;
        }

        private static IEnumerable<string> ReplacementFiles(string dir)
        {
            return Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories)
                .GroupBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                .Select(group => group.OrderBy(DeliveryVersion).Last());
        }

        /// <summary>
        /// 一键替换素材：把 dir（含子目录）下所有图片按「文件名 = 槽位名」复制进 Assets/Resources/Art/ 覆盖占位图。
        /// 支持 png / jpg / tga / bmp 等 Unity 能解码的格式，统一落成同名 PNG；
        /// 槽位名大小写不敏感，文件名对不上的会被列出来提醒（不报错、不中断）。
        /// </summary>
        private static void ImportFolder(string dir)
        {
            Directory.CreateDirectory(ArtFolder);

            Dictionary<string, ArtSlot> slots = new Dictionary<string, ArtSlot>();
            foreach (ArtSlot s in ArtIds.All) slots[s.file.ToLowerInvariant()] = s;

            var files = ReplacementFiles(dir);
            List<string> replaced = new List<string>();
            List<string> unknown = new List<string>();
            List<string> failed = new List<string>();

            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (string f in files)
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".tga" && ext != ".bmp" && ext != ".psd") continue;

                    string key = Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
                    ArtSlot slot;
                    if (!slots.TryGetValue(key, out slot))
                    {
                        string mapped;
                        if (!Aliases.TryGetValue(key, out mapped) || !slots.TryGetValue(mapped.ToLowerInvariant(), out slot))
                        {
                            unknown.Add(Path.GetFileName(f));
                            continue;
                        }
                    }

                    string dest = PathOf(slot.file);
                    if (Path.GetFullPath(f) == Path.GetFullPath(dest)) continue;

                    try
                    {
                        if (ext == ".png") File.Copy(f, dest, true);
                        else WritePng(f, dest);
                        replaced.Add(slot.file);
                    }
                    catch (Exception e) { failed.Add(Path.GetFileName(f) + " → " + e.Message); }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh();
            }

            StringBuilder log = new StringBuilder();
            log.Append("[美术] 替换完成：成功 ").Append(replaced.Count)
               .Append(" 张，未识别 ").Append(unknown.Count).Append(" 个文件，失败 ").Append(failed.Count).Append(" 个。");
            if (replaced.Count > 0) log.Append("\n  已替换：").Append(string.Join("、", replaced.ToArray()));
            if (unknown.Count > 0) log.Append("\n  文件名对不上槽位（已跳过）：").Append(string.Join("、", unknown.ToArray()));
            if (failed.Count > 0) log.Append("\n  失败：").Append(string.Join(" | ", failed.ToArray()));
            if (unknown.Count > 0 || failed.Count > 0) Debug.LogWarning(log.ToString());
            else Debug.Log(log.ToString());

            Report();
        }

        /// <summary>把任意 Unity 能解码的图片重编码成 PNG 落盘（保持尺寸，不缩放）。</summary>
        private static void WritePng(string src, string dest)
        {
            byte[] bytes = File.ReadAllBytes(src);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(tex, bytes))
            {
                UnityEngine.Object.DestroyImmediate(tex);
                throw new Exception("无法解码图片");
            }
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            File.WriteAllBytes(dest, png);
        }



        /// <summary>
        /// 衬底类资源（卡框 / 面板 / 背景 / 战场地块 / 特效）：占位图的名字放左下角小字，
        /// 不挡主体；其他（随从 / 敌人 / 服务牌 / 场地 / 插画）名字居中大字。
        /// </summary>
        private static bool IsBackdrop(string category)
        {
            return category == "卡框" || category == "UI" || category == "背景"
                || category == "战场" || category == "特效";
        }

        private static string PathOf(string file) { return ArtFolder + "/" + file + ".png"; }

        private static void WriteText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, new UTF8Encoding(true));
        }

        private static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.IndexOf(',') < 0 && s.IndexOf('"') < 0 && s.IndexOf('\n') < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        private static void ParseSize(string size, out int w, out int h)
        {
            w = 256; h = 256;
            if (string.IsNullOrEmpty(size)) return;
            string[] parts = size.Split('x');
            if (parts.Length != 2) return;
            int.TryParse(parts[0], out w);
            int.TryParse(parts[1], out h);
            if (w <= 0) w = 256;
            if (h <= 0) h = 256;
        }

        /// <summary>分类底色：不同系统的占位图颜色不同，扫一眼就能区分。</summary>
        private static Color CategoryBg(string category)
        {
            switch (category)
            {
                case "随从": return new Color32(46, 74, 104, 255);
                case "敌人": return new Color32(104, 42, 42, 255);
                case "法术": return new Color32(62, 46, 104, 255);
                case "场地": return new Color32(40, 84, 62, 255);
                case "卡框": return new Color32(26, 26, 30, 255);
                case "图标": return new Color32(30, 30, 36, 255);
                case "UI": return new Color32(44, 40, 36, 255);
                case "背景": return new Color32(28, 32, 42, 255);
                case "战场": return new Color32(40, 36, 32, 255);
                case "特效": return new Color32(32, 30, 42, 255);
                case "插画": return new Color32(52, 44, 60, 255);
            }
            return new Color32(60, 60, 64, 255);
        }
    }

    /// <summary>
    /// 用「临时相机 + 世界空间 Canvas + RenderTexture」把文字画进 Texture2D。
    /// 编辑器脚本用不了 System.Drawing，这是纯 Unity API 的替代方案。
    /// 相机和 Canvas 都开 HideAndDontSave，用完立即销毁。
    /// </summary>
    internal sealed class PlaceholderPainter : IDisposable
    {
        private const int Layer = 31;       // 工程里 8~31 层都是空的，借一层做隔离
        private const float Scale = 0.001f; // 画布缩放：1024 像素 → 1.024 世界单位

        private readonly GameObject _camGO;
        private readonly Camera _cam;
        private readonly GameObject _canvasGO;
        private readonly Text _title;
        private readonly Text _sub;

        public PlaceholderPainter()
        {
            _camGO = new GameObject("~ArtPlaceholderCam");
            _camGO.hideFlags = HideFlags.HideAndDontSave;
            _camGO.layer = Layer;
            _camGO.transform.position = new Vector3(0f, 0f, -10f); // 朝 +Z，画布放原点
            _cam = _camGO.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.orthographic = true;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 100f;
            _cam.cullingMask = 1 << Layer;  // 只看得见自己那层，场景内容不会混进来
            _cam.allowHDR = false;
            _cam.allowMSAA = false;
            _cam.enabled = false;           // 手动 Render，不参与常规渲染

            _canvasGO = new GameObject("~ArtPlaceholderCanvas", typeof(RectTransform));
            _canvasGO.hideFlags = HideFlags.HideAndDontSave;
            _canvasGO.layer = Layer;
            _canvasGO.transform.position = Vector3.zero;
            Canvas canvas = _canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = _cam;

            _title = MakeText("title", 0.16f, 0.86f, 96);
            _sub = MakeText("sub", 0.03f, 0.15f, 40);
        }

        private Text MakeText(string name, float anchorY0, float anchorY1, int maxSize)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.hideFlags = HideFlags.HideAndDontSave;
            go.layer = Layer;

            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(_canvasGO.transform, false);
            rt.anchorMin = new Vector2(0.06f, anchorY0);
            rt.anchorMax = new Vector2(0.94f, anchorY1);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Text t = go.AddComponent<Text>();
            t.font = Ui.Font;                 // 和游戏内同一套字体（微软雅黑）
            t.fontSize = maxSize;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 11;
            t.resizeTextMaxSize = maxSize;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>渲染一张 w×h 的占位图。<paramref name="hasText"/> 为 false 表示文字没画上去（只剩底色 + 指纹）。</summary>
        public Texture2D Paint(Color bg, string title, string sub, bool corner, bool noLabel, int w, int h, out bool hasText)
        {
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            try
            {
                _cam.backgroundColor = bg;
                _cam.targetTexture = rt;
                _cam.orthographicSize = 0.5f * h * Scale;

                RectTransform crt = (RectTransform)_canvasGO.transform;
                crt.sizeDelta = new Vector2(w, h);
                _canvasGO.transform.localScale = Vector3.one * Scale;

                _title.color = BrightOn(bg);
                _title.text = title;
                // 小图（图标 / 卡框）放不下副标题，只留主标题
                LayoutTitle(corner, w, h);
                if (noLabel) _title.text = "";
                bool roomForSub = !corner && !noLabel && Mathf.Min(w, h) >= 256;
                _sub.text = roomForSub ? sub : "";
                _sub.color = new Color(_title.color.r, _title.color.g, _title.color.b, 0.6f);

                Canvas.ForceUpdateCanvases();
                _cam.Render();

                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
                tex.Apply();

                hasText = HasDetail(tex);
                Decorate(tex, w, h, title);
                return tex;
            }
            finally
            {
                _cam.targetTexture = null;
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        public void Dispose()
        {
            if (_canvasGO != null) UnityEngine.Object.DestroyImmediate(_canvasGO);
            if (_camGO != null) UnityEngine.Object.DestroyImmediate(_camGO);
        }

        private void LayoutTitle(bool corner, int w, int h)
        {
            RectTransform rt = (RectTransform)_title.transform;
            if (corner)
            {
                rt.anchorMin = new Vector2(0.05f, 0.05f);
                rt.anchorMax = new Vector2(0.95f, 0.22f);
                _title.alignment = TextAnchor.MiddleLeft;
                _title.resizeTextMaxSize = Mathf.Clamp(w / 26, 14, 40);
            }
            else
            {
                rt.anchorMin = new Vector2(0.06f, 0.16f);
                rt.anchorMax = new Vector2(0.94f, 0.86f);
                _title.alignment = TextAnchor.MiddleCenter;
                _title.resizeTextMaxSize = 96;
            }
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Color BrightOn(Color bg)
        {
            float luma = 0.299f * bg.r + 0.587f * bg.g + 0.114f * bg.b;
            return luma < 0.5f ? new Color(1f, 0.96f, 0.88f, 1f) : new Color(0.10f, 0.09f, 0.08f, 1f);
        }

        /// <summary>底色之外是否还有别的颜色（判断文字有没有真的渲染出来）。</summary>
        private static bool HasDetail(Texture2D tex)
        {
            Color32[] px = tex.GetPixels32();
            if (px.Length == 0) return false;
            Color32 first = px[0];
            int step = Mathf.Max(1, px.Length / 4096);
            for (int i = 0; i < px.Length; i += step)
            {
                Color32 c = px[i];
                if (Mathf.Abs(c.r - first.r) + Mathf.Abs(c.g - first.g) + Mathf.Abs(c.b - first.b) > 12) return true;
            }
            return false;
        }

        /// <summary>
        /// 给占位图加「边框 + 指纹色块」：即使文字渲染失败，图也不会是一块纯色。
        /// 指纹取自槽位名的哈希，同一槽位每次生成都一样，不同槽位各不相同。
        /// </summary>
        private static void Decorate(Texture2D tex, int w, int h, string slot)
        {
            Color32[] px = tex.GetPixels32();
            int t = Mathf.Max(2, Mathf.Min(w, h) / 128);
            Color32 edge = new Color32(235, 235, 245, 255);

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (x < t || y < t || x >= w - t || y >= h - t) px[row + x] = edge;
                }
            }

            Color32[] palette =
            {
                new Color32(255, 90, 76, 255),
                new Color32(255, 204, 64, 255),
                new Color32(102, 217, 255, 255),
                new Color32(153, 255, 128, 255),
                new Color32(217, 128, 255, 255),
                new Color32(255, 255, 255, 255),
            };

            int bars = 6;
            int bw = Mathf.Max(3, w / 40);
            int bh = Mathf.Max(3, h / 10);
            int seed = string.IsNullOrEmpty(slot) ? 0 : slot.GetHashCode();
            for (int i = 0; i < bars; i++)
            {
                seed = unchecked(seed * 1103515245 + 12345);
                int c = Mathf.Abs(seed >> 16) % palette.Length;
                int x0 = w - t - (bars - i) * (bw + 2) - 2;
                int y0 = h - t - bh - 2;
                for (int y = Mathf.Max(t, y0); y < y0 + bh && y < h - t; y++)
                    for (int x = Mathf.Max(t, x0); x < x0 + bw && x < w - t; x++)
                        px[y * w + x] = palette[c];
            }

            tex.SetPixels32(px);
            tex.Apply();
        }
    }
}
