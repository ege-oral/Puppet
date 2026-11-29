using System.Collections.Generic;
using System.Linq;
using Puppet.Menu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Puppet.PrototypeEditor
{
    /// <summary>
    /// Menu: Puppet ▸ Build Main Menu. Creates Assets/_Project/Scenes/MainMenu.unity (camera,
    /// event system, the MainMenu component with its art wired up) and puts it first in
    /// Build Settings, before Efe's Stage. Built additively, so the scene you have open stays open.
    /// Run it again after dropping new menu art into Assets/_Game/Art/UI/Menu (file names below).
    /// </summary>
    public static class MainMenuSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        const string Ui = "Assets/_Game/Art/UI/";
        const string MenuArt = "Assets/_Game/Art/UI/Menu/";

        [MenuItem("Puppet/Build Main Menu")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            cam.cullingMask = 0; // the menu is all overlay UI
            SceneManager.MoveGameObjectToScene(cam.gameObject, scene);

            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            SceneManager.MoveGameObjectToScene(es, scene);

            var menu = new GameObject("Main Menu").AddComponent<MainMenu>();
            menu.buttonSprite = Sprite(Ui + "UI_Button.png");
            menu.buttonPressedSprite = Sprite(Ui + "UI_ButtonPressed.png");
            menu.backdrop = Sprite(MenuArt + "UI_MenuBackdrop.png");
            menu.titleLogo = Sprite(MenuArt + "UI_MenuTitle.png");
            menu.taglineBanner = Sprite(MenuArt + "UI_MenuTagline.png");
            menu.musicOnIcon = Sprite(MenuArt + "UI_MusicOn.png");
            menu.musicOffIcon = Sprite(MenuArt + "UI_MusicOff.png");
            menu.curtainLeft = Sprite(MenuArt + "UI_CurtainLeft.png");
            menu.curtainRight = Sprite(MenuArt + "UI_CurtainRight.png");
            menu.menuMusic = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Art/Puppet Game Theme.mp3");
            SceneManager.MoveGameObjectToScene(menu.gameObject, scene);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.CloseScene(scene, true);

            // First in Build Settings (index 0 = what a build opens on); the stage must be in there too.
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            if (!scenes.Any(s => s.path == StageSceneBuilder.ScenePath))
                scenes.Insert(1, new EditorBuildSettingsScene(StageSceneBuilder.ScenePath, true));
            foreach (var s in scenes) if (s.path == StageSceneBuilder.ScenePath) s.enabled = true;
            EditorBuildSettings.scenes = scenes.ToArray();

            Debug.Log($"Main menu built: {ScenePath} (first in Build Settings). Missing art uses placeholders: " +
                      string.Join(", ", Missing(menu)));
        }

        static IEnumerable<string> Missing(MainMenu m)
        {
            if (m.backdrop == null) yield return "UI_MenuBackdrop";
            if (m.titleLogo == null) yield return "UI_MenuTitle";
            if (m.musicOnIcon == null) yield return "UI_MusicOn";
            if (m.musicOffIcon == null) yield return "UI_MusicOff";
            if (m.curtainLeft == null) yield return "UI_CurtainLeft";
        }

        /// <summary>The sprite in a texture (null if the file isn't there yet). Makes sure it's imported as a sprite.</summary>
        static Sprite Sprite(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return null;
            if (ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
