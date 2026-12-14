using CardGame.Core;
using UnityEngine;

namespace CardGame.UI
{
    public sealed class FengDengDuBattlePreview : MonoBehaviour, IApp
    {
        [SerializeField] private BattleScreen _battleScreen;
        [SerializeField] private OverlayController _overlays;

        public RectTransform LayerPopup => (RectTransform)_overlays.transform;
        public OverlayController Overlays => _overlays;
        public Run Run { get; private set; }
        public MonoBehaviour Host => this;

        private void Start() => Restart();

        private void Restart()
        {
            _overlays.CloseAll();
            _battleScreen.Hide();
            Run = CardGame.Core.Run.CreateChapterTwo();
            Run.MoveTo(ChapterTwo.Lamp);
            _battleScreen.Show(this, ChapterTwo.Lamp);
        }

        public void OnBattleEnd(bool win, string nodeId)
        {
            int required = ChapterTwo.Current.holdRequired;
            bool lit = win && Run.lampScore >= required;
            PopupView result = _overlays.Result;
            result.Title.text = lit ? "备用灯亮了" : win ? "守灯结束" : "驯兽师倒下了";
            result.Title.color = lit ? C.gold : C.red;
            result.Body.text = $"守灯成功 {Run.lampScore} 次 · 目标 {required} 次";
            result.Hint.text = lit ? "封灯官的第一道灯咒将延后一回合。" : "敌方行动结束时，中路前排需要有随从存活。";
            Ui.SetSprite(result.Illustration, lit ? ArtIds.ArtWin : ArtIds.ArtLose);
            result.BindAction(0, Restart, "再试一次");
            result.Open();
        }
    }
}
