using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CardGame.Core;
using UnityEditor;
using UnityEngine;

namespace CardGame.EditorTools
{
    internal sealed class BalanceImportWindow : EditorWindow
    {
        private const string TemplatePath = "参考文档/第一章与共用配置.xlsx";
        private const string ChapterTemplatePath = "参考文档/封灯渡关卡表.xlsx";
        [SerializeField] private string _path;
        private BalanceImportPreview _preview;
        private string _message;
        private MessageType _messageType;
        private Vector2 _scroll;

        [MenuItem("CardGame/数值配置/导入 Excel")]
        private static void Open()
        {
            var window = GetWindow<BalanceImportWindow>("数值配置");
            window.minSize = new Vector2(475, 315);
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("第一章与共用配置", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("保存工作簿后校验。应用会更新整本表中有变化的模块，包括共用数值。重新进入播放模式后生效。", MessageType.Info);
            bool busy = EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling;
            using (new EditorGUI.DisabledScope(busy))
                if (GUILayout.Button("校验项目内的「第一章与共用配置.xlsx」"))
                {
                    _path = Path.GetFullPath(TemplatePath);
                    ValidateWorkbook();
                }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(busy))
                    if (GUILayout.Button("选择其他 Excel…")) PickFile();
                if (GUILayout.Button("显示第一章配置表"))
                    EditorUtility.RevealInFinder(Path.GetFullPath(TemplatePath));
                if (GUILayout.Button("显示封灯渡关卡表"))
                    EditorUtility.RevealInFinder(Path.GetFullPath(ChapterTemplatePath));
            }
            if (!string.IsNullOrEmpty(_path))
                EditorGUILayout.SelectableLabel(_path, EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));

            if (busy) EditorGUILayout.HelpBox("请在 Unity 编辑模式下校验和应用数值。", MessageType.Info);

            using (new EditorGUI.DisabledScope(busy || string.IsNullOrEmpty(_path)))
            {
                if (GUILayout.Button("校验并预览")) ValidateWorkbook();
            }
            if (_preview != null)
            {
                EditorGUILayout.Space();
                foreach (var module in _preview.Modules)
                {
                    string status = module.HasChanges ? "待更新" : "一致";
                    EditorGUILayout.LabelField(module.Label, module.Summary + "   " + status);
                }
                using (new EditorGUI.DisabledScope(busy || !_preview.HasChanges))
                {
                    if (GUILayout.Button("应用数值配置")) ApplyWorkbook();
                }
            }
            if (!string.IsNullOrEmpty(_message))
                EditorGUILayout.HelpBox(_message, _messageType);
            EditorGUILayout.EndScrollView();
        }

        private void PickFile()
        {
            string folder = string.IsNullOrEmpty(_path) ? Path.GetDirectoryName(Path.GetFullPath(TemplatePath)) : Path.GetDirectoryName(_path);
            string selected = EditorUtility.OpenFilePanel("选择策划 Excel", folder, "xlsx");
            if (string.IsNullOrEmpty(selected)) return;
            _path = selected;
            ValidateWorkbook();
        }

        private void ValidateWorkbook()
        {
            _preview = null;
            try
            {
                _preview = BalanceImportPreview.Read(_path);
                _message = _preview.HasChanges ? "校验通过。请确认预览后应用。" : "校验通过。Excel 与当前配置一致。";
                _messageType = MessageType.Info;
            }
            catch (Exception error)
            {
                _message = "校验失败。\n" + error.Message;
                _messageType = MessageType.Error;
            }
        }

        private void ApplyWorkbook()
        {
            try
            {
                var latest = BalanceImportPreview.Read(_path);
                if (!_preview.Matches(latest))
                {
                    _preview = latest;
                    _message = "Excel 或项目配置已更新。请查看新预览后再应用。";
                    _messageType = MessageType.Warning;
                    return;
                }
                latest.Apply();
                _preview = BalanceImportPreview.Read(_path);
                _message = "配置已更新。进入 Play Mode 即可体验新数值。";
                _messageType = MessageType.Info;
            }
            catch (Exception error)
            {
                _preview = null;
                _message = "导入失败。\n" + error.Message;
                _messageType = MessageType.Error;
            }
        }
    }

    internal sealed class BalanceImportPreview
    {
        internal sealed class Module
        {
            public string Path { get; }
            public string Label { get; }
            public string Summary { get; }
            public string Before { get; }
            public string After { get; }
            public bool HasChanges { get; }

            public Module(string file, string label, string summary, object data)
            {
                Path = GameBalance.AssetFolder + "/" + file + ".json";
                Label = label;
                Summary = summary;
                Before = File.Exists(Path) ? File.ReadAllText(Path) : null;
                After = JsonUtility.ToJson(data, true) + "\n";
                if (Before == null)
                    HasChanges = true;
                else
                {
                    try { HasChanges = JsonUtility.ToJson(JsonUtility.FromJson(Before, data.GetType()), true) + "\n" != After; }
                    catch (ArgumentException) { HasChanges = true; }
                }
            }
        }

        public IReadOnlyList<Module> Modules { get; }
        public bool HasChanges => Modules.Any(module => module.HasChanges);
        private BalanceImportPreview(Module[] modules) => Modules = modules;

        public static BalanceImportPreview Read(string path)
        {
            if (!string.Equals(Path.GetExtension(path), ".xlsx", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("请选择 Excel 工作簿（.xlsx）。");
            using var book = new BalanceWorkbook(path);
            bool includeMap = book.HasSheet("地图规则") || book.HasSheet("路线模板") || book.HasSheet("填写指南");
            if (book.HasSheet("章节节点"))
            {
                if (includeMap || book.HasSheet("玩家"))
                    throw new InvalidDataException("第一章与封灯渡请分开导入，避免覆盖同名的遭遇战工作表。");
                ChapterTwo chapter = BalanceWorkbookImport.ReadChapterTwo(book);
                return new BalanceImportPreview(new[]
                {
                    new Module("ChapterTwo", "封灯渡", $"{chapter.nodes.Length} 个节点  ·  {chapter.encounters.Length} 场遭遇", chapter),
                });
            }
            var modules = new List<Module>();
            if (includeMap)
            {
                var map = BalanceWorkbookImport.ReadChapterOneMap(book);
                var active = map.routes.Where(route => route.weight > 0).ToArray();
                int shapes = active.Select(route => route.Forks).Distinct().Count();
                string shapeInfo = shapes == 1 ? "仅一种岔路位置，可连续重复" : $"{shapes} 种岔路布局";
                modules.Add(new Module("ChapterOneMap", "第一章地图",
                    $"启用 {active.Length}/{map.routes.Length} 条  ·  {shapeInfo}", map));
            }
            GameBalance data = BalanceWorkbookImport.Read(book);
            modules.AddRange(new[]
            {
                new Module(GameBalance.PlayerFile, "玩家", $"生命 {data.Player.heroMaxHp}  ·  初始卡组 {data.Player.startingDeck.Length} 张", data.Player),
                new Module(GameBalance.BattleFile, "战斗", $"起手 {data.Battle.openingDraw} 张  ·  能量上限 {data.Battle.energyMax}", data.Battle),
                new Module(GameBalance.CardsFile, "卡牌与奖励", $"{data.Cards.entries.Length} 张卡  ·  战利品 {data.Cards.rewardChoices} 个候选", data.Cards),
                new Module(GameBalance.EnemiesFile, "敌人与遭遇战", $"{data.Enemies.units.Length} 种敌人  ·  {data.Enemies.encounters.Length} 场遭遇", data.Enemies),
                new Module(GameBalance.EventsFile, "事件", $"{data.Events.entries.Length} 个事件", data.Events),
            });
            return new BalanceImportPreview(modules.ToArray());
        }

        public bool Matches(BalanceImportPreview latest) => Modules.Count == latest.Modules.Count && Modules.Zip(latest.Modules,
            (earlier, newer) => earlier.Path == newer.Path && earlier.Before == newer.Before && earlier.After == newer.After).All(match => match);

        public void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在编辑模式下应用数值配置。");
            var changes = Modules.Where(module => module.HasChanges).ToArray();
            if (changes.Length == 0) return;
            Directory.CreateDirectory(GameBalance.AssetFolder);
            string staging = Path.Combine("Library", "BalanceImport-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            var committed = new List<Module>();
            bool preserveStaging = false;
            try
            {
                foreach (Module module in changes)
                {
                    string current = File.Exists(module.Path) ? File.ReadAllText(module.Path) : null;
                    if (current != module.Before)
                        throw new IOException($"配置「{module.Label}」已被修改，请重新校验 Excel。");
                    File.WriteAllText(StagedPath(staging, module), module.After, new UTF8Encoding(false));
                }

                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach (Module module in changes)
                    {
                        string draft = StagedPath(staging, module);
                        if (module.Before == null) File.Move(draft, module.Path);
                        else File.Replace(draft, module.Path, draft + ".backup");
                        committed.Add(module);
                    }
                }
                catch (Exception error)
                {
                    var restoreErrors = new List<string>();
                    foreach (Module module in Enumerable.Reverse(committed))
                    {
                        try
                        {
                            if (module.Before == null) File.Delete(module.Path);
                            else File.Replace(StagedPath(staging, module) + ".backup", module.Path, null);
                        }
                        catch (Exception restoreError)
                        {
                            restoreErrors.Add(module.Label + " " + restoreError.Message);
                        }
                    }
                    if (restoreErrors.Count > 0)
                    {
                        preserveStaging = true;
                        throw new IOException("部分文件无法恢复，备份在 " + staging + "。\n" + string.Join("\n", restoreErrors), error);
                    }
                    throw;
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    GameBalance.Invalidate();
                    ChapterTwo.Invalidate();
                }
            }
            finally
            {
                if (!preserveStaging)
                {
                    foreach (Module module in changes)
                    {
                        string draft = StagedPath(staging, module);
                        File.Delete(draft);
                        File.Delete(draft + ".backup");
                    }
                    Directory.Delete(staging);
                }
            }
        }

        private static string StagedPath(string directory, Module module) =>
            Path.Combine(directory, Path.GetFileName(module.Path));
    }
}
