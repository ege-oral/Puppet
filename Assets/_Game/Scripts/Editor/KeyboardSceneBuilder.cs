using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PuppetGame.EditorTools
{
    /// <summary>Menu: Puppet ▸ Build Keyboard Scene. Creates/overwrites the keyboard mini-game scene.</summary>
    public static class KeyboardSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/Keyboard.unity";
        const string KeysFolder = "Assets/_Game/Art/Keys";

        static readonly Color Background = new Color(0.12f, 0.09f, 0.08f);
        static readonly Color Cream = new Color(0.97f, 0.9f, 0.78f);

        [MenuItem("Puppet/Build Keyboard Scene")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            System.IO.Directory.CreateDirectory("Assets/_Game/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Cameras: black bars behind, 16:9 game camera in front.
            var bars = new GameObject("Letterbox Bars Camera", typeof(Camera)).GetComponent<Camera>();
            bars.clearFlags = CameraClearFlags.SolidColor;
            bars.backgroundColor = Color.black;
            bars.cullingMask = 0;
            bars.depth = -10;
            bars.orthographic = true;

            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(LetterboxCamera)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.transform.position = new Vector3(0f, 0f, -10f);

            // Canvas at 1920x1080 reference.
            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            NewText("Instruction", canvas.transform, font, 44, "TYPE THE WORD", new Vector2(0f, 400f), Cream);
            var word = NewText("Word", canvas.transform, font, 150, "EGE", new Vector2(0f, 250f), Cream);
            word.fontStyle = FontStyle.Bold;
            word.supportRichText = true;
            var feedback = NewText("Feedback", canvas.transform, font, 48, "", new Vector2(0f, 110f), Cream);

            // Keyboard.
            var kbGo = new GameObject("VirtualKeyboard", typeof(RectTransform), typeof(VirtualKeyboard));
            var kbRect = (RectTransform)kbGo.transform;
            kbRect.SetParent(canvas.transform, false);
            kbRect.anchoredPosition = new Vector2(0f, -260f);
            var keyboard = kbGo.GetComponent<VirtualKeyboard>();
            keyboard.EditorSetArt(LoadKeySprites());
            EditorUtility.SetDirty(keyboard);

            // Word game.
            var challenge = new GameObject("WordChallenge", typeof(WordChallenge)).GetComponent<WordChallenge>();
            var so = new SerializedObject(challenge);
            so.FindProperty("keyboard").objectReferenceValue = keyboard;
            so.FindProperty("wordText").objectReferenceValue = word;
            so.FindProperty("feedbackText").objectReferenceValue = feedback;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);

            // Make it the first scene in the build.
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            Debug.Log($"[Puppet] Built {ScenePath}");
        }

        static List<VirtualKeyboard.KeySprites> LoadKeySprites()
        {
            var list = new List<VirtualKeyboard.KeySprites>();
            for (char c = 'A'; c <= 'Z'; c++)
            {
                list.Add(new VirtualKeyboard.KeySprites
                {
                    key = KeyboardLayout.FromChar(c),
                    normal = LoadSprite($"{KeysFolder}/Key_{c}.png"),
                    pressed = LoadSprite($"{KeysFolder}/Key_{c}_Pressed.png"),
                });
            }
            return list;
        }

        static Sprite LoadSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Text NewText(string name, Transform parent, Font font, int size, string text, Vector2 position, Color color)
        {
            var t = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.rectTransform.SetParent(parent, false);
            t.rectTransform.sizeDelta = new Vector2(1600f, size * 1.4f);
            t.rectTransform.anchoredPosition = position;
            t.font = font;
            t.fontSize = size;
            t.text = text;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }
    }
}
