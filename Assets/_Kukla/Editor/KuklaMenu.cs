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

        /// <summary>KuklaArt asset'indeki boş görsel alanlarını Assets/_Game/Art'tan doldurur.</summary>
        [MenuItem("Kukla/Görselleri bağla")]
        static void LinkArt()
        {
            var art = AssetDatabase.LoadAssetAtPath<KuklaArt>(KuklaArt.AssetPath);
            if (art == null)
            {
                System.IO.Directory.CreateDirectory("Assets/_Kukla/Resources");
                art = UnityEngine.ScriptableObject.CreateInstance<KuklaArt>();
                AssetDatabase.CreateAsset(art, KuklaArt.AssetPath);
            }
            art.FillMissingFromProject();
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            Selection.activeObject = art;
            UnityEngine.Debug.Log("[Kukla] Görseller bağlandı: " + KuklaArt.AssetPath);
        }
    }
}
