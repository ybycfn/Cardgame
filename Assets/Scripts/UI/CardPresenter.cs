using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    /// <summary>Prefab 上的卡面组件；绑定数据时保留美术、排版和尺寸。</summary>
    public sealed class CardPresenter : MonoBehaviour
    {
        public Image Frame;
        public Sprite[] Frames;
        public Image Artwork, MaterialArtwork;
        public GameObject MaterialBadge, CostRoot, AttackRoot, HealthRoot, Selection;
        public Text Name, Cost, Attack, Health, Level, Type, Description;
        public Image[] Keywords;
        public Image[] RarityBorder;
        public string PreviewCardId = "squirrel";

        public void Bind(CardData data)
        {
            gameObject.name = "Card_" + data.name;
            Frame.sprite = Frames[(int)data.type];
            Ui.SetSprite(Artwork, data.artIds != null && data.artIds.Length > 0 ? data.artIds[0] : null);
            bool fused = data.artIds != null && data.artIds.Length > 1;
            MaterialBadge.SetActive(fused);
            if (fused) Ui.SetSprite(MaterialArtwork, data.artIds[1]);
            Name.text = data.name;
            if (Description) Description.text = data.text ?? "";
            Cost.text = data.cost.ToString();
            CostRoot.SetActive(data.cost >= 0);
            Attack.text = data.atk.ToString();
            Health.text = data.hp.ToString();
            bool minion = data.type == CardType.Minion;
            AttackRoot.SetActive(minion);
            HealthRoot.SetActive(minion);
            Type.text = minion ? CardView.KeywordSummary(data.kws)
                : data.type == CardType.Field ? "场地" : "服务牌";
            Level.text = data.level > 0 ? "+" + data.level : "";
            foreach (Image border in RarityBorder)
                border.color = data.rarity > 0 ? Ui.Rarity(data.rarity) : Color.clear;
            foreach (Image keyword in Keywords) keyword.gameObject.SetActive(false);
            Selection.SetActive(false);
        }

        [ContextMenu("预览卡牌数据")]
        public void Preview()
        {
            CardDef definition;
            if (DB.Cards.TryGetValue(PreviewCardId, out definition)) Bind(CardView.FromDef(definition));
        }
    }
}
