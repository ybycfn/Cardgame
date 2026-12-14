using System.Linq;
using CardGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CardGame.EditorTools
{
    [CustomEditor(typeof(GameRoot))]
    public sealed class CardGameSceneInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("展开 GameUI/Screens 编辑界面；GameUI/Popups 编辑弹窗。预览不运行游戏，也不会改存档。", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("预览地图")) Preview("MapScreen");
                if (GUILayout.Button("预览营地")) Preview("CampScreen");
                if (GUILayout.Button("预览战斗")) Preview("BattleScreen");
                EditorGUILayout.EndHorizontal();
                if (GUILayout.Button("检查场景引用")) SceneRefactorValidation.ValidateScene();
            }
        }

        [MenuItem("CardGame/场景/预览地图")]
        public static void PreviewMap() { Preview("MapScreen"); }
        [MenuItem("CardGame/场景/预览营地")]
        public static void PreviewCamp() { Preview("CampScreen"); }
        [MenuItem("CardGame/场景/预览战斗")]
        public static void PreviewBattle() { Preview("BattleScreen"); }

        private static void Preview(string name)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            GameObject canvas = GameObject.Find("GameUI");
            if (!canvas) return;
            Transform screens = canvas.transform.Find("Screens");
            var all = screens.GetComponentsInChildren<Transform>(true).Select(t => (Object)t.gameObject).Distinct().ToArray();
            Undo.RecordObjects(all, "预览游戏界面");
            foreach (Transform screen in screens)
            {
                screen.gameObject.SetActive(screen.name == name);
                foreach (Transform child in screen)
                    if (child.name.StartsWith("EditorPreview_")) child.gameObject.SetActive(true);
            }
            canvas.GetComponentInChildren<OverlayController>(true).CloseAll();
            EditorSceneManager.MarkSceneDirty(canvas.scene);
            Selection.activeGameObject = screens.Find(name).gameObject;
            SceneView view = SceneView.lastActiveSceneView;
            if (view)
            {
                view.in2DMode = true;
                view.Frame(new Bounds(screens.Find(name).position, new Vector3(1920, 1080, 0)), false);
            }
            EditorApplication.QueuePlayerLoopUpdate();
        }
    }

    [CustomEditor(typeof(PopupView))]
    public sealed class PopupViewInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(target)))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("显示弹窗预览")) SetPreview(true);
                if (GUILayout.Button("隐藏弹窗")) SetPreview(false);
                EditorGUILayout.EndHorizontal();
            }
        }

        private void SetPreview(bool show)
        {
            var popup = (PopupView)target;
            Undo.RecordObject(popup.gameObject, "预览弹窗");
            popup.gameObject.SetActive(show);
            EditorSceneManager.MarkSceneDirty(popup.gameObject.scene);
            EditorApplication.QueuePlayerLoopUpdate();
        }
    }
}
