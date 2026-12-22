using System;
using System.IO;
using System.Linq;
using CardGame.Core;
using CardGame.UI;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CardGame.EditorTools
{
    internal static class MidtermDemoEditor
    {
        private const string Demo = "Assets/Scenes/Legacy/MidtermDemo_FengDengDu.unity";
        private const string Wooden = "Assets/Scenes/Legacy/FengDengDu_LampTerrace_WoodenCardsTest.unity";
        private const string Chapter = "Assets/Scenes/ChapterTwoExploration.unity";

        [MenuItem("CardGame/中期演示/打开封灯渡演示")]
        public static void OpenDemo()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(Demo);
        }

        [MenuItem("CardGame/中期演示/从源场景创建演示")]
        public static void CreateDemo()
        {
            if (File.Exists(Demo)) throw new InvalidOperationException("演示场景已经存在，请直接编辑演示场景。");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Scene arena = EditorSceneManager.OpenScene(Wooden, OpenSceneMode.Single);
                Scene exploration = EditorSceneManager.OpenScene(Chapter, OpenSceneMode.Additive);
                SceneManager.SetActiveScene(arena);
                Assemble(arena, exploration);
                EditorSceneManager.CloseScene(exploration, true);
                if (!EditorSceneManager.SaveScene(arena, Demo, true))
                    throw new InvalidOperationException("保存失败 " + Demo);
            }
            finally
            {
                if (!Application.isBatchMode) EditorSceneManager.RestoreSceneManagerSetup(previous);
            }
        }

        private static void Assemble(Scene arena, Scene exploration)
        {
            var preview = Find<FengDengDuBattlePreview>(arena);
            var previewRefs = new SerializedObject(preview);
            var battle = (BattleScreen)previewRefs.FindProperty("_battleScreen").objectReferenceValue;
            var overlays = (OverlayController)previewRefs.FindProperty("_overlays").objectReferenceValue;
            var chapterRefs = new SerializedObject(Find<ChapterTwoManager>(exploration));
            var world = (ChapterWorldView)chapterRefs.FindProperty("_world").objectReferenceValue;
            var player = (ChapterPlayer)chapterRefs.FindProperty("_player").objectReferenceValue;
            var camera = (Camera)chapterRefs.FindProperty("_worldCamera").objectReferenceValue;
            var lamp = world.GetComponentsInChildren<ChapterInteractionPoint>(true)
                .Single(point => point.BattleNode == ChapterTwo.Lamp);

            var stage = new GameObject("旧灯台 · 专用战斗舞台");
            foreach (GameObject root in arena.GetRootGameObjects())
                if (root != stage && (root.GetComponent<Camera>() || root.GetComponent<Battle25DLayout>() ||
                    root.name.StartsWith("0", StringComparison.Ordinal)))
                    root.transform.SetParent(stage.transform, true);

            GameObject host = preview.gameObject;
            Object.DestroyImmediate(preview);
            host.name = "中期演示流程";
            var demo = host.AddComponent<MidtermDemoController>();
            SceneManager.MoveGameObjectToScene(world.gameObject, arena);
            camera.transform.SetParent(null, true);
            SceneManager.MoveGameObjectToScene(camera.gameObject, arena);
            camera.transform.SetParent(world.transform, true);
            camera.orthographicSize = 6.5f;
            if (!camera.GetComponent<AudioListener>()) camera.gameObject.AddComponent<AudioListener>();

            foreach (ChapterInteractionPoint point in world.GetComponentsInChildren<ChapterInteractionPoint>(true))
                Set(new SerializedObject(point), ("_discoveryMarker", null));

            Transform spawn = Marker(world.transform, "演示起点", lamp.transform.position - Vector3.forward * 7f);
            Transform briefing = Marker(world.transform, "伙伴兽牌提示", lamp.transform.position - Vector3.forward * 3.8f);
            var companion = briefing.gameObject.AddComponent<ChapterInteractionPoint>();
            Transform lampVisual = lamp.transform.Find("Watch Lamp Visual");
            if (!lampVisual) throw new InvalidOperationException("旧灯台缺少世界灯台模型。");
            var glow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            glow.name = "备用灯 · 达标后亮起";
            glow.transform.SetParent(lampVisual, false);
            glow.transform.localPosition = Vector3.up * 1.08f;
            glow.transform.localScale = new Vector3(.54f, .29f, .54f);
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.GetComponent<MeshRenderer>().sharedMaterial =
                AssetDatabase.LoadAssetAtPath<Material>("Assets/FengDengDuArt/Materials/Lamp core.mat");
            glow.SetActive(false);
            player.transform.position = spawn.position;
            camera.transform.position = spawn.position - camera.transform.forward * 22f;

            RectTransform canvas = battle.GetComponentInParent<Canvas>(true).transform as RectTransform;
            RectTransform hud = Rect(canvas, "封灯渡 · 探索提示", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            hud.anchorMin = Vector2.zero;
            hud.anchorMax = Vector2.one;
            hud.SetAsFirstSibling();
            RectTransform panelRoot = Rect(hud, "任务面板", new Vector2(0, 1), new Vector2(299, -98), new Vector2(540, 124));
            Image panel = Shade(panelRoot, new Color32(17, 29, 36, 236));
            Label(panelRoot, "封灯渡 · 旧灯台", new Vector2(0, 28), new Vector2(484, 32), 22, C.gold);
            Text objective = Label(panelRoot, "查看伙伴兽牌", new Vector2(0, -18), new Vector2(484, 44), 33, C.text);
            RectTransform status = Rect(hud, "行动提示", new Vector2(0, 0), new Vector2(472, 77), new Vector2(888, 98));
            Shade(status, new Color32(17, 29, 36, 236));
            Text feedback = Label(status, "沿着标记前行", new Vector2(0, 15), new Vector2(836, 34), 24, C.text);
            Label(status, "WASD / 方向键移动  ·  Shift 快走", new Vector2(0, -21), new Vector2(836, 30), 20, C.dim);
            Button interact = Action(hud, "E  ·  查看伙伴", new Vector2(.5f, 0), new Vector2(218, 78), new Vector2(240, 66));
            Button restart = Action(hud, "重开本段", new Vector2(1, 0), new Vector2(-124, 77), new Vector2(180, 58));
            PopupView result = overlays.Result;
            Adjust(result.Illustration.rectTransform, new Vector2(0, 138), new Vector2(268, 268));
            result.Illustration.preserveAspect = true;
            Adjust(result.Title.rectTransform, new Vector2(0, -62), new Vector2(900, 82));
            Adjust(result.Body.rectTransform, new Vector2(0, -155), new Vector2(1120, 64));
            Adjust(result.Hint.rectTransform, new Vector2(0, -224), new Vector2(1120, 66));
            Adjust((RectTransform)result.Actions[0].transform, new Vector2(0, -325), new Vector2(260, 70));

            var art = (Transform)new SerializedObject(player).FindProperty("_art").objectReferenceValue;
            Set(new SerializedObject(demo), ("_configAsset", AssetDatabase.LoadAssetAtPath<TextAsset>(
                    "Assets/Resources/Balance/MidtermFengDengDu.json")), ("_world", world), ("_player", player),
                ("_spawn", spawn), ("_companionPoint", companion), ("_lampPoint", lamp), ("_battleStage", stage),
                ("_litLantern", glow), ("_battleScreen", battle), ("_overlays", overlays), ("_hud", hud.gameObject),
                ("_objective", objective), ("_feedback", feedback), ("_interact", interact),
                ("_interactLabel", interact.GetComponentInChildren<Text>()), ("_restart", restart),
                ("_panel", panel), ("_explorerRenderer", art.GetComponentInChildren<Renderer>()));
            stage.SetActive(false);
            battle.gameObject.SetActive(false);
            interact.gameObject.SetActive(false);
        }

        [MenuItem("CardGame/中期演示/构建独立 Windows 版本")]
        public static void BuildWindows()
        {
            string output = Environment.GetEnvironmentVariable("MIDTERM_BUILD_OUTPUT");
            if (string.IsNullOrWhiteSpace(output))
                output = Path.GetFullPath("Builds/MidtermDemo_FengDengDu/MidtermDemo_FengDengDu.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Demo },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"中期演示构建失败 · {report.summary.result} · {report.summary.totalErrors} 个错误");
            Debug.Log("中期独立演示构建完成 " + report.summary.outputPath);
        }

        private static T Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

        private static void Set(SerializedObject owner, params (string name, Object value)[] fields)
        {
            foreach (var field in fields) owner.FindProperty(field.name).objectReferenceValue = field.value;
            owner.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform Marker(Transform parent, string name, Vector3 position)
        {
            Transform marker = new GameObject(name).transform;
            marker.SetParent(parent);
            marker.position = position;
            return marker;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            Adjust(rect, position, size);
            return rect;
        }

        private static void Adjust(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static Image Shade(RectTransform root, Color color)
        {
            var image = root.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Text Label(Transform parent, string value, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            RectTransform root = Rect(parent, value, new Vector2(.5f, .5f), position, size);
            var text = root.gameObject.AddComponent<Text>();
            text.text = value;
            text.font = Ui.Font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            return text;
        }

        private static Button Action(Transform parent, string value, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform root = Rect(parent, value, anchor, position, size);
            Image face = Shade(root, new Color32(45, 65, 73, 255));
            face.raycastTarget = true;
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            Label(root, value, Vector2.zero, size, 25, C.gold).alignment = TextAnchor.MiddleCenter;
            return button;
        }
    }
}
