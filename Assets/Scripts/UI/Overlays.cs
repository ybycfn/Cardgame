using System;
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;

namespace CardGame.UI
{
    // 固定弹窗使用场景实例，只有卡组列表等数据项实例化 Prefab。
    public static partial class Overlays
    {
        public static void ShowRewardOverlay(IApp app, Action done)
        {
            ShowCardPicks(app, "战利品", Content.NormalRewards(), done);
        }

        public static void ShowEliteRewardOverlay(IApp app, Action done)
        {
            ShowCardPicks(app, "精英战利品", Content.EliteRewards(), done);
        }

        private static void ShowCardPicks(IApp app, string title, List<CardDef> picks, Action done)
        {
            PopupView view = app.Overlays.Reward;
            view.Title.text = picks.Count > 1 ? $"{title} · {picks.Count} 选 1" : title;
            view.Hint.text = picks.Count == 0 ? "牌库已满或没有可选牌。" : "点击一张牌加入卡组";
            for (int i = 0; i < view.Cards.Length; i++)
            {
                bool visible = i < picks.Count;
                view.Cards[i].gameObject.SetActive(visible);
                view.CardCaptions[i].gameObject.SetActive(visible);
                if (!visible) continue;
                CardDef definition = picks[i];
                view.Cards[i].Bind(CardView.FromDef(definition));
                view.CardCaptions[i].text = Ui.RarityText(definition.rarity);
                view.CardCaptions[i].color = Ui.Rarity(definition.rarity);
                Ui.On(view.Cards[i].gameObject, () =>
                {
                    if (!app.Run.AddCard(definition.id)) { Toast(app, "卡组已满（上限 " + Rules.DeckMax + " 张）"); return; }
                    view.Close();
                    done?.Invoke();
                    Toast(app, "获得「" + definition.name + "」");
                });
            }
            view.BindAction(0, () => { view.Close(); done?.Invoke(); });
            view.Open();
        }

        public static void ShowEventOverlay(IApp app, Action done)
        {
            EventDef definition = Content.PickEvent(app.Run);
            if (definition == null) { done?.Invoke(); return; }
            PopupView view = app.Overlays.Event;
            view.Title.text = definition.title;
            view.Body.text = definition.text;
            Ui.SetSprite(view.Illustration, definition.art);
            for (int i = 0; i < view.Actions.Length; i++)
            {
                int index = i;
                view.Actions[i].gameObject.SetActive(i < definition.options.Length);
                if (i >= definition.options.Length) continue;
                view.BindAction(i, () =>
                {
                    view.Close();
                    PopupView result = app.Overlays.EventResult;
                    result.Title.text = definition.title;
                    result.Body.text = Content.ApplyEvent(app.Run, definition, index);
                    result.BindAction(0, () => { result.Close(); done?.Invoke(); });
                    result.Open();
                }, definition.options[i].Format(definition.options[i].label));
            }
            view.Open();
        }

        public static void ShowChestOverlay(IApp app, Action done)
        {
            PopupView view = app.Overlays.Chest;
            CardDef definition = Content.OpenChest(app.Run);
            view.Cards[0].gameObject.SetActive(definition != null);
            view.Hint.text = definition != null ? Ui.RarityText(definition.rarity) : "";
            if (definition != null)
            {
                CardData data = CardView.FromDef(definition);
                view.Body.text = "你获得了「" + definition.name + "」";
                view.Cards[0].Bind(data);
                Ui.On(view.Cards[0].gameObject, () => ShowCardDetail(app, data));
                view.Hint.color = Ui.Rarity(definition.rarity);
            }
            else view.Body.text = "卡组已满（上限 " + Rules.DeckMax + " 张），宝箱里的牌散落一地。";
            view.BindAction(0, () => { view.Close(); done?.Invoke(); });
            view.Open();
        }

        public static void ShowAltarOverlay(IApp app, Action done)
        {
            PopupView view = app.Overlays.Altar;
            int materials = 0;
            foreach (CardInst card in app.Run.deck) if (card.CanBeMaterial) materials++;
            bool mustFuse = materials >= 2;
            view.Body.text = mustFuse
                ? "免费融合一次（必须先完成一次融合才能离开）：点选两张随从卡，数值与词条永久继承（卡组 -1）"
                : "免费融合一次：点选两张随从卡，数值与词条永久继承（卡组 -1）";
            List<int> picked = new List<int>();
            Dictionary<int, CardPresenter> views = new Dictionary<int, CardPresenter>();
            Ui.Clear(view.Content);
            for (int i = 0; i < app.Run.deck.Count; i++)
            {
                CardInst card = app.Run.deck[i];
                RectTransform rect = CardView.BuildCard(view.CardPrefab, view.Content, CardView.InstToData(card), .74f,
                    (i % 8 - 3.5f) * 178, 247 - i / 8 * 219);
                CardPresenter presenter = rect.GetComponent<CardPresenter>();
                views[card.iid] = presenter;
                if (!card.CanBeMaterial) Ui.SetGray(rect.gameObject, true);
                Ui.On(rect.gameObject, () =>
                {
                    if (!card.CanBeMaterial) { Toast(app, "只能融合随从卡"); return; }
                    if (picked.Contains(card.iid)) picked.Remove(card.iid);
                    else if (picked.Count < 2) picked.Add(card.iid);
                    foreach (var pair in views) pair.Value.Selection.SetActive(picked.Contains(pair.Key));
                    view.Hint.text = "已选 " + picked.Count + "/2";
                });
            }
            view.Hint.text = "已选 0/2";
            view.BindAction(0, () =>
            {
                if (picked.Count < 2) { Toast(app, "请先选择两张随从卡"); return; }
                CardInst a = app.Run.Find(picked[0]), b = app.Run.Find(picked[1]);
                if (a == null || b == null) return;
                CardInst preview = DB.FuseCards(a, b, 0);
                ShowFuseConfirm(app, new FusePreviewData { name = preview.name, atk = preview.atk, hp = preview.hp,
                    kws = preview.kws, artIds = preview.artIds, costText = "祭坛融合：免费，产物永久保留" }, () =>
                {
                    CardInst product = Content.AltarFuse(app.Run, picked[0], picked[1]);
                    view.Close();
                    done?.Invoke();
                    if (product != null) Toast(app, "融合成功！获得「" + product.name + "」");
                }, null);
            });
            view.BindAction(1, () =>
            {
                if (mustFuse && !app.Run.altarDone) { Toast(app, "祭坛要求先完成一次融合"); return; }
                view.Close(); done?.Invoke();
            });
            view.Actions[1].interactable = !mustFuse || app.Run.altarDone;
            view.Open();
        }

        public static void ShowCardDetail(IApp app, CardData data)
        {
            PopupView view = app.Overlays.Detail;
            view.Cards[0].Bind(data);
            view.Title.text = data.name;
            view.Body.text = data.type == CardType.Minion
                ? (data.cost < 0 ? "" : "费用 " + data.cost + " · ") + "攻击 " + data.atk + " · 血量 " + data.hp + (data.level > 0 ? " · 升级 +" + data.level : "")
                : "费用 " + data.cost + " · " + (data.type == CardType.Field ? "场地牌" : "服务牌");
            List<string> lines = new List<string>();
            foreach (Kw kw in data.kws ?? new Kw[0]) lines.Add("【" + Kws.Name(kw) + "】" + Kws.Desc(kw));
            if (!string.IsNullOrEmpty(data.text)) lines.Add(data.text);
            view.Extra.text = string.Join("\n", lines);
            view.BindBlocker(view.Close);
            view.Open();
        }

        public static void ShowFuseConfirm(IApp app, FusePreviewData preview, Action confirm, Action cancel)
        {
            PopupView view = app.Overlays.Fuse;
            view.Cards[0].Bind(new CardData { name = preview.name, cost = -1, atk = preview.atk, hp = preview.hp,
                kws = preview.kws, artIds = preview.artIds, type = CardType.Minion, rarity = 2 });
            view.Body.text = "产物：" + preview.name + "\n攻击 " + preview.atk + " / 血量 " + preview.hp;
            view.Hint.text = CardView.KwLines(preview.kws);
            view.Extra.text = preview.costText;
            view.BindAction(0, () => { view.Close(); confirm?.Invoke(); });
            view.BindAction(1, () => { view.Close(); cancel?.Invoke(); });
            view.Open();
        }

        public static void ShowResultOverlay(GameRoot app, bool win, Action nextChapter = null, bool awardUnlock = true)
        {
            PopupView view = app.Overlays.Result;
            Ui.SetSprite(view.Illustration, win ? ArtIds.ArtWin : ArtIds.ArtLose);
            view.Title.text = win ? "旅 途 胜 利" : "英雄倒下了…";
            view.Title.color = win ? C.gold : C.red;
            view.Body.text = win ? "守夜人已被击败，你的战队走完了这段旅途。"
                : awardUnlock ? "失败不是终点——牌池里会留下新的东西。" : "本次探索结束。";
            if (awardUnlock)
            {
                bool unlocked = Meta.AddUnlock();
                string unlockName = Meta.NextUnlockName();
                view.Hint.text = unlocked
                    ? "局外解锁 +1" + (unlockName != null ? "：新内容「" + unlockName + "」将出现在后续奖励中" : "")
                    : "局外解锁 " + Meta.Unlocks + "/" + Rules.UnlockTotal;
            }
            else
            {
                view.Hint.text = nextChapter != null ? "前往封灯渡，查看伙伴兽牌并完成守灯。" : "可以重新开始第一章。";
            }
            string actionLabel = nextChapter != null ? "进入第二章" : awardUnlock ? null : "再来一局";
            view.BindAction(0, nextChapter ?? app.NewRun, actionLabel);
            view.Open();
        }

        public static void ShowDeck(IApp app)
        {
            PopupView view = app.Overlays.Deck;
            view.Title.text = "我的卡组（" + app.Run.deck.Count + "/" + Rules.DeckMax + " 张）— 点击卡牌看详情";
            Ui.Clear(view.Content);
            for (int i = 0; i < app.Run.deck.Count; i++)
            {
                CardData data = CardView.InstToData(app.Run.deck[i]);
                RectTransform card = CardView.BuildCard(view.CardPrefab, view.Content, data, .78f,
                    (i % 8 - 3.5f) * 172, 234 - i / 8 * 231);
                Ui.On(card.gameObject, () => ShowCardDetail(app, data));
            }
            view.BindAction(0, view.Close);
            view.BindBlocker(view.Close);
            view.Open();
        }

        public static void Toast(IApp app, string message, float y = -260)
        {
            app.Overlays.ShowToast(message, y);
        }
    }
}
