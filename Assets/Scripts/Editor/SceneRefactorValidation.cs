using System;
using System.Linq;
using CardGame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CardGame.EditorTools
{
    public static class SceneRefactorValidation
    {
        [MenuItem("CardGame/场景/检查组件与引用")]
        public static void ValidateScene()
        {
            var roots = EditorSceneManager.GetActiveScene().GetRootGameObjects();
            var components = roots.SelectMany(root => root.GetComponentsInChildren<Component>(true)).ToArray();
            if (components.Any(component => !component)) throw new Exception("场景中有丢失的脚本。");
            bool ferry = components.OfType<ChapterTwoManager>().Any();
            var scripts = components.OfType<MonoBehaviour>().Where(c => c.GetType().Namespace == "CardGame.UI");
            int references = 0;
            foreach (MonoBehaviour script in scripts)
            {
                // PopupView 的通用字段按弹窗用途选填，其他控制器引用必须完整。
                if (script is PopupView) continue;
                var serialized = new SerializedObject(script);
                var property = serialized.GetIterator();
                bool enterChildren = true;
                while (property.NextVisible(enterChildren))
                {
                    enterChildren = true;
                    if (property.propertyPath == "m_Script") continue;
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    if (script is ChapterInteractionPoint && property.propertyPath == "_discoveryMarker" && !property.objectReferenceValue)
                        continue;
                    if (!property.objectReferenceValue) throw new Exception(script.name + " 缺少引用：" + property.propertyPath);
                    references++;
                }
            }
            if (ferry)
            {
                if (components.OfType<ChapterTwoManager>().Count() != 1 ||
                    components.OfType<ChapterWorldView>().Count() != 1 ||
                    components.OfType<ChapterPlayer>().Count() != 1 ||
                    !components.OfType<ChapterInteractionPoint>().Any() ||
                    components.Any(c => c is GameRoot || c is MapScreen || c is CampScreen))
                    throw new Exception("请检查封灯渡的 Manager、场景、角色及交互点。");
            }
            else if (components.OfType<MapNodeView>().Count() != 11) throw new Exception("地图节点数量不正确。");
            if (components.OfType<BattleCellView>().Count() != 12) throw new Exception("战场格子数量不正确。");
            var overlays = components.OfType<OverlayController>().Single();
            if (overlays.Views().Length != 10 || overlays.Views().Any(v => !v)) throw new Exception("弹窗引用不完整。");
            foreach (PopupView popup in overlays.Views())
            {
                if (popup != overlays.Toast && !popup.Blocker) throw new Exception(popup.name + " 缺少遮罩。");
                if (!PrefabUtility.IsPartOfPrefabInstance(popup)) throw new Exception(popup.name + " 未连接 Prefab。");
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { CardGameSceneAuthoring.PrefabFolder, "Assets/Prefabs/ChapterTwo" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab.GetComponentsInChildren<Component>(true).Any(c => !c)) throw new Exception(path + " 存在丢失脚本。");
            }
            Debug.Log($"[场景检查通过] {EditorSceneManager.GetActiveScene().name}，{references} 个组件引用有效。");
        }
    }
}
