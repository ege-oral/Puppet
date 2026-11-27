using UnityEditor;
using UnityEditor.SceneManagement;

namespace Kukla.EditorTools
{
    /// <summary>Üst menüde "Kukla > Oyna": Kukla sahnesini açıp Play'e basar.</summary>
    public static class KuklaMenu
    {
        const string ScenePath = "Assets/_Kukla/Kukla.unity";

        [MenuItem("Kukla/Oyna %#k")]
        static void Play()
        {
            if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Kukla/Sahneyi aç")]
        static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
