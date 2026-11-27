using System.Collections.Generic;
using System.Linq;
using Puppet.Prototype;
using PuppetGame;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Puppet.PrototypeEditor
{
    /// <summary>
    /// Menu: Puppet ▸ Build Efe's Scene Puppet. Version 1 (balloons) on the team's typewriter
    /// keyboard UI (same camera / canvas setup as KeyboardSceneBuilder), plus Edmund on the right.
    /// </summary>
    public static class BalloonSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Efe's Scene Puppet.unity";
        const string KeysFolder = "Assets/_Game/Art/Keys";

        static readonly Color Background = new(0.12f, 0.09f, 0.08f);

        [MenuItem("Puppet/Build Efe's Scene Puppet")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Cameras: black bars behind, 16:9 game camera in front (same as the keyboard scene).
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

            var light = new GameObject("Directional Light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.transform.rotation = Quaternion.Euler(30f, 25f, 0f);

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

            var sprites = LoadKeySprites();

            var kbGo = new GameObject("VirtualKeyboard", typeof(RectTransform), typeof(VirtualKeyboard));
            var kbRect = (RectTransform)kbGo.transform;
            kbRect.SetParent(canvas.transform, false);
            kbRect.anchoredPosition = new Vector2(0f, -260f);
            var keyboard = kbGo.GetComponent<VirtualKeyboard>();
            keyboard.EditorSetArt(sprites);
            EditorUtility.SetDirty(keyboard);

            // Game logic.
            var game = new GameObject("Game");
            var clock = game.AddComponent<BeatClock>();
            var balloonGame = game.AddComponent<BalloonGame>();
            var sfx = new GameObject("SFX", typeof(AudioSource)).GetComponent<AudioSource>();
            sfx.transform.SetParent(game.transform);
            sfx.playOnAwake = false;
            balloonGame.clock = clock;
            balloonGame.sfx = sfx;

            // HUD for the balloons, on the shared canvas.
            var view = new GameObject("BalloonView").AddComponent<BalloonView>();
            view.game = balloonGame;
            view.keyboard = keyboard;
            view.canvasRoot = (RectTransform)canvas.transform;
            view.capSprites = sprites;

            // Edmund, standing to the right of the keyboard (world units: 1 = 100 ref px).
            var puppet = new GameObject("Puppet (Edmund)");
            puppet.transform.SetPositionAndRotation(new Vector3(7.6f, -1.3f, 0f), Quaternion.Euler(0f, -25f, 0f));
            puppet.transform.localScale = Vector3.one * 0.8f;
            puppet.AddComponent<PuppetRig>().clock = clock;

            cam.gameObject.AddComponent<CameraPunch>().clock = clock;
            cam.gameObject.AddComponent<ScreenShake>();

            EditorSceneManager.SaveScene(scene, ScenePath);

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
                    normal = AssetDatabase.LoadAssetAtPath<Sprite>($"{KeysFolder}/Key_{c}.png"),
                    pressed = AssetDatabase.LoadAssetAtPath<Sprite>($"{KeysFolder}/Key_{c}_Pressed.png"),
                });
            }
            return list;
        }
    }
}
