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
        public Text Name, Cost, Attack, Health, Level, Type;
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
            Cost.text = data.cost.ToString();
            CostRoot.SetActive(data.cost >= 0);
            Attack.text = data.atk.ToString();
            Health.text = data.hp.ToString();
            bool minion = data.type == CardType.Minion;
            AttackRoot.SetActive(minion);
            HealthRoot.SetActive(minion);
            Type.gameObject.SetActive(!minion);
            Type.text = data.type == CardType.Field ? "场地" : "服务牌";
            Level.text = data.level > 0 ? "+" + data.level : "";
            foreach (Image border in RarityBorder) border.color = Ui.Rarity(data.rarity);
            Kw[] kws = data.kws ?? new Kw[0];
            for (int i = 0; i < Keywords.Length; i++)
            {
                Keywords[i].gameObject.SetActive(i < kws.Length);
                if (i < kws.Length) Ui.SetSprite(Keywords[i], Ui.KwIcon(kws[i]));
            }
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
