using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    public partial class BattleScreen
    {
        internal int LampScore => _battle?.LampScore ?? 0;

        [SerializeField] private Sprite _objectivePromptSkin;
        private readonly RectTransform[] _lampMarkers = new RectTransform[3];
        private static readonly string[] LampLaneNames = { "左", "中", "右" };

        private string LampLaneList()
        {
            var text = new StringBuilder();
            for (int lane = 0; lane < _lampMarkers.Length; lane++)
            {
                if ((_display.markedLanes & (1 << lane)) == 0) continue;
                if (text.Length != 0) text.Append("、");
                text.Append(LampLaneNames[lane]);
            }
            return text.ToString();
        }

        private string ObjectiveIntent()
        {
            if (_display.markedLanes == 0) return string.Empty;
            if (_battle.HoldingLamp) return $"守灯 · {LampLaneList()}路前排须存活";
            return $"灯咒 · {LampLaneList()}路前排 · 每处空位 −{_display.curseDamage} 生命";
        }

        private void RefreshLampMarkers()
        {
            for (int lane = 0; lane < _lampMarkers.Length; lane++)
            {
                bool marked = (_display.markedLanes & (1 << lane)) != 0;
                bool hasWorldRing = _worldStage && _worldStage.MarkObjective(lane, marked);
                RectTransform marker = _lampMarkers[lane];
                if (!marker && marked) marker = _lampMarkers[lane] = MakeLampMarker();
                if (!marker) continue;
                if (marked)
                    marker.anchoredPosition = CellPos(0, lane, 0) + (hasWorldRing ? new Vector2(108, 4) : new Vector2(0, 43));
                marker.gameObject.SetActive(marked);
            }
        }

        private RectTransform MakeLampMarker()
        {
            var go = new GameObject("灯印预告", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(_unitLayer, false);
            rect.sizeDelta = new Vector2(66, 28);
            Image plate = go.GetComponent<Image>();
            plate.color = new Color32(38, 28, 21, 232);
            plate.raycastTarget = false;
            if (_objectivePromptSkin)
            {
                rect.sizeDelta = new Vector2(76, 32);
                plate.sprite = _objectivePromptSkin;
                plate.type = Image.Type.Sliced;
                plate.pixelsPerUnitMultiplier = 1.6f;
                plate.color = new Color32(157, 139, 128, 255);
            }

            Sprite icon = Resources.Load<Sprite>(Ui.ArtDir + "图标_格位_灯印");
            if (icon)
            {
                var marker = new GameObject("灯印", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                marker.transform.SetParent(rect, false);
                marker.rectTransform.sizeDelta = new Vector2(28, 28);
                marker.sprite = icon;
                marker.color = C.gold;
                marker.preserveAspect = true;
                marker.raycastTarget = false;
            }
            else
            {
                var note = new GameObject("灯印", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                note.transform.SetParent(rect, false);
                note.rectTransform.sizeDelta = rect.sizeDelta;
                note.alignment = TextAnchor.MiddleCenter;
                note.font = Ui.Font;
                note.fontSize = 18;
                note.color = C.gold;
                note.text = _battle.HoldingLamp ? "守灯" : "灯咒";
                note.raycastTarget = false;
            }
            return rect;
        }
    }
}
