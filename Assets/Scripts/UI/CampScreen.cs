// 营地屏：回血 / 免费融合 / 移除卡牌 / 出发（对应 Cocos 工程的 ScreenCamp.ts）
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    public class CampScreen : MonoBehaviour
    {
        private IApp _app;
        private string _mode;                 // null | "fuse" | "remove"
        private readonly List<int> _picked = new List<int>();
        private readonly Dictionary<int, RectTransform> _cards = new Dictionary<int, RectTransform>();
        private RectTransform _grid;
        private Text _hint;

        public void Show(IApp app)
        {
            _app = app;
            _mode = null;
            _picked.Clear();
            _cards.Clear();

            RectTransform root = (RectTransform)transform;
            root.gameObject.SetActive(true);
            Ui.Clear(root);

            Ui.Pic(root, "营地_营地背景", 1920, 1080);
            Run run = app.Run;

            Ui.Panel(root, 1720, 96, 0, 480);
            Ui.Label(root, "营 地 · 篝火旁的整备时刻", 34, C.gold, -560, 480, true);
            Ui.Label(root, "英雄血量 " + run.heroHp + "/" + run.heroMax, 26, C.text, 240, 480, true);
            _hint = Ui.Label(root, "每项整备只能进行一次", 22, C.dim, 0, 386);

            Image btnHeal = Ui.Btn(root, run.campHealUsed ? "已休息" : "篝火休息 +" + Rules.CampHeal + "血", 300, 76, () =>
            {
                if (run.campHealUsed) return;
                run.CampHeal();
                Overlays.Toast(app, "回复了生命，当前 " + run.heroHp + "/" + run.heroMax);
                app.ShowCamp();
            }, -560, 300);
            if (run.campHealUsed) Ui.SetGray(btnHeal.gameObject, true);

            Image btnFuse = Ui.Btn(root, run.campFuseUsed ? "已融合" : "融合工坊（免费）", 300, 76, () =>
            {
                if (run.campFuseUsed) return;
                _mode = _mode == "fuse" ? null : "fuse";
                _picked.Clear();
                SetHint();
                RefreshMarks();
            }, -200, 300);
            if (run.campFuseUsed) Ui.SetGray(btnFuse.gameObject, true);

            Image btnRemove = Ui.Btn(root, run.campRemoveUsed ? "已精简" : "精简卡组（移除1张）", 320, 76, () =>
            {
                if (run.campRemoveUsed) return;
                _mode = _mode == "remove" ? null : "remove";
                _picked.Clear();
                SetHint();
                RefreshMarks();
            }, 170, 300);
            if (run.campRemoveUsed) Ui.SetGray(btnRemove.gameObject, true);

            Ui.Btn(root, "整备完毕，出发 →", 320, 76, () => app.ShowMap(), 560, 300);

            _grid = Ui.Node(root, "grid", 0, -110);
            BuildGrid();
        }

        public void Hide()
        {
            StopAllCoroutines();
            gameObject.SetActive(false);
        }

        private void SetHint()
        {
            string t = _mode == "fuse" ? "融合工坊：点选两张随从卡，合成一张更强的卡（卡组 -1）"
                : _mode == "remove" ? "精简卡组：点选一张要移除的卡"
                : "每项整备只能进行一次";
            Ui.SetLabel(_hint, t);
        }

        private void BuildGrid()
        {
            Ui.Clear(_grid);
            _cards.Clear();
            List<CardInst> deck = _app.Run.deck;
            for (int i = 0; i < deck.Count; i++)
            {
                CardInst c = deck[i];
                int col = i % 8, row = i / 8;
                float x = (col - 3.5f) * 190f, y = 80f - row * 240f;
                RectTransform card = CardView.BuildCard(_grid, CardView.InstToData(c), 0.82f, x, y);
                int iid = c.iid;
                Ui.On(card.gameObject, () => OnCardClick(iid));
                _cards[iid] = card;
            }
        }

        private void RefreshMarks()
        {
            foreach (KeyValuePair<int, RectTransform> kv in _cards)
            {
                RectTransform card = kv.Value;
                if (card == null) continue;
                Transform old = card.Find("pickMark");
                if (old != null)
                {
                    old.gameObject.SetActive(false);
                    old.SetParent(null, false);
                    Destroy(old.gameObject);
                }
                if (_picked.Contains(kv.Key))
                {
                    RectTransform m = Ui.Frame(card, 206, 286, new Color32(240, 200, 90, 255), 8f);
                    m.name = "pickMark";
                }
            }
        }

        private void OnCardClick(int iid)
        {
            Run run = _app.Run;
            CardInst c = run.deck.Find(k => k.iid == iid);
            if (c == null) return;

            if (_mode == null)
            {
                Overlays.ShowCardDetail(_app, CardView.InstToData(c));
                return;
            }
            if (_mode == "fuse" && !c.IsMinion)
            {
                Overlays.Toast(_app, "只能融合随从卡");
                return;
            }

            int at = _picked.IndexOf(iid);
            if (at >= 0)
            {
                _picked.RemoveAt(at);
                RefreshMarks();
                return;
            }
            _picked.Add(iid);
            RefreshMarks();

            if (_mode == "remove" && _picked.Count == 1)
            {
                ShowRemoveConfirm();
            }
            else if (_mode == "fuse" && _picked.Count == 2)
            {
                CardInst a = run.deck.Find(k => k.iid == _picked[0]);
                CardInst b = run.deck.Find(k => k.iid == _picked[1]);
                CardInst preview = DB.FuseCards(a, b, 0);   // 仅预览用

                Overlays.ShowFuseConfirm(_app, new FusePreviewData
                {
                    name = preview.name,
                    atk = preview.atk,
                    hp = preview.hp,
                    kws = preview.kws,
                    artIds = preview.artIds,
                    costText = "营地融合：免费",
                },
                () =>
                {
                    CardInst product = run.CampFuse(_picked[0], _picked[1]);
                    if (product != null) Overlays.Toast(_app, "融合成功！获得「" + product.name + "」");
                    _app.ShowCamp();
                },
                () =>
                {
                    _picked.Clear();
                    RefreshMarks();
                });
            }
        }

        private void ShowRemoveConfirm()
        {
            CardInst c = _app.Run.deck.Find(k => k.iid == _picked[0]);
            if (c == null) return;

            RectTransform layer = Ui.Node(_app.LayerPopup, "removeConfirm");
            RectTransform panel = Ui.Panel(layer, 560, 300);
            Ui.Label(panel, "移除「" + c.name + "」？", 30, C.text, 0, 60, true);

            Ui.Btn(panel, "确认移除", 180, 64, () =>
            {
                _app.Run.RemoveCard(c.iid);
                _app.Run.campRemoveUsed = true;
                Destroy(layer.gameObject);
                Overlays.Toast(_app, "已移除「" + c.name + "」");
                _app.ShowCamp();
            }, -110, -60);

            Ui.Btn(panel, "取消", 150, 64, () =>
            {
                Destroy(layer.gameObject);
                _picked.Clear();
                RefreshMarks();
            }, 110, -60);
        }
    }
}
