using System.Collections.Generic;
using System.Linq;
using Puppet.Apartment;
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
    /// Menu: Puppet ▸ Build Efe's Apartment. The morning routine = onboarding:
    /// shower (hold &amp; let go) → coffee (pops) → breakfast (DON'T) → accordion (on the beat) → door → street.
    /// All art is placeholder (InkArt) built at runtime, so the scene only holds objects + settings.
    /// </summary>
    public static class ApartmentSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Efe's Apartment.unity";
        const string KeysFolder = "Assets/_Game/Art/Keys";
        static readonly Color Background = new(0.12f, 0.09f, 0.08f);

        [MenuItem("Puppet/Build Efe's Apartment")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Cameras (same setup as the keyboard scene).
            var bars = new GameObject("Letterbox Bars Camera", typeof(Camera)).GetComponent<Camera>();
            bars.clearFlags = CameraClearFlags.SolidColor;
            bars.backgroundColor = Color.black;
            bars.cullingMask = 0;
            bars.depth = -10;
            bars.orthographic = true;

            // Deniz's 2.5D camera: slight perspective, FOV 38, 11 units back (his CameraRig values).
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(LetterboxCamera)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            cam.orthographic = false;
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            cam.transform.position = new Vector3(0.35f, 2.7f, -11f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0.35f, 2.1f, 0f) - cam.transform.position);

            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;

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
            kbRect.anchoredPosition = new Vector2(0f, -820f); // slides in during tasks
            var keyboard = kbGo.GetComponent<VirtualKeyboard>();
            keyboard.EditorSetArt(sprites);
            EditorUtility.SetDirty(keyboard);

            // Balloon system, driven by the apartment.
            var gameGo = new GameObject("Game");
            var clock = gameGo.AddComponent<BeatClock>();
            var balloonGame = gameGo.AddComponent<BalloonGame>();
            var sfx = new GameObject("SFX", typeof(AudioSource)).GetComponent<AudioSource>();
            sfx.transform.SetParent(gameGo.transform);
            sfx.playOnAwake = false;
            balloonGame.clock = clock;
            balloonGame.sfx = sfx;
            balloonGame.externalControl = true;
            balloonGame.onboarding = false;

            var view = new GameObject("BalloonView").AddComponent<BalloonView>();
            view.game = balloonGame;
            view.keyboard = keyboard;
            view.canvasRoot = (RectTransform)canvas.transform;
            view.capSprites = sprites;

            // Edmund (Ege's art) at Deniz's "wake" point by the bed, sized to Deniz's rooms.
            const float k = 0.6f; // sprite-apartment scale -> Deniz's world
            var puppet = new GameObject("Puppet (Edmund)");
            puppet.transform.position = new Vector3(-1.6f, 0f, 0f);
            puppet.transform.localScale = Vector3.one * 0.85f * k;
            var rig = puppet.AddComponent<PuppetRig>();
            rig.clock = clock;
            rig.art = BalloonSceneBuilder.LoadEdmundArt();

            cam.gameObject.AddComponent<CameraPunch>().clock = clock;
            cam.gameObject.AddComponent<ScreenShake>();

            // Deniz's environment: his Home set as the bedroom, extended with bathroom, kitchen, living room.
            var door = new GameObject("FrontDoor").transform;
            door.position = new Vector3(19.5f, 0f, 0f);
            var decor = new GameObject("Apartment (Deniz's environment)").AddComponent<DenizApartmentDecor>();
            decor.door = door;
            decor.sun = sun;
            decor.cam = cam;

            // The morning routine (props in Deniz's box style, scaled into his rooms).
            var stations = new List<Station>
            {
                MakeStation("Shower", StationKind.Shower, 4.4f, 0f, "Happy", k, new TaskSpec
                {
                    name = "Take shower", keys = new[] { "H", "C", "S" }, patient = true, waitForRelease = true,
                }),
                MakeStation("Coffee", StationKind.Coffee, 9.2f, -0.9f * k, "Love", k, new TaskSpec
                {
                    name = "Brew coffee", length = 3, beatsPerBalloon = 3f, waitForRelease = false,
                }),
                MakeStation("Breakfast", StationKind.Breakfast, 11.9f, -0.6f * k, "Laughing", k, new TaskSpec
                {
                    name = "Make breakfast", length = 4, cursedIndices = new[] { 2 }, beatsPerBalloon = 2.5f, waitForRelease = false,
                }),
                MakeStation("Accordion", StationKind.Accordion, 16.4f, -1.3f * k, "Amazed", k, new TaskSpec
                {
                    name = "Clean the accordion", length = 4, beatsPerBalloon = 2f, waitForRelease = false,
                }),
            };

            var flow = new GameObject("ApartmentGame").AddComponent<ApartmentGame>();
            flow.game = balloonGame;
            flow.edmund = rig;
            flow.cam = cam;
            flow.keyboardRect = kbRect;
            flow.stations = stations;
            flow.door = door;
            // Deniz's camera + room bounds.
            flow.perspective = true;
            flow.camDistance = 11f;
            flow.walkCamY = 2.7f; flow.walkLookY = 2.1f;
            flow.taskCamY = 0.95f; flow.taskLookY = 0.35f;
            flow.taskCamOffsetX = -3.8f;
            flow.camMinX = 0.35f; flow.camMaxX = 13.65f;
            flow.minX = -5.6f; flow.maxX = 19.8f;
            flow.walkSpeed = 2.6f;

            EditorSceneManager.SaveScene(scene, ScenePath);

            // Apartment first, then the street.
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log($"[Puppet] Built {ScenePath}");
        }

        static Station MakeStation(string name, StationKind kind, float x, float standOffset, string face, float scale, TaskSpec task)
        {
            var go = new GameObject($"Station: {name}");
            go.transform.position = new Vector3(x, 0f, 0f);
            go.transform.localScale = Vector3.one * scale;
            var s = go.AddComponent<Station>();
            s.kind = kind;
            s.deniz3D = true;
            s.standOffset = standOffset;
            s.triggerRange = 0.75f;
            s.faceOnDone = face;
            s.task = task;
            return s;
        }

        static List<VirtualKeyboard.KeySprites> LoadKeySprites()
        {
            var list = new List<VirtualKeyboard.KeySprites>();
            for (char c = 'A'; c <= 'Z'; c++)
                list.Add(new VirtualKeyboard.KeySprites
                {
                    key = KeyboardLayout.FromChar(c),
                    normal = AssetDatabase.LoadAssetAtPath<Sprite>($"{KeysFolder}/Key_{c}.png"),
                    pressed = AssetDatabase.LoadAssetAtPath<Sprite>($"{KeysFolder}/Key_{c}_Pressed.png"),
                });
            return list;
        }
    }
}
