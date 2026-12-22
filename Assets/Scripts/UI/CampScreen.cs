// 营地屏：三选一 —— 回心火 / 免费融合一次 / 升级 1 张牌（可叠加无上限）
using System.Collections.Generic;
using CardGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    public class CampScreen : MonoBehaviour
    {
        private GameRoot _app;
        private string _mode;                 // null | "fuse" | "upgrade"
        private readonly List<int> _picked = new List<int>();
        private readonly Dictionary<int, RectTransform> _cards = new Dictionary<int, RectTransform>();
        [Header("场景视图")]
        [SerializeField] private RectTransform _grid;
        [SerializeField] private Text _hint, _health;
        [SerializeField] private Button _heal, _fuse, _upgrade, _leave;
        [SerializeField] private CardPresenter _cardPrefab;
        [SerializeField] private GameObject _preview;

        public void Show(GameRoot app)
        {
            _app = app;
            _mode = null;
            _picked.Clear();
            _cards.Clear();

            RectTransform root = (RectTransform)transform;
            root.gameObject.SetActive(true);
            if (_preview) _preview.SetActive(false);
            Run run = app.Run;
            _health.text = "英雄血量 " + run.heroHp + "/" + run.heroMax;
            Ui.SetLabel(_heal.GetComponentInChildren<Text>(), $"回心火 +{Rules.CampHeal} 血");
            Ui.SetLabel(_upgrade.GetComponentInChildren<Text>(), $"升级 1 张牌（攻 +{Rules.UpgradeAtk} / 血 +{Rules.UpgradeHp}）");
            SetHint();
            bool available = run.CanCampAct();
            _heal.interactable = _fuse.interactable = _upgrade.interactable = available;
            BuildGrid();
        }

        public void Heal()
        {
            if (_app == null || !_app.Run.CanCampAct()) return;
            Run run = _app.Run;
            run.CampHeal();
            _app.ShowCamp();
            Overlays.Toast(_app, "心火重燃，当前 " + run.heroHp + "/" + run.heroMax);
        }

        public void SelectFuse() { if (_app != null) SelectMode("fuse"); }
        public void SelectUpgrade() { if (_app != null) SelectMode("upgrade"); }
        public void Leave() { if (_app != null) _app.ShowMap(); }

        private void SelectMode(string mode)
        {
            if (!_app.Run.CanCampAct()) return;
            _mode = _mode == mode ? null : mode;
            _picked.Clear();
            SetHint();
            RefreshMarks();
        }

        public void Hide()
        {
            StopAllCoroutines();
            gameObject.SetActive(false);
        }

        private void SetHint()
        {
            string t = _mode == "fuse" ? "免费融合：点选两张随从卡，合成一张更强的永久卡（卡组 -1）"
                : _mode == "upgrade" ? $"升级：点选一张随从卡，攻击 +{Rules.UpgradeAtk}，生命 +{Rules.UpgradeHp}"
                : "营地三选一：三项里只能选一项，选完即可出发";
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
                float x = (col - 3.5f) * 190f, y = 134f - row * 219f;
                RectTransform card = CardView.BuildCard(_cardPrefab, _grid, CardView.InstToData(c), 0.75f, x, y);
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
                card.GetComponent<CardPresenter>().Selection.SetActive(_picked.Contains(kv.Key));
            }
        }

        private void OnCardClick(int iid)
        {
            Run run = _app.Run;
            CardInst c = run.deck.Find(k => k.iid == iid);
            if (c == null) return;

            if (_mode == null || !run.CanCampAct())
            {
                Overlays.ShowCardDetail(_app, CardView.InstToData(c));
                return;
            }
            if (!c.IsMinion)
            {
                Overlays.Toast(_app, "只能对随从卡操作");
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

            if (_mode == "upgrade" && _picked.Count == 1)
            {
                run.CampPickUpgrade();
                bool ok = run.UpgradeCard(iid);
                _app.ShowCamp();
                if (ok) Overlays.Toast(_app, "「" + c.name + "」升级成功（累计 +" + c.level + "）");
            }
            else if (_mode == "fuse" && _picked.Count == 2)
            {
                CardInst a = run.deck.Find(k => k.iid == _picked[0]);
                CardInst b = run.deck.Find(k => k.iid == _picked[1]);
                if (a == null || b == null) { _picked.Clear(); RefreshMarks(); return; }
                CardInst preview = DB.FuseCards(a, b, 0);   // 仅用于预览

                Overlays.ShowFuseConfirm(_app, new FusePreviewData
                {
                    name = preview.name,
                    atk = preview.atk,
                    hp = preview.hp,
                    kws = preview.kws,
                    artIds = preview.artIds,
                    costText = "营地融合：免费，产物永久保留",
                },
                () =>
                {
                    run.CampPickFuse();
                    CardInst product = run.GlobalFuse(_picked[0], _picked[1]);
                    _app.ShowCamp();
                    if (product != null) Overlays.Toast(_app, "融合成功！获得「" + product.name + "」");
                },
                () =>
                {
                    _picked.Clear();
                    RefreshMarks();
                });
            }
        }
    }
}
