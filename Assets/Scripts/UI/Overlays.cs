// 通用弹层：三选一奖励 / 卡牌详情 / 融合预览 / 结算 / toast（对应 Cocos 工程的 Overlays.ts）
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    public static class Overlays
    {
        public static void ShowRewardOverlay(IApp app, System.Action done)
        {
            RectTransform layer = Ui.Node(app.LayerPopup, "reward");
            Ui.Blocker(layer, 200);
            Ui.Panel(layer, 1100, 700);
            Ui.Label(layer, "战利品 · 三选一", 40, C.gold, 0, 280, true);

            List<CardDef> picks = DB.RollRewards(3);
            for (int i = 0; i < picks.Count; i++)
            {
                CardDef d = picks[i];
                CardData data = new CardData
                {
                    name = d.name,
                    cost = d.cost,
                    atk = d.atk,
                    hp = d.hp,
                    kws = d.kws,
                    artIds = new[] { d.art },
                    type = d.type,
                    rarity = d.rarity,
                    text = d.text,
                };
                RectTransform card = CardView.BuildCard(layer, data, 1.15f, (i - 1) * 320f, 20f);
                Ui.Label(layer, Ui.RarityName[Mathf.Clamp(d.rarity, 0, 2)], 22,
                    Ui.RarityColor[Mathf.Clamp(d.rarity, 0, 2)], (i - 1) * 320f, -160f);
                Ui.On(card.gameObject, () =>
                {
                    app.Run.AddCard(d.id);
                    Object.Destroy(layer.gameObject);
                    if (done != null) done();
                });
            }

            Ui.Btn(layer, "跳过奖励", 180, 60, () =>
            {
                Object.Destroy(layer.gameObject);
                if (done != null) done();
            }, 0, -285);
        }

        public static void ShowCardDetail(IApp app, CardData d)
        {
            RectTransform layer = Ui.Node(app.LayerPopup, "detail");
            Ui.Blocker(layer, 170, () => Object.Destroy(layer.gameObject));
            Ui.Panel(layer, 900, 640);
            CardView.BuildCard(layer, d, 1.5f, -240f, 0f);
            Ui.Label(layer, d.name, 36, C.gold, 160, 240, true);

            if (d.type == CardType.Minion)
                Ui.Label(layer, "费用 " + d.cost + " · 攻击 " + d.atk + " · 血量 " + d.hp, 26, C.text, 160, 180);
            else
                Ui.Label(layer, "费用 " + d.cost + " · 服务牌", 26, C.text, 160, 180);

            float y = 110f;
            Kw[] kws = d.kws ?? new Kw[0];
            foreach (Kw k in kws)
            {
                Ui.Pic(layer, Ui.KwIcon[k], 36, 36, 20, y);
                Ui.Label(layer, "【" + Kws.Name(k) + "】" + Kws.Desc(k), 20, C.text, 230, y);
                y -= 52f;
            }
            if (!string.IsNullOrEmpty(d.text)) Ui.Label(layer, d.text, 20, C.dim, 160, y - 20f);
            Ui.Label(layer, "（点击空白处关闭）", 18, C.dim, 160, -260);
        }

        public static void ShowFuseConfirm(IApp app, FusePreviewData p, System.Action onConfirm, System.Action onCancel)
        {
            RectTransform layer = Ui.Node(app.LayerPopup, "fusePreview");
            Ui.Blocker(layer, 200);
            Ui.Panel(layer, 760, 560);
            Ui.Label(layer, "融 合 预 览", 36, C.gold, 0, 220, true);

            CardData data = new CardData
            {
                name = p.name,
                cost = 0,
                atk = p.atk,
                hp = p.hp,
                kws = p.kws,
                artIds = p.artIds,
                type = CardType.Minion,
                rarity = 2,
                text = string.Empty,
            };
            CardView.BuildCard(layer, data, 1.1f, -180f, -10f);
            Ui.Label(layer, "产物：" + p.name, 28, C.text, 150, 90, true);
            Ui.Label(layer, "攻击 " + p.atk + " / 血量 " + p.hp, 24, C.text, 150, 40);

            List<string> names = new List<string>();
            if (p.kws != null) foreach (Kw k in p.kws) names.Add(Kws.Name(k));
            string kwText = names.Count > 0 ? string.Join("、", names.ToArray()) : "无";
            Ui.Label(layer, "词条：" + kwText, 22, C.blue, 150, -10);
            Ui.Label(layer, p.costText, 22, C.red, 150, -60);

            Ui.Btn(layer, "确认融合", 200, 66, () =>
            {
                Object.Destroy(layer.gameObject);
                if (onConfirm != null) onConfirm();
            }, -130, -210);
            Ui.Btn(layer, "取消", 160, 66, () =>
            {
                Object.Destroy(layer.gameObject);
                if (onCancel != null) onCancel();
            }, 120, -210);
        }

        public static void ShowResultOverlay(IApp app, bool win)
        {
            RectTransform layer = Ui.Node(app.LayerPopup, "result");
            Ui.Blocker(layer, 235);
            Ui.Pic(layer, win ? "结算_胜利插图" : "结算_失败插图", 1080, 720, 0, 60);
            Ui.Label(layer, win ? "旅 途 胜 利" : "英雄倒下了…", 56, win ? C.gold : C.red, 0, -300, true);
            Ui.Label(layer,
                win ? "融合暴君已被击败，你的战队走完了这段旅途。"
                    : "失败不是终点——牌池与经验都会留下（demo 中先重新出发）。",
                24, C.text, 0, -360);
            Ui.Btn(layer, "再来一局", 220, 70, () => app.NewRun(), 0, -440);
        }

        public static void Toast(IApp app, string msg, float y = -260)
        {
            RectTransform layer = Ui.Node(app.LayerPopup, "toast");
            float w = Mathf.Max(300f, msg.Length * 26f + 80f);
            RectTransform bg = Ui.Panel(layer, w, 60, 0, y);
            Ui.Label(bg, msg, 24, C.gold, 0, 0, true);
            Object.Destroy(layer.gameObject, 1.2f);
        }
    }
}
