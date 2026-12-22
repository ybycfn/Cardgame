using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    /// <summary>独立预备牌展示，不占用战场后排。布局保存在 BattleScreen Prefab。</summary>
    public sealed class IntentCardView : MonoBehaviour
    {
        public Image Portrait;
        public Text Title, Stats, Destination, Health;
        public Image[] Keywords;

        public void Bind(IntentDeploy deploy)
        {
            CardDef card = DB.AnyDef(deploy.defId);
            Title.text = deploy.name;
            Ui.SetSprite(Portrait, deploy.art);
            Stats.text = card?.atk.ToString() ?? "";
            Health.text = card?.hp.ToString() ?? "";
            Destination.text = "优先 " + new[] { "左路", "中路", "右路" }[deploy.lane] + (deploy.row == 0 ? "前排" : "后排");
            Kw[] kws = card != null ? card.kws : new Kw[0];
            for (int i = 0; i < Keywords.Length; i++)
            {
                Keywords[i].gameObject.SetActive(i < kws.Length);
                if (i < kws.Length) Ui.SetKeyword(Keywords[i], kws[i]);
            }
        }
    }
}
