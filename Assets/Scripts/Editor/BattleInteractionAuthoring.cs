using System;
using System.Collections.Generic;
using CardGame.Core;
using CardGame.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.EditorTools
{
    /// <summary>只增量升级战斗 Prefab，保留现有场景、角色、美术与按钮绑定。</summary>
    public static class BattleInteractionAuthoring
    {
        [MenuItem("CardGame/交互/升级战斗反馈与预备区")]
        public static void Apply()
        {
            const string path = "Assets/Prefabs/CardGame/UI/BattleScreen.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try { Upgrade(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("[交互升级] 已保存战斗 Prefab：预备牌、连续出牌与 11 类短音效。");
        }

        public static void Upgrade(GameObject root)
        {
            UpgradeHighlight();
            BattleScreen screen = root.GetComponent<BattleScreen>();
            BattleFeedback audio = root.GetComponent<BattleFeedback>();
            if (!audio) audio = root.AddComponent<BattleFeedback>();
            AudioSource source = root.GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            foreach (string cue in new[] { "Hover", "Select", "Cancel", "Draw", "Land", "Hit", "Death", "Fuse", "EndTurn", "Denied", "Shield" })
            {
                var field = typeof(BattleFeedback).GetField(cue);
                if (field.GetValue(audio) == null) field.SetValue(audio, Resources.Load<AudioClip>("Audio/Battle/" + cue));
            }
            Set(screen, "_feedback", audio);
            SerializedObject settings = new SerializedObject(screen);
            settings.FindProperty("HandBaseY").floatValue = -390f;
            settings.ApplyModifiedPropertiesWithoutUndo();

            Text selectionHint = root.transform.Find("SelectionHint").GetComponent<Text>();
            selectionHint.rectTransform.anchoredPosition = new Vector2(0, 85);
            selectionHint.rectTransform.sizeDelta = new Vector2(700, 28);
            selectionHint.fontSize = 18;
            selectionHint.horizontalOverflow = HorizontalWrapMode.Wrap;
            selectionHint.verticalOverflow = VerticalWrapMode.Truncate;
            Transform hintSurface = root.transform.Find("SelectionHintSurface");
            if (!hintSurface)
            {
                Image surface = UiAuthoring.Box(root.transform, 720, 36, new Color(0.025f, 0.02f, 0.04f, 0.75f), 0, 85);
                surface.name = "SelectionHintSurface";
                surface.transform.SetSiblingIndex(selectionHint.transform.GetSiblingIndex());
                hintSurface = surface.transform;
            }
            ((RectTransform)hintSurface).anchoredPosition = new Vector2(0, 85);
            ((RectTransform)hintSurface).sizeDelta = new Vector2(720, 36);
            selectionHint.transform.SetAsLastSibling();

            Transform intent = root.transform.Find("HUD/EnemyIntent");
            if (!intent) throw new InvalidOperationException("EnemyIntent panel is missing");
            Text title = intent.Find("Title").GetComponent<Text>();
            title.text = "下回合增援 · 点击查看";
            title.fontSize = 21;
            for (int i = 0; i < 5; i++)
            {
                intent.Find("Line_" + i).gameObject.SetActive(false);
                intent.Find("Icon_" + i).gameObject.SetActive(false);
            }
            Transform container = intent.Find("QueuedCards");
            var cards = new List<IntentCardView>();
            if (!container)
            {
                container = UiAuthoring.Node(intent, "QueuedCards", 0, 0);
                for (int i = 0; i < 3; i++)
                {
                    Image tile = UiAuthoring.Box(container, 132, 166, new Color(0.10f, 0.09f, 0.15f, 0.82f), (i-1)*145f, 0);
                    tile.name = "QueuedCard_" + i;
                    UiAuthoring.Frame(tile.transform, 132, 166, new Color(0.65f, 0.49f, 0.34f, 0.75f), 1.5f);
                    var card = tile.gameObject.AddComponent<IntentCardView>();
                    card.Destination = Label(tile.transform, "Destination", "优先 左路前排", 14, C.dim, 64);
                    card.Portrait = UiAuthoring.Pic(tile.transform, ArtIds.IntentDeploy, 66, 66, 0, 14);
                    card.Portrait.name = "Portrait";
                    card.Title = Label(tile.transform, "Name", "敌方随从", 15, C.text, -33);
                    card.Stats = Label(tile.transform, "Stats", "攻 1   血 1", 16, C.gold, -54);
                    card.Keywords = new Image[3];
                    for (int k = 0; k < 3; k++)
                    {
                        card.Keywords[k] = UiAuthoring.Pic(tile.transform, ArtIds.IntentAttack, 17, 17, (k-1)*23, -75);
                        card.Keywords[k].name = "Keyword_" + k;
                        card.Keywords[k].gameObject.SetActive(false);
                    }
                    cards.Add(card);
                }
            }
            else cards.AddRange(container.GetComponentsInChildren<IntentCardView>(true));
            Text summary;
            Transform existing = intent.Find("QueueSummary");
            if (existing) summary = existing.GetComponent<Text>();
            else
            {
                summary = UiAuthoring.Label(intent, "增援尚未入场 · 占用时顺延", 15, C.dim, 0, -108);
                summary.name = "QueueSummary";
                summary.rectTransform.sizeDelta = new Vector2(430, 38);
                summary.horizontalOverflow = HorizontalWrapMode.Wrap;
                summary.verticalOverflow = VerticalWrapMode.Truncate;
            }
            Set(screen, "_intentSummary", summary);
            SerializedObject serialized = new SerializedObject(screen);
            SerializedProperty array = serialized.FindProperty("_intentCards");
            array.arraySize = cards.Count;
            for (int i = 0; i < cards.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = cards[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Text endLabel = root.transform.Find("HUD/EndTurn/Label").GetComponent<Text>();
            endLabel.text = "结束回合 [空格]";
            endLabel.fontSize = 18;
            var info = root.transform.Find("HUD/Information");
            string[] tips = { "点手牌拿起，再点发光空格落牌", "再次点击已选牌 / 右键 / Esc 取消", "空闲时右键手牌查看详情", "点我方随从，选择相邻素材融合", "增援牌尚未入场；占用时顺延" };
            for (int i = 0; i < tips.Length; i++) info.Find("Line_" + i).GetComponent<Text>().text = tips[i];
            EditorUtility.SetDirty(screen);
        }

        private static void UpgradeHighlight()
        {
            const string path = "Assets/Prefabs/CardGame/Effects/CellHighlight.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (!root.GetComponent<CanvasGroup>()) root.AddComponent<CanvasGroup>();
                Image fill = root.GetComponent<Image>();
                fill.color = new Color(C.gold.r, C.gold.g, C.gold.b, 0.06f);
                if (!root.transform.Find("Border"))
                {
                    RectTransform rect = (RectTransform)root.transform;
                    RectTransform border = UiAuthoring.Frame(root.transform, rect.sizeDelta.x, rect.sizeDelta.y, C.gold, 2.5f);
                    border.name = "Border";
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static Text Label(Transform parent, string name, string value, int size, Color color, float y)
        {
            Text label = UiAuthoring.Label(parent, value, size, color, 0, y);
            label.name = name;
            label.rectTransform.sizeDelta = new Vector2(126, 26);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 11;
            label.resizeTextMaxSize = size;
            return label;
        }

        private static void Set(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
