using System;
using CardGame.UI;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CardGame.EditorTools
{
    /// <summary>迁移的最后一步：保存可在 Inspector 中查看、修改的按钮事件与布局组件。</summary>
    public static class CardGamePrefabBindings
    {
        public static void Apply()
        {
            Edit("UI/MapScreen", root =>
            {
                var screen = root.GetComponent<MapScreen>();
                foreach (MapNodeView node in root.GetComponentsInChildren<MapNodeView>(true)) Bind(node.Button, node.EnterNode);
                Bind(root.transform.Find("StatusBar/ViewDeck").GetComponent<Button>(), screen.ShowDeck);
                root.transform.Find("StatusBar/DeckCount").GetComponent<Text>().text = "卡组 10/" + CardGame.Core.Rules.DeckMax + " 张";
            });
            Edit("UI/CampScreen", root =>
            {
                var screen = root.GetComponent<CampScreen>();
                Bind(root.transform.Find("Heal").GetComponent<Button>(), screen.Heal);
                Bind(root.transform.Find("Fuse").GetComponent<Button>(), screen.SelectFuse);
                Bind(root.transform.Find("Upgrade").GetComponent<Button>(), screen.SelectUpgrade);
                Bind(root.transform.Find("Leave").GetComponent<Button>(), screen.Leave);
            });
            Edit("UI/BattleScreen", root =>
            {
                var screen = root.GetComponent<BattleScreen>();
                foreach (BattleCellView cell in root.GetComponentsInChildren<BattleCellView>(true))
                {
                    cell.Screen = screen;
                    Bind(cell.Button, cell.SelectCell);
                }
                Bind(root.transform.Find("HUD/EndTurn").GetComponent<Button>(), screen.EndTurn);
                Bind(root.transform.Find("CancelSelectionSurface").GetComponent<Button>(), screen.SelectBattleBackdrop);
                BattleInteractionAuthoring.Upgrade(root);
            });
            Edit("UI/Card", root => ArrangeKeywords(root.transform, root.GetComponent<CardPresenter>().Keywords, -82, 26));
            Edit("Characters/BattleUnit", root => ArrangeKeywords(root.transform, root.GetComponent<UnitPresenter>().Keywords, -32, 20));
            AssetDatabase.SaveAssets();
        }

        private static void ArrangeKeywords(Transform parent, Image[] images, float y, float size)
        {
            Transform container = parent.Find("Keywords");
            if (!container)
            {
                var rect = new GameObject("Keywords", typeof(RectTransform)).GetComponent<RectTransform>();
                rect.gameObject.layer = 5;
                rect.SetParent(parent, false);
                rect.anchoredPosition = new Vector2(0, y);
                rect.sizeDelta = new Vector2(190, size);
                container = rect;
            }
            var layout = container.GetComponent<HorizontalLayoutGroup>();
            if (!layout) layout = container.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.spacing = 4;
            foreach (Image image in images)
            {
                image.transform.SetParent(container, false);
                image.rectTransform.sizeDelta = new Vector2(size, size);
            }
        }

        public static void Bind(Button button, UnityAction callback)
        {
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(button.onClick, i);
            UnityEventTools.AddPersistentListener(button.onClick, callback);
            EditorUtility.SetDirty(button);
        }

        private static void Edit(string relative, Action<GameObject> edit)
        {
            string path = CardGameSceneAuthoring.PrefabFolder + "/" + relative + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try { edit(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
