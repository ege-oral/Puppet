using System.Collections.Generic;
using System.Linq;
using Puppet.Apartment;
using Puppet.Prototype;
using PuppetGame;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Puppet.PrototypeEditor
{
    /// <summary>
    /// Menu: Puppet ▸ Build Efe's Stage. The 2.5D side-view puppet theater: one scene, each
    /// environment is a set. Step 1: the apartment set, walking, and the Cinemachine camera.
    /// </summary>
    public static class StageSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Efe's Stage.unity";

        [MenuItem("Puppet/Build Efe's Stage")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Black bars behind the 16:9 game camera (same as the other scenes).
            var bars = new GameObject("Letterbox Bars Camera", typeof(Camera)).GetComponent<Camera>();
            bars.clearFlags = CameraClearFlags.SolidColor;
            bars.backgroundColor = Color.black;
            bars.cullingMask = 0;
            bars.depth = -10;
            bars.orthographic = true;

            // Main camera: perspective, driven by the Cinemachine brain.
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(LetterboxCamera), typeof(CinemachineBrain))
                .GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = false;
            var brain = cam.GetComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.8f);
            cam.gameObject.AddComponent<ScreenShake>();

            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();

            // The set.
            var set = new GameObject("Set: Apartment").AddComponent<ApartmentSet>();
            set.minX = -13f;
            set.maxX = 17f;
            set.landingX = -2.2f;
            set.exitOnLeft = false; // the front door, far right
            set.exitOpen = false;   // opens when the morning routine is done

            // The office, off to the side (sets never overlap; the hand carries him across).
            var office = new GameObject("Set: Office").AddComponent<OfficeSet>();
            office.transform.position = new Vector3(60f, 0f, 0f);
            office.minX = -14f;
            office.maxX = 14f;
            office.landingX = 0f;
            office.exitOnLeft = false;
            office.exitOpen = true;
            office.exitScene = "";
            office.background = new Color(0.05f, 0.06f, 0.07f);
            office.ambient = new Color(0.42f, 0.46f, 0.5f);
            office.sunColor = new Color(0.88f, 0.95f, 1f);
            office.sunIntensity = 0.9f;
            set.exitTo = office;

            // The evening street: Mortimer's pawnshop, the busking spot. Leaving it ends the day.
            var street = new GameObject("Set: Street").AddComponent<StreetSet>();
            street.transform.position = new Vector3(120f, 0f, 0f);
            street.minX = -14f;
            street.maxX = 14f;
            street.landingX = 0.5f;
            street.exitOnLeft = false;
            street.exitOpen = true;
            street.endsDay = true;
            street.exitTo = set; // home to bed: the next morning
            street.background = new Color(0.07f, 0.08f, 0.16f);
            street.ambient = new Color(0.38f, 0.36f, 0.48f);
            street.sunColor = new Color(1f, 0.72f, 0.5f);
            street.sunIntensity = 0.7f;
            office.exitTo = street;

            // The finale: a bare puppet-theatre stage (the hand drops him here after the gold cut).
            var finaleSet = new GameObject("Set: Finale").AddComponent<FinaleSet>();
            finaleSet.transform.position = new Vector3(200f, 0f, 0f);
            finaleSet.minX = -4f;
            finaleSet.maxX = 52f;
            finaleSet.landingX = 0f;
            finaleSet.exitOpen = false;
            finaleSet.background = new Color(0.01f, 0.01f, 0.02f);
            finaleSet.ambient = new Color(0.22f, 0.18f, 0.2f);
            finaleSet.sunColor = new Color(1f, 0.85f, 0.65f);
            finaleSet.sunIntensity = 0.45f;

            // Edmund.
            var puppet = new GameObject("Puppet (Edmund)");
            puppet.transform.position = new Vector3(set.landingX, 0f, 0f);
            puppet.transform.localScale = Vector3.one * 0.55f;
            var rig = puppet.AddComponent<PuppetRig>();
            rig.art = BalloonSceneBuilder.LoadEdmundArt();
            var walker = puppet.AddComponent<StageWalker>();
            walker.rig = rig;
            walker.set = set;

            // Walk camera: low FOV perspective (flat-ish theater look with real parallax),
            // tilted slightly down so the floor reads.
            var cmGo = new GameObject("CM Walk", typeof(CinemachineCamera), typeof(CinemachinePositionComposer), typeof(CinemachineConfiner3D));
            cmGo.transform.rotation = Quaternion.Euler(5f, 0f, 0f);
            var vcam = cmGo.GetComponent<CinemachineCamera>();
            var lens = LensSettings.Default;
            lens.FieldOfView = 25f;
            lens.NearClipPlane = 0.3f;
            lens.FarClipPlane = 200f;
            vcam.Lens = lens;
            vcam.Priority = 10;
            var composer = cmGo.GetComponent<CinemachinePositionComposer>();
            composer.CameraDistance = 14f;
            composer.Damping = new Vector3(0.35f, 0.25f, 0.25f);
            composer.Lookahead.Enabled = false; // StageCamera leads instead (eased turnarounds)
            var comp = composer.Composition;
            comp.ScreenPosition = Vector2.zero;
            comp.DeadZone.Enabled = true;
            comp.DeadZone.Size = new Vector2(0.06f, 0.08f);
            composer.Composition = comp;
            var confiner = cmGo.GetComponent<CinemachineConfiner3D>();
            confiner.SlowingDistance = 1.2f; // ease into the set's walls instead of hitting them

            // Task camera: a little closer, Edmund's feet on the right third just above the keyboard,
            // the middle of the screen left free for the balloons.
            var taskGo = new GameObject("CM Task", typeof(CinemachineCamera), typeof(CinemachinePositionComposer), typeof(CinemachineConfiner3D));
            taskGo.transform.rotation = Quaternion.Euler(5f, 0f, 0f);
            var taskCam = taskGo.GetComponent<CinemachineCamera>();
            taskCam.Lens = lens;
            taskCam.Priority = 0;
            var taskComposer = taskGo.GetComponent<CinemachinePositionComposer>();
            taskComposer.CameraDistance = 13f;
            taskComposer.Damping = new Vector3(0.3f, 0.3f, 0.3f);
            var tc = taskComposer.Composition;
            tc.ScreenPosition = new Vector2(0.24f, 0.08f); // CM3: +y is DOWN the screen; feet just above the keyboard
            tc.DeadZone.Enabled = false;
            taskComposer.Composition = tc;
            taskGo.GetComponent<CinemachineConfiner3D>().SlowingDistance = 0.5f;

            var stageCam = new GameObject("Stage Camera").AddComponent<StageCamera>();
            stageCam.walker = walker;
            stageCam.set = set;
            stageCam.walkCam = vcam;
            stageCam.taskCam = taskCam;

            // ---- UI: canvas + Ege's keyboard (hidden below the screen until a task) ----
            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f; // in front of the closest foreground silhouette
            canvas.sortingOrder = 100; // over every world sprite (the hand is order 17)
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var sprites = BalloonSceneBuilder.LoadKeySprites();
            var kbGo = new GameObject("VirtualKeyboard", typeof(RectTransform), typeof(VirtualKeyboard));
            var kbRect = (RectTransform)kbGo.transform;
            kbRect.SetParent(canvas.transform, false);
            kbRect.anchoredPosition = new Vector2(0f, -820f);
            var keyboard = kbGo.GetComponent<VirtualKeyboard>();
            keyboard.EditorSetArt(sprites);
            EditorUtility.SetDirty(keyboard);

            // ---- Balloon system, driven by the routine ----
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
            balloonGame.restartOnEnter = false; // Enter must never reload the whole stage
            rig.clock = clock;

            var view = new GameObject("BalloonView").AddComponent<BalloonView>();
            view.game = balloonGame;
            view.keyboard = keyboard;
            view.canvasRoot = (RectTransform)canvas.transform;
            view.capSprites = sprites;

            // ---- The four tasks (free order; list order = the hand's preferred order) ----
            // Coffee and breakfast are timed: start them, they cook while you shower, come back to finish.
            const float k = 0.85f;
            var coffee = MakeStation(set.transform, "Coffee", StationKind.Coffee, 3.9f, "Love", k, new TaskSpec
            {
                name = "Kettle on", length = 2, beatsPerBalloon = 3f, waitForRelease = false,
            });
            MakeTimed(coffee, cook: 14f, window: 16f, "Coffee's ready!", "It boiled over!",
                new TaskSpec { name = "Pour coffee", length = 3, beatsPerBalloon = 2.5f, waitForRelease = false },
                new TaskSpec { name = "Mop up coffee", length = 4, cursedIndices = new[] { 1 }, beatsPerBalloon = 2f, waitForRelease = false });

            var breakfast = MakeStation(set.transform, "Breakfast", StationKind.Breakfast, 6.6f, "Laughing", k, new TaskSpec
            {
                name = "Crack eggs", length = 3, beatsPerBalloon = 2.5f, waitForRelease = false,
            });
            MakeTimed(breakfast, cook: 20f, window: 16f, "Breakfast!", "Burnt...",
                new TaskSpec { name = "Plate breakfast", length = 3, cursedIndices = new[] { 1 }, beatsPerBalloon = 2.5f, waitForRelease = false },
                new TaskSpec { name = "Scrape the pan", length = 5, cursedIndices = new[] { 1, 3 }, beatsPerBalloon = 2f, waitForRelease = false });

            var stations = new List<Station>
            {
                coffee,
                breakfast,
                MakeStation(set.transform, "Shower", StationKind.Shower, -10.4f, "Happy", k, new TaskSpec
                {
                    name = "Take shower", keys = new[] { "H", "C", "S" }, patient = true, waitForRelease = true,
                }),
                MakeStation(set.transform, "Accordion", StationKind.Accordion, 13.4f, "Amazed", k, new TaskSpec
                {
                    // The morning's finale: a 5-key chord (known ghosting combos are avoided automatically).
                    name = "Clean the accordion", length = 5, beatsPerBalloon = 2f, waitForRelease = false,
                }),
            };

            var routine = new GameObject("Apartment Routine").AddComponent<ApartmentRoutine>();
            routine.game = balloonGame;
            routine.walker = walker;
            routine.edmund = rig;
            routine.stageCam = stageCam;
            routine.set = set;
            routine.keyboardRect = kbRect;
            routine.stations = stations;

            // Bedtime (night only): hold the day's keys, then let go of them one by one.
            var bed = MakeStation(set.transform, "Bed", StationKind.Bed, -2.6f, "Sleepy", k, new TaskSpec
            {
                name = "Bedtime", length = 4, beatsPerBalloon = 4f, waitForRelease = false, releaseAfter = true,
            });
            bed.nightOnly = true;
            routine.bedStation = bed;

            var bubble = new GameObject("Speech Bubble").AddComponent<SpeechBubble>();
            bubble.gameObject.SetActive(false); // Awake builds the UI: set refs first
            bubble.canvasRoot = (RectTransform)canvas.transform;
            bubble.cam = cam;
            bubble.gameObject.SetActive(true);
            routine.bubble = bubble;

            // Carries Edmund between sets.
            var director = new GameObject("Stage Director").AddComponent<StageDirector>();
            director.walker = walker;
            director.stageCam = stageCam;
            director.current = set;
            director.sun = sun;
            director.cam = cam;
            routine.director = director;

            // Busking on the street: bellows (Space) + melody, coins into the hat.
            var bellowsGo = new GameObject("Bellows");
            bellowsGo.SetActive(false); // Awake builds the UI: set refs first
            var bellows = bellowsGo.AddComponent<Bellows>();
            bellows.clock = clock;
            bellows.canvasRoot = (RectTransform)canvas.transform;
            bellowsGo.SetActive(true);

            var perform = new GameObject("Street Performance").AddComponent<StreetPerformance>();
            perform.game = balloonGame;
            perform.walker = walker;
            perform.edmund = rig;
            perform.stageCam = stageCam;
            perform.director = director;
            perform.routine = routine;
            perform.street = street;
            perform.bubble = bubble;
            perform.bellows = bellows;
            perform.canvasRoot = (RectTransform)canvas.transform;

            // Mortimer's pawnshop: buy the bronze scissors, snip the bronze string.
            var shop = new GameObject("Street Shop").AddComponent<StreetShop>();
            shop.walker = walker;
            shop.edmund = rig;
            shop.street = street;
            shop.bubble = bubble;
            shop.stageCam = stageCam;
            shop.performance = perform;

            // Day 2+: the contest poster (gold scissors prize, entry fee) and the coin goal.
            var contest = new GameObject("Street Contest").AddComponent<StreetContest>();
            contest.walker = walker;
            contest.edmund = rig;
            contest.street = street;
            contest.bubble = bubble;
            contest.director = director;
            contest.performance = perform;
            contest.shop = shop;
            contest.canvasRoot = (RectTransform)canvas.transform;

            // The office: Grimsby's memos (command words) + signing his papers (Signature).
            var sigGo = new GameObject("Signature");
            var signature = sigGo.AddComponent<SignatureGame>();
            signature.keyboard = keyboard;
            signature.canvasRoot = (RectTransform)canvas.transform;
            var officeRoutine = new GameObject("Office Routine").AddComponent<OfficeRoutine>();
            officeRoutine.game = balloonGame;
            officeRoutine.signature = signature;
            var simonGo = new GameObject("Simon");
            var simon = simonGo.AddComponent<SimonGame>();
            simon.canvasRoot = (RectTransform)canvas.transform;
            officeRoutine.simon = simon;
            // Deniz's runaway cursor (ported), on Grimsby's computer.
            var cursorGame = new GameObject("Cursor Escape").AddComponent<CursorEscape>();
            cursorGame.canvasRoot = (RectTransform)canvas.transform;
            cursorGame.desktopBackground = AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art/Minigames/MG_Desktop.png").OfType<Sprite>().FirstOrDefault();
            officeRoutine.cursorGame = cursorGame;
            officeRoutine.walker = walker;
            officeRoutine.edmund = rig;
            officeRoutine.stageCam = stageCam;
            officeRoutine.set = office;
            officeRoutine.bubble = bubble;
            officeRoutine.director = director;
            officeRoutine.keyboardOwner = routine;
            officeRoutine.canvasRoot = (RectTransform)canvas.transform;

            // The puppeteer's hand on Edmund's control bar, its shadow on the back wall.
            var hand = new GameObject("Puppeteer Hand").AddComponent<PuppeteerHand>();
            hand.rig = rig;
            hand.wallZ = 2.42f;

            // Day 2+: the hand stops just guiding (each move is a toggle for playtests).
            var interference = new GameObject("Hand Interference").AddComponent<HandInterference>();
            interference.walker = walker;
            interference.edmund = rig;
            interference.hand = hand;
            interference.routine = routine;
            interference.director = director;
            interference.canvasRoot = (RectTransform)canvas.transform;

            // The finale: the grab, Phase 1 (shadow fists), Phase 2 next.
            var finale = new GameObject("Finale").AddComponent<FinaleBoss>();
            finale.walker = walker;
            finale.edmund = rig;
            finale.hand = hand;
            finale.stageCam = stageCam;
            finale.director = director;
            finale.finale = finaleSet;
            contest.finale = finale;
            cursorGame.hand = hand;

            // Bake the sets, their props and the NPC puppets into the scene: visible and editable in
            // the Scene view (Play reuses them instead of rebuilding).
            foreach (var stageSet in Object.FindObjectsByType<StageSet>(FindObjectsSortMode.None)) stageSet.EnsureBuilt();
            foreach (var station in Object.FindObjectsByType<Station>(FindObjectsSortMode.None)) station.EnsureBuilt();

            EditorSceneManager.SaveScene(scene, ScenePath);

            // The stage goes first in the build.
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log($"[Puppet] Built {ScenePath}");
        }

        // Stations stand a little in front of the back wall (z = 0.6); Edmund walks at z = 0.
        static readonly Dictionary<StationKind, string> Lines = new()
        {
            { StationKind.Shower, "Need a shower..." },
            { StationKind.Coffee, "Coffee. Now." },
            { StationKind.Breakfast, "Eggs!" },
            { StationKind.Accordion, "My old friend." },
            { StationKind.Bed, "Bedtime..." },
        };

        static void MakeTimed(Station s, float cook, float window, string readyLine, string burntLine, TaskSpec finish, TaskSpec burnt)
        {
            s.timed = true;
            s.cookSeconds = cook;
            s.readyWindow = window;
            s.readyLine = readyLine;
            s.burntLine = burntLine;
            s.finishTask = finish;
            s.burntTask = burnt;
        }

        static Station MakeStation(Transform parent, string name, StationKind kind, float x, string face, float scale, TaskSpec task)
        {
            var go = new GameObject($"Station: {name}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, 0f, 0.6f);
            go.transform.localScale = Vector3.one * scale;
            var s = go.AddComponent<Station>();
            s.kind = kind;
            s.deniz3D = true;
            s.faceOnDone = face;
            s.task = task;
            s.triggerRange = 1.1f;
            s.line = Lines[kind];
            s.todoName = kind switch
            {
                StationKind.Shower => "shower",
                StationKind.Coffee => "coffee",
                StationKind.Breakfast => "breakfast",
                StationKind.Bed => "sleep",
                _ => "accordion",
            };
            return s;
        }
    }
}
