// 卡牌与单位的可视化构建（资源名统一走 ArtIds）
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
        public int level;
        public int iid = -1;
    }

    /// <summary>
    /// 扇形手牌里的单张牌：只负责姿态插值。
    /// 基准姿态 = 折在扇形里（带倾角、相互叠压）；
    /// 悬停姿态 = 斜着向上抬起、只收回一点倾角、放大，露出完整卡面。
    /// 它挂在固定不动的命中区上，被抬起的是子节点卡面，
    /// 所以卡面抬起不会把鼠标“甩出”卡片（否则会来回抖动）。
    /// </summary>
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
                text = Rules.FormatCardText(c.text),
                level = c.level,
                iid = c.iid,
            };
        }

        public static CardData FromDef(CardDef d)
        {
            return new CardData
            {
                name = d.name,
                cost = d.cost,
                atk = d.atk,
                hp = d.hp,
                kws = d.kws,
                artIds = new[] { d.art },
                type = d.type,
                rarity = d.rarity,
                text = Rules.FormatCardText(d.text),
                level = 0,
            };
        }

        public static string FrameOf(CardType type)
        {
            if (type == CardType.Minion) return ArtIds.FrameMinion;
            if (type == CardType.Field) return ArtIds.FrameField;
            return ArtIds.FrameSpell;
        }

        public static RectTransform BuildCard(CardPresenter prefab, Transform parent, CardData data,
            float scale, float x = 0, float y = 0)
        {
            CardPresenter view = Object.Instantiate(prefab, parent, false);
            view.gameObject.SetActive(true);
            RectTransform rect = (RectTransform)view.transform;
            rect.anchoredPosition = new Vector2(x, y);
            rect.localScale = new Vector3(scale, scale, 1);
            view.Bind(data);
            return rect;
        }

        public static RectTransform BuildUnit(UnitPresenter prefab, Transform parent, Unit unit, float x = 0, float y = 0)
        {
            UnitPresenter view = Object.Instantiate(prefab, parent, false);
            view.gameObject.SetActive(true);
            RectTransform rect = (RectTransform)view.transform;
            rect.anchoredPosition = new Vector2(x, y);
            view.Bind(unit);
            return rect;
        }

        public static string KeywordSummary(Kw[] kws)
        {
            if (kws == null || kws.Length == 0) return "";
            string first = Kws.Name(kws[0]);
            if (kws.Length == 1) return first;
            return kws.Length == 2 ? first + " " + Kws.Name(kws[1]) : first + " +" + (kws.Length - 1);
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
