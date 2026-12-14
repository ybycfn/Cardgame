using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardGame.UI
{
    public sealed class ChapterShowcase : MonoBehaviour
    {
        [SerializeField] private GameRoot _chapterOne;
        [SerializeField] private MidtermDemoController _chapterTwo;
        [SerializeField] private GameObject _chapterOneWorld, _chapterTwoWorld, _chapterTwoHud;
        [SerializeField] private BattleScreen _battleScreen;
        [SerializeField] private Battle25DLayout _chapterOneStage, _chapterTwoStage;
        [SerializeField] private Button _skipChapterOne, _returnToChapterOne;

        private void Awake()
        {
            _battleScreen.StageLayout = _chapterOneStage;
            _skipChapterOne.onClick.AddListener(ShowChapterTwo);
            _returnToChapterOne.onClick.AddListener(ShowChapterOne);
            _chapterOne.ChapterCompleted += ShowChapterTwo;
        }

        private void ShowChapterTwo()
        {
            if (_chapterTwoWorld.activeSelf) return;

            EventSystem.current?.SetSelectedGameObject(null);
            _chapterOne.HideScreens();
            _skipChapterOne.gameObject.SetActive(false);
            _chapterOneWorld.SetActive(false);
            _battleScreen.StageLayout = _chapterTwoStage;
            _chapterTwoWorld.SetActive(true);
            if (_chapterTwo.Run != null) _chapterTwo.Restart();
        }

        private void ShowChapterOne()
        {
            if (_chapterOneWorld.activeSelf) return;

            EventSystem.current?.SetSelectedGameObject(null);
            _chapterTwoHud.SetActive(false);
            _chapterTwoWorld.SetActive(false);
            _battleScreen.StageLayout = _chapterOneStage;
            _chapterOneWorld.SetActive(true);
            _chapterOne.NewRun();
            _skipChapterOne.gameObject.SetActive(true);
        }
    }
}
