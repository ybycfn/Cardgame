// 卡牌与单位的可视化构建（对应 Cocos 工程的 CardView.ts）
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    public class CardData
    {
        public string name;
        public int cost;
        public int atk;
        public int hp;
        public Kw[] kws;
        public string[] artIds;
        public CardType type;
        public int rarity;
        public string text;
        public int iid = -1;
    }

    public static class CardView
    {
        // 基准卡尺寸 200x280，scale 控制显示大小
        public const float CardW = 200f;
        public const float CardH = 280f;

        public static CardData InstToData(CardInst c)
        {
            return new CardData
            {
                name = c.name,
                cost = c.cost,
                atk = c.atk,
                hp = c.hp,
                kws = c.kws,
                artIds = c.artIds,
                type = c.type,
                rarity = c.rarity,
                text = c.text,
                iid = c.iid,
            };
        }

        public static RectTransform BuildCard(Transform parent, CardData d, float scale, float x = 0f, float y = 0f)
        {
            RectTransform card = Ui.Node(parent, "card", x, y);
            card.sizeDelta = new Vector2(CardW, CardH);
            card.localScale = new Vector3(scale, scale, 1f);

            // 卡框中间是镂空的（原画黑底被抠掉），先垫一层暗底保证卡面是不透明的
            Ui.Box(card, CardW - 16f, CardH - 16f, C.dark);

            Ui.Art(card, d.artIds, 150f, 0f, 42f);
            Ui.Pic(card, d.type == CardType.Minion ? "卡框_随从卡框" : "卡框_服务牌卡框", CardW, CardH);
            Ui.Frame(card, CardW - 6f, CardH - 6f, Ui.RarityColor[Mathf.Clamp(d.rarity, 0, 2)], 3f);

            // 费用
            Image cost = Ui.Pic(card, "图标_费用水晶", 42f, 42f, -80f, 120f);
            Ui.Label(cost.transform, d.cost.ToString(), 24, Color.white, 0f, 0f, true);

            // 名称
            Ui.Label(card, d.name, 20, C.text, 0f, -48f, true);

            // 词条图标
            Kw[] kws = d.kws ?? new Kw[0];
            for (int i = 0; i < kws.Length; i++)
            {
                float kx = (i - (kws.Length - 1) / 2f) * 34f;
                Ui.Pic(card, Ui.KwIcon[kws[i]], 30f, 30f, kx, -82f);
            }

            if (d.type == CardType.Minion)
            {
                Image a = Ui.Pic(card, "图标_攻击兽爪", 40f, 40f, -70f, -118f);
                Ui.Label(a.transform, d.atk.ToString(), 24, Color.white, 12f, 0f, true);
                Image h = Ui.Pic(card, "图标_血量红心", 40f, 40f, 58f, -118f);
                Ui.Label(h.transform, d.hp.ToString(), 24, Color.white, 12f, 0f, true);
            }
            return card;
        }

        /// <summary>战场单位视图（放进 210x140 的格子）</summary>
        public static RectTransform BuildUnit(Transform parent, Unit u, float x = 0f, float y = 0f)
        {
            RectTransform n = Ui.Node(parent, "unit_" + u.uid, x, y);
            n.sizeDelta = new Vector2(200f, 130f);

            Ui.Art(n, u.artIds, 96f, 0f, 10f);
            Ui.Label(n, u.name, 16, u.side == Side.Player ? C.gold : new Color32(220, 160, 160, 255), 0f, 62f, true);

            // 词条小图标
            List<Kw> shows = new List<Kw>();
            foreach (Kw k in u.kws) if (k != Kw.Shield || u.shieldOn) shows.Add(k);
            for (int i = 0; i < shows.Count; i++)
            {
                float kx = (i - (shows.Count - 1) / 2f) * 24f;
                Ui.Pic(n, Ui.KwIcon[shows[i]], 22f, 22f, kx, -38f);
            }

            Image a = Ui.Pic(n, "图标_攻击兽爪", 34f, 34f, -66f, -48f);
            Text al = Ui.Label(a.transform, u.atk.ToString(), 22, Color.white, 10f, 0f, true);
            al.name = "atkLabel";

            Image h = Ui.Pic(n, "图标_血量红心", 34f, 34f, 52f, -48f);
            Text hl = Ui.Label(h.transform, u.hp.ToString(), 22, u.hp < u.maxHp ? C.red : Color.white, 10f, 0f, true);
            hl.name = "hpLabel";

            return n;
        }

        public static string KwLines(Kw[] kws)
        {
            if (kws == null || kws.Length == 0) return "（无词条）";
            List<string> parts = new List<string>();
            foreach (Kw k in kws) parts.Add("【" + Kws.Name(k) + "】");
            return string.Join(" ", parts.ToArray());
        }
    }
}
