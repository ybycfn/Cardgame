using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    public sealed class BattleCellView : MonoBehaviour
    {
        [Range(0, 1)] public int Side;
        [Range(0, 2)] public int Lane;
        [Range(0, 1)] public int Row;
        public Button Button;
        public Image LaneTerrain, RowTerrain;
        public BattleScreen Screen;

        public void SelectCell()
        {
            Screen.SelectCell(Side, Lane, Row);
        }
    }
}
