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
            AssignPaintedApartment(set);

            // The office, off to the side (sets never overlap; the hand carries him across).
            var office = new GameObject("Set: Office").AddComponent<OfficeSet>();
            office.transform.position = new Vector3(60f, 0f, 0f);
            AssignPaintedOffice(office);
            office.minX = -14f;
            office.maxX = 14f;
            office.landingX = -5f; // the second desk from the left, so he walks to the memo desk (x 0)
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
            street.judgeSprite = LoadSprite("Assets/_Game/Art/Characters/Judge.png");
            street.streetSprite = LoadSprite("Assets/_Game/Art/Backgrounds/BG_Street.png");
            street.streetRightSprite = LoadSprite("Assets/_Game/Art/Backgrounds/BG_StreetRight.png");
            street.paintedFloor = LoadRepeatingTexture(PaintedDir + "Street/StreetFloor.png");
            street.landingX = -12f; // Mortimer's pawnshop
            street.boothSprite = LoadSprite(PropsDir + "Prop_ContestBooth.png");
            street.posterSprite = LoadSprite(PropsDir + "Prop_ContestPoster.png");
            street.hatSprite = LoadSprite(PropsDir + "Prop_HatCoins.png");
            street.scissorsSprite = LoadSprite(PropsDir + "Prop_Scissors_Grey.png");
            street.priceTagSprite = LoadSprite(PropsDir + "Prop_Nameplate.png");
            street.mortimerSprite = LoadSprite("Assets/_Game/Art/Characters/Mortimer.png"); // null until it's drawn
            street.transform.position = new Vector3(120f, 0f, 0f);
            street.minX = -14f;
            street.maxX = 14f;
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
            finaleSet.theatreSprite = LoadSprite("Assets/_Game/Art/Backgrounds/BG_Theatre.png");
            finaleSet.curtainLSprite = LoadSprite(PropsDir + "Theatre_CurtainL.png");
            finaleSet.curtainRSprite = LoadSprite(PropsDir + "Theatre_CurtainR.png");
            finaleSet.valanceSprite = LoadSprite(PropsDir + "Theatre_Valance.png");
            const string fin = "Assets/_Game/Art/Finale/";
            finaleSet.backCurtainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(fin + "Finale_BackCurtain.png");
            finaleSet.stageFloorTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(fin + "Finale_StageFloor.png");
            finaleSet.flatASprite = LoadSprite(fin + "Finale_Flat_A.png");
            finaleSet.flatBSprite = LoadSprite(fin + "Finale_Flat_B.png");
            finaleSet.oldBedSprite = LoadSprite(fin + "Finale_OldBed.png");
            finaleSet.lampPostSprite = LoadSprite(fin + "Finale_LampPost.png");
            finaleSet.crateSprite = LoadSprite(fin + "Finale_Crate.png");
            finaleSet.sandbagSprite = LoadSprite(fin + "Finale_Sandbag.png");
            finaleSet.footlightSprite = LoadSprite(fin + "Finale_Footlight.png");
            finaleSet.doorClosedSprite = LoadSprite(fin + "Finale_Door_Closed.png");
            finaleSet.doorOpenSprite = LoadSprite(fin + "Finale_Door_Open.png");
            finaleSet.foregroundRailSprite = LoadSprite(fin + "Finale_ForegroundRail.png");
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
            MakeTimed(coffee, cook: 7f, window: 16f, "Coffee's ready!", "It boiled over!",
                new TaskSpec { name = "Pour coffee", length = 3, beatsPerBalloon = 2.5f, waitForRelease = false },
                new TaskSpec { name = "Mop up coffee", length = 4, cursedIndices = new[] { 1 }, beatsPerBalloon = 2f, waitForRelease = false });

            var breakfast = MakeStation(set.transform, "Breakfast", StationKind.Breakfast, 7.4f, "Laughing", k, new TaskSpec
            {
                name = "Crack eggs", length = 3, beatsPerBalloon = 2.5f, waitForRelease = false,
            });
            MakeTimed(breakfast, cook: 13f, window: 16f, "Breakfast!", "Burnt...",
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
                    // The morning's finale: a 4-key chord (known ghosting combos are avoided automatically).
                    name = "Clean the accordion", length = 4, beatsPerBalloon = 2f, waitForRelease = false,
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

            // The main theme, under the whole show.
            new GameObject("Theme Music").AddComponent<ThemeMusic>().theme =
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Art/Puppet Game Theme.mp3");
            routine.view = view;

            // Day title cards (Deniz's signs), full screen on black at the start of each day.
            var cardGo = new GameObject("Day Card", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var cardRect = (RectTransform)cardGo.transform;
            cardRect.SetParent(canvas.transform, false);
            cardRect.anchorMin = Vector2.zero;
            cardRect.anchorMax = Vector2.one;
            cardRect.offsetMin = cardRect.offsetMax = Vector2.zero;
            cardGo.GetComponent<UnityEngine.UI.Image>().enabled = false; // shown by DayCard at Play
            var dayCard = cardGo.AddComponent<DayCard>();
            dayCard.director = director;
            foreach (var n in new[] { "UI_Day1", "UI_Day2", "UI_Day3" })
                dayCard.cards.Add(LoadSprite("Assets/_Game/Art/UI/" + n + ".png"));

            // Busking on the street: bellows (Space) + melody, coins into the hat.
            var bellowsGo = new GameObject("Bellows");
            bellowsGo.SetActive(false); // Awake builds the UI: set refs first
            var bellows = bellowsGo.AddComponent<Bellows>();
            bellows.clock = clock;
            bellows.canvasRoot = (RectTransform)canvas.transform;
            bellows.accordionArt = LoadSprite(PropsDir + "Prop_Accordion.png"); // the drawn gauge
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
            hand.wallZ = 1.15f;
            hand.handArt = LoadSprite("Assets/_Game/Art/Characters/GiantHand.png");      // Deniz's hand + cross bar
            hand.sleeveArt = LoadSprite("Assets/_Game/Art/Characters/GiantHand_Sleeve.png");
            hand.gripArt = LoadSprite("Assets/_Game/Art/Characters/GiandHandGrip.png");   // clenched: squeezing/lifting Edmund // in front of the painted layers (transparent cards draw back-to-front by distance)

            // Day 2+: the hand stops just guiding (each move is a toggle for playtests).
            var interference = new GameObject("Hand Interference").AddComponent<HandInterference>();
            interference.walker = walker;
            interference.edmund = rig;
            interference.hand = hand;
            interference.routine = routine;
            interference.director = director;
            interference.canvasRoot = (RectTransform)canvas.transform;
            interference.stageCam = stageCam;

            // The finale: the grab, Phase 1 (shadow fists), then Phase 2 (the duel, below).
            var finale = new GameObject("Finale").AddComponent<FinaleBoss>();
            finale.walker = walker;
            finale.edmund = rig;
            finale.hand = hand;
            finale.stageCam = stageCam;
            finale.director = director;
            finale.finale = finaleSet;
            contest.finale = finale;

            // Phase 2: the accordion duel with the real hand at the door.
            var duel = new GameObject("Finale Duel").AddComponent<FinaleDuel>();
            duel.walker = walker;
            duel.edmund = rig;
            duel.hand = hand;
            duel.stageCam = stageCam;
            duel.finale = finale;
            duel.finaleSet = finaleSet;
            duel.performance = perform;
            duel.endCard = LoadSprite("Assets/_Game/Art/UI/UI_ToBeContinued.png");
            duel.bellows = bellows;
            duel.bubble = bubble;

            // Dev: Tab skips to the next section.
            var dev = new GameObject("Dev Skip (Tab)").AddComponent<DevSkip>();
            dev.director = director;
            dev.walker = walker;
            dev.apartment = routine;
            dev.office = officeRoutine;
            dev.performance = perform;
            dev.shop = shop;
            dev.contest = contest;
            dev.finale = finale;
            dev.duel = duel;
            dev.cursorGame = cursorGame;
            cursorGame.hand = hand;

            // Bake the sets, their props and the NPC puppets into the scene: visible and editable in
            // the Scene view (Play reuses them instead of rebuilding).
            foreach (var stageSet in Object.FindObjectsByType<StageSet>(FindObjectsSortMode.None)) stageSet.EnsureBuilt();
            foreach (var st in Object.FindObjectsByType<StreetSet>(FindObjectsSortMode.None)) st.DressShop(); // drawn shop art, baked too
            foreach (var fs in Object.FindObjectsByType<FinaleSet>(FindObjectsSortMode.None)) fs.DressFinale(); // drawn finale art too
            foreach (var station in Object.FindObjectsByType<Station>(FindObjectsSortMode.None)) station.EnsureBuilt();

            // Painted apartment: the coffee machine is in the painting, so the box counter goes.
            var apartment = Object.FindFirstObjectByType<ApartmentSet>();
            if (apartment != null && apartment.IsPainted)
                foreach (var st in Object.FindObjectsByType<Station>(FindObjectsSortMode.None))
                {
                    if (st.kind != StationKind.Coffee || st.Prop == null) continue;
                    foreach (var n in new[] { "Counter", "Machine", "Led", "Pot" })
                    {
                        var c = st.Prop.Find(n);
                        if (c != null) c.gameObject.SetActive(false);
                    }
                    var cup = st.Prop.Find("Cup");
                    if (cup != null) cup.localPosition = new Vector3(0.6f, 1.74f, 1.5f); // on the painted worktop
                }

            StageArtPatch.Apply(); // the latest drawings (silhouettes, empty chair)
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

        const string PaintedDir = "Assets/_Project/Art/Painted/";

        const string PropsDir = "Assets/_Game/Art/Props/";

        static void AssignPaintedApartment(ApartmentSet set)
        {
            ImportPainted("Apartment", 137f, set.paintedSprites, f => set.paintedFloor = f);
            set.calendarSprite = LoadSprite(PropsDir + "Prop_Calendar.png");
            set.bedBackSprite = LoadSprite(PropsDir + "Prop_BedBack.png");
            set.bedBlanketSprite = LoadSprite(PropsDir + "Prop_BedBlanket.png");
        }

        /// <summary>Office: the open-plan layers, Grimsby's furniture, and Deniz's Boss + coworker drawings.</summary>
        static void AssignPaintedOffice(OfficeSet set)
        {
            ImportPainted("Office", 131.7f, set.paintedSprites, f => set.paintedFloor = f);
            ImportPainted("Manager", 182.7f, set.managerSprites, null);
            set.grimsbySprite = LoadSprite("Assets/_Game/Art/Characters/Boss.png");
            set.scissorsSprite = LoadSprite(PropsDir + "Prop_Scissors_Grey.png");
            set.letterStackArt = LoadSprite(PropsDir + "Prop_LetterStack.png");
            set.inkwellArt = LoadSprite(PropsDir + "Prop_Inkwell.png");
            set.nameplateArt = LoadSprite(PropsDir + "Prop_Nameplate.png");
            set.monitorSprite = LoadSprite(PropsDir + "Prop_ManagerMonitor.png");
            set.exitDoorSprite = LoadSprite(PropsDir + "Office_ExitDoor.png");
            set.coworkerSprites.Clear();
            set.partitionSprite = LoadSprite(PropsDir + "Prop_OfficePartition.png");
            // Three desks: Coworker1, Coworker2, then Coworker3 once it's drawn (Coworker1 again until then).
            // (The old Edmund-looking "Coworker.png" is not used any more.)
            foreach (var n in new[] { "Coworker1", "Coworker2", "Coworker3" })
            {
                var sp = LoadSprite("Assets/_Game/Art/Characters/" + n + ".png");
                if (sp == null && n == "Coworker3") sp = LoadSprite("Assets/_Game/Art/Characters/Coworker1.png");
                if (sp != null) set.coworkerSprites.Add(sp);
            }
        }

        /// <summary>A texture set up to repeat (floors).</summary>
        static Texture2D LoadRepeatingTexture(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter imp &&
                (imp.textureType != TextureImporterType.Default || imp.wrapMode != TextureWrapMode.Repeat || !imp.mipmapEnabled))
            {
                imp.textureType = TextureImporterType.Default;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Sprite LoadSprite(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();

        /// <summary>Import the cut layers (Tools/cut_painting.py) of one set as sprites (Floor as a repeating texture).</summary>
        static void ImportPainted(string setName, float ppu, List<Sprite> into, System.Action<Texture2D> floor)
        {
            string dir = PaintedDir + setName;
            if (!AssetDatabase.IsValidFolder(dir)) return;
            into.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                bool isFloor = System.IO.Path.GetFileNameWithoutExtension(path) == "Floor";
                bool changed = false;
                if (isFloor)
                {
                    if (imp.textureType != TextureImporterType.Default || imp.wrapMode != TextureWrapMode.Repeat || imp.mipmapEnabled != true)
                    {
                        imp.textureType = TextureImporterType.Default;
                        imp.wrapMode = TextureWrapMode.Repeat;
                        imp.mipmapEnabled = true;
                        changed = true;
                    }
                }
                else
                {
                    var settings = new TextureImporterSettings();
                    imp.ReadTextureSettings(settings);
                    if (imp.textureType != TextureImporterType.Sprite || !Mathf.Approximately(imp.spritePixelsPerUnit, ppu) || settings.spriteMeshType != SpriteMeshType.FullRect || imp.mipmapEnabled)
                    {
                        imp.textureType = TextureImporterType.Sprite;
                        imp.spriteImportMode = SpriteImportMode.Single;
                        imp.spritePixelsPerUnit = ppu;
                        imp.mipmapEnabled = false;
                        imp.alphaIsTransparency = true;
                        imp.ReadTextureSettings(settings);
                        settings.spriteMeshType = SpriteMeshType.FullRect; // the wallpaper is drawn Tiled
                        settings.spriteAlignment = (int)SpriteAlignment.Center;
                        imp.SetTextureSettings(settings);
                        changed = true;
                    }
                }
                if (imp.maxTextureSize < 2048) { imp.maxTextureSize = 2048; changed = true; }
                if (changed) imp.SaveAndReimport();
                if (isFloor) floor?.Invoke(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
                else into.Add(AssetDatabase.LoadAssetAtPath<Sprite>(path));
            }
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
            // Drawn props (Deniz's style); the station falls back to boxes without them.
            (string file, float height) art = kind switch
            {
                StationKind.Shower => ("Prop_Shower", 4.6f),
                StationKind.Breakfast => ("Prop_Stove", 2.7f),
                StationKind.Accordion => ("Prop_AccordionChair", 2.35f),
                _ => (null, 0f),
            };
            if (art.file != null)
            {
                s.paintedSprite = LoadSprite(PropsDir + art.file + ".png");
                s.paintedHeight = art.height;
                if (kind == StationKind.Accordion) s.paintedPieceSprite = LoadSprite(PropsDir + "Prop_Accordion.png");
            }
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
