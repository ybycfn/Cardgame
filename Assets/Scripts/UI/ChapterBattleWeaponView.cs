using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    public sealed class ChapterBattleWeaponView : MonoBehaviour
    {
        [SerializeField] private Text _label;
        [SerializeField] private Button[] _lanes;

        internal void Bind(BattleScreen screen)
        {
            for (int lane = 0; lane < _lanes.Length; lane++)
            {
                int index = lane;
                _lanes[lane].onClick.AddListener(() => screen.ShiftFerryLane(index));
            }
        }

        internal void Present(Battle battle, bool idle)
        {
            bool visible = battle.Weapon != ChapterWeapon.None;
            gameObject.SetActive(visible);
            if (!visible) return;

            bool lamp = battle.Weapon == ChapterWeapon.FerryLamp;
            string readyLamp = battle.IsShrineTrial ? "借用引渡灯 · 交换前后排" : "引渡灯 · 选择一路换位";
            _label.text = lamp
                ? (battle.WeaponReady ? readyLamp : "引渡灯 · 本回合已使用")
                : (battle.WeaponReady ? "断潮钩 · 同排隔格可融合" : "断潮钩 · 本场已使用");
            for (int lane = 0; lane < _lanes.Length; lane++)
            {
                Button button = _lanes[lane];
                button.gameObject.SetActive(lamp);
                button.interactable = lamp && idle && battle.CanShiftFerryLane(lane);
                button.targetGraphic.color = battle.IsShrineTrial && lane == 1 && button.interactable
                    ? new Color32(121, 80, 40, 255) : ChapterWorldUi.Control;
            }
        }
    }
}
