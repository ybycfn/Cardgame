using UnityEditor;
using UnityEditor.SceneManagement;

namespace CardGame.EditorTools
{
    internal static class ChapterTwoPlaytest
    {
        private const string Menu = "CardGame/关卡/打开第二章 · 封灯渡";
        private const string ScenePath = "Assets/Scenes/ChapterTwoExploration.unity";

        [MenuItem(Menu, true)]
        private static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Menu)]
        private static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
    }
}
