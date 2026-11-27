using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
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

            var font = TMP_Settings.defaultFontAsset;

            // Puppet in the middle of the stage (drawn first so the HUD sits on top).
            var puppet = BuildPuppet(canvas.transform, new Vector2(170f, 70f));

            // Left panel: command, timer, feedback.
            const float panelX = -560f;
            NewText("Instruction", canvas.transform, font, 40, "COMMAND THE PUPPET", new Vector2(panelX, 330f), Cream);
            var word = NewText("Word", canvas.transform, font, 120, "WAVE", new Vector2(panelX, 225f), Cream);
            word.fontStyle = FontStyles.Normal; // Pirata One has no bold cut
            word.richText = true;
            var timerFill = BuildTimerBar(canvas.transform, new Vector2(panelX, 130f), new Vector2(520f, 22f), out var timerFillImage, out var timerBar);
            var feedback = NewText("Feedback", canvas.transform, font, 44, "", new Vector2(panelX, 50f), Cream);

            // Top corners: lives and score.
            var lives = NewText("Lives", canvas.transform, font, 40, "LIVES  3", new Vector2(-760f, 490f), Cream);
            var score = NewText("Score", canvas.transform, font, 40, "SCORE  0", new Vector2(760f, 490f), Cream);
            lives.rectTransform.sizeDelta = score.rectTransform.sizeDelta = new Vector2(400f, 60f);

            // Keyboard.
            var kbGo = new GameObject("VirtualKeyboard", typeof(RectTransform), typeof(VirtualKeyboard));
            var kbRect = (RectTransform)kbGo.transform;
            kbRect.SetParent(canvas.transform, false);
            kbRect.anchoredPosition = new Vector2(0f, -260f);
            var keyboard = kbGo.GetComponent<VirtualKeyboard>();
            keyboard.EditorSetArt(LoadKeySprites());
            EditorUtility.SetDirty(keyboard);

            // Typing + game loop.
            var game = new GameObject("ShowGame", typeof(WordChallenge), typeof(ShowGame));
            var typer = game.GetComponent<WordChallenge>();
            var so = new SerializedObject(typer);
            so.FindProperty("keyboard").objectReferenceValue = keyboard;
            so.FindProperty("wordText").objectReferenceValue = word;
            so.ApplyModifiedPropertiesWithoutUndo();

            var show = new SerializedObject(game.GetComponent<ShowGame>());
            show.FindProperty("typer").objectReferenceValue = typer;
            show.FindProperty("puppet").objectReferenceValue = puppet;
            show.FindProperty("feedbackText").objectReferenceValue = feedback;
            show.FindProperty("scoreText").objectReferenceValue = score;
            show.FindProperty("livesText").objectReferenceValue = lives;
            show.FindProperty("timerBar").objectReferenceValue = timerBar;
            show.FindProperty("timerFill").objectReferenceValue = timerFill;
            show.FindProperty("timerFillImage").objectReferenceValue = timerFillImage;
            show.ApplyModifiedPropertiesWithoutUndo();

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

        /// <summary>Placeholder marionette made of rounded boxes. Replace each Image's sprite with real art later.</summary>
        static PuppetController BuildPuppet(Transform parent, Vector2 position)
        {
            var box = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var ball = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var wood = new Color(0.93f, 0.83f, 0.66f);
            var dress = new Color(0.88f, 0.27f, 0.17f);
            var dark = new Color(0.35f, 0.25f, 0.2f);

            var stage = NewRect("Puppet", parent, position, Vector2.zero, new Vector2(0.5f, 0.5f));
            var strings = NewRect("Strings", stage, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            var bar = NewPart("ControlBar", stage, box, dark, new Vector2(0f, 400f), new Vector2(300f, 18f), new Vector2(0.5f, 0.5f));
            var root = NewRect("Root", stage, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            var legL = NewPart("LegLeft", root, box, wood, new Vector2(-24f, 0f), new Vector2(30f, 140f), new Vector2(0.5f, 1f));
            var legR = NewPart("LegRight", root, box, wood, new Vector2(24f, 0f), new Vector2(30f, 140f), new Vector2(0.5f, 1f));
            var torso = NewPart("Torso", root, box, dress, new Vector2(0f, -20f), new Vector2(110f, 160f), new Vector2(0.5f, 0f));
            var armL = NewPart("ArmLeft", torso, box, wood, new Vector2(-62f, 72f), new Vector2(26f, 125f), new Vector2(0.5f, 1f));
            var armR = NewPart("ArmRight", torso, box, wood, new Vector2(62f, 72f), new Vector2(26f, 125f), new Vector2(0.5f, 1f));
            var head = NewPart("Head", torso, ball, wood, new Vector2(0f, 76f), new Vector2(105f, 105f), new Vector2(0.5f, 0f));

            // Simple face so you can see which way it's facing.
            NewPart("EyeLeft", head, ball, Color.black, new Vector2(-20f, 8f), new Vector2(16f, 16f), new Vector2(0.5f, 0.5f));
            NewPart("EyeRight", head, ball, Color.black, new Vector2(20f, 8f), new Vector2(16f, 16f), new Vector2(0.5f, 0.5f));
            NewPart("Mouth", head, box, dress, new Vector2(0f, -22f), new Vector2(30f, 8f), new Vector2(0.5f, 0.5f));

            var controller = stage.gameObject.AddComponent<PuppetController>();
            controller.EditorSetRig(root, torso, head, armL, armR, legL, legR, bar, strings);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        static RectTransform BuildTimerBar(Transform parent, Vector2 position, Vector2 size, out Image fillImage, out RectTransform bar)
        {
            var box = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var back = NewPart("TimerBar", parent, box, new Color(0f, 0f, 0f, 0.5f), position, size, new Vector2(0.5f, 0.5f));
            var fill = NewPart("Fill", back, box, Cream, new Vector2(-size.x / 2f, 0f), size, new Vector2(0f, 0.5f));
            fillImage = fill.GetComponent<Image>();
            bar = back;
            return fill;
        }

        static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size, Vector2 pivot)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = position;
            return rt;
        }

        static RectTransform NewPart(string name, Transform parent, Sprite sprite, Color color, Vector2 position, Vector2 size, Vector2 pivot)
        {
            var rt = NewRect(name, parent, position, size, pivot);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            return rt;
        }

        static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, float size, string text, Vector2 position, Color color)
        {
            var t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            t.rectTransform.SetParent(parent, false);
            t.rectTransform.sizeDelta = new Vector2(1000f, size * 1.4f);
            t.rectTransform.anchoredPosition = position;
            if (font != null) t.font = font;
            t.fontSize = size;
            t.text = text;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }
    }
}
