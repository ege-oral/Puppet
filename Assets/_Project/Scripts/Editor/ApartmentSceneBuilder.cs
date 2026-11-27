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

            // Habbo-style isometric camera: orthographic, looking at the far corner.
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(LetterboxCamera)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            cam.orthographic = true;
            cam.orthographicSize = 6.4f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            cam.transform.rotation = Quaternion.Euler(30f, 45f, 0f);
            cam.transform.position = new Vector3(7f, 0.6f, 5f) - cam.transform.forward * 40f;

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

            // Edmund (Ege's art), sized to one-unit tiles. Placed by IsoApartmentGame at the start tile.
            var puppet = new GameObject("Puppet (Edmund)");
            puppet.transform.localScale = Vector3.one * 0.48f;
            var rig = puppet.AddComponent<PuppetRig>();
            rig.clock = clock;
            rig.art = BalloonSceneBuilder.LoadEdmundArt();

            // No CameraPunch here: it drives orthographicSize, which the iso camera zooms itself.
            cam.gameObject.AddComponent<ScreenShake>();

            // The isometric apartment (Deniz's boxes + furniture), front door on the right wall.
            var door = new GameObject("FrontDoor").transform;
            door.position = new Vector3(IsoApartment.Width, 0f, 1.5f);
            var apartment = new GameObject("Apartment (isometric)").AddComponent<IsoApartment>();
            apartment.sun = sun;
            apartment.cam = cam;
            apartment.frontDoor = door;

            // The morning routine. Props in Deniz's box style; each lists the tile Edmund stands on
            // and the floor it occupies (x0, z0, x1, z1).
            const float k = 0.55f;
            var stations = new List<Station>
            {
                MakeStation("Shower", StationKind.Shower, new Vector3(12.5f, 0f, 8.6f), "Happy", k, new TaskSpec
                {
                    name = "Take shower", keys = new[] { "H", "C", "S" }, patient = true, waitForRelease = true,
                }),
                MakeStation("Coffee", StationKind.Coffee, new Vector3(2.5f, 0f, 2.4f), "Love", k, new TaskSpec
                {
                    name = "Brew coffee", length = 3, beatsPerBalloon = 3f, waitForRelease = false,
                }),
                MakeStation("Breakfast", StationKind.Breakfast, new Vector3(5.0f, 0f, 2.4f), "Laughing", k, new TaskSpec
                {
                    name = "Make breakfast", length = 4, cursedIndices = new[] { 2 }, beatsPerBalloon = 2.5f, waitForRelease = false,
                }),
                MakeStation("Accordion", StationKind.Accordion, new Vector3(10.5f, 0f, 2.4f), "Amazed", k, new TaskSpec
                {
                    name = "Clean the accordion", length = 4, beatsPerBalloon = 2f, waitForRelease = false,
                }),
            };

            var flow = new GameObject("ApartmentGame").AddComponent<IsoApartmentGame>();
            flow.game = balloonGame;
            flow.edmund = rig;
            flow.cam = cam;
            flow.apartment = apartment;
            flow.keyboardRect = kbRect;
            flow.stations = stations;
            flow.standTiles = new List<Vector2Int> { new(12, 8), new(2, 1), new(5, 1), new(10, 1) };
            flow.blockedRects = new List<Vector4>
            {
                new(11.84f, 9f, 13.16f, 10f),   // shower back (he steps into the tray at 12,8)
                new(1.84f, 2.4f, 3.16f, 3.5f),  // coffee counter (kitchen island)
                new(4.56f, 2.4f, 5.44f, 3.5f),  // stove
                new(10.2f, 2.6f, 10.8f, 3.2f),  // accordion chair
            };
            flow.startTile = new Vector2Int(3, 6);
            flow.doorTile = new Vector2Int(13, 1);

            EditorSceneManager.SaveScene(scene, ScenePath);

            // Apartment first, then the street.
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log($"[Puppet] Built {ScenePath}");
        }

        static Station MakeStation(string name, StationKind kind, Vector3 pos, string face, float scale, TaskSpec task)
        {
            var go = new GameObject($"Station: {name}");
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * scale;
            var s = go.AddComponent<Station>();
            s.kind = kind;
            s.deniz3D = true;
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
