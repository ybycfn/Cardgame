using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    /// <summary>战场角色的外观与数值组件，可直接修改 Prefab 子物体。</summary>
    public sealed class UnitPresenter : MonoBehaviour
    {
        public Text Name, Attack, Health;
        public Image ArtworkLeft, ArtworkRight;
        public GameObject RightHalf;
        public Image[] Keywords;
        public string PreviewDefinitionId = "squirrel";
        public Side PreviewSide;

        public void Bind(Unit unit)
        {
            name = "Unit_" + unit.uid + "_" + unit.name;
            Name.text = unit.name;
            Name.color = unit.side == Side.Player ? C.gold : new Color32(220, 160, 160, 255);
            Attack.text = unit.atk.ToString();
            Health.text = Mathf.Max(0, unit.hp).ToString();
            Health.color = unit.hp < unit.maxHp ? C.red : Color.white;
            string[] arts = unit.artIds ?? new string[0];
            bool fused = arts.Length > 1;
            RightHalf.SetActive(fused);
            // 左半遮罩在普通角色上扩展，融合角色显示两张立绘的各半边。
            RectTransform mask = (RectTransform)ArtworkLeft.transform.parent;
            mask.sizeDelta = new Vector2(fused ? 48 : 96, 96);
            mask.anchoredPosition = new Vector2(fused ? -24 : 0, 0);
            ArtworkLeft.rectTransform.anchoredPosition = new Vector2(fused ? 24 : 0, 0);
            Ui.SetSprite(ArtworkLeft, arts.Length > 0 ? arts[0] : null);
            if (fused) Ui.SetSprite(ArtworkRight, arts[1]);
            List<Kw> shown = new List<Kw>();
            foreach (Kw kw in unit.kws) if (kw != Kw.Shield || unit.shieldOn) shown.Add(kw);
            for (int i = 0; i < Keywords.Length; i++)
            {
                Keywords[i].gameObject.SetActive(i < shown.Count);
                if (i < shown.Count) Ui.SetSprite(Keywords[i], Ui.KwIcon(shown[i]));
            }
        }

        [ContextMenu("预览角色数据")]
        public void Preview()
        {
            CardDef d;
            if (!DB.Cards.TryGetValue(PreviewDefinitionId, out d) && !DB.Enemies.TryGetValue(PreviewDefinitionId, out d)) return;
            Bind(new Unit { name = d.name, side = PreviewSide, atk = d.atk, hp = d.hp, maxHp = d.hp,
                kws = d.kws, shieldOn = true, artIds = new[] { d.art } });
        }
    }
}
