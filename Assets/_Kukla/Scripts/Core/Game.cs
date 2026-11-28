using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Kukla
{
    /// <summary>
    /// Oyunun tek giriş noktası. "Kukla" sahnesi açılınca kendiliğinden oluşur (bkz. Boot),
    /// kamera/ışık/arayüz/kuklayı kurar ve hikâyeyi (Story) coroutine olarak oynatır.
    /// </summary>
    public class Game : MonoBehaviour
    {
        public const string SceneName = "Kukla";

        public static Game I { get; private set; }

        public GameState State { get; private set; }
        public GameUi Ui { get; private set; }
        public CameraRig Cam { get; private set; }
        public Camera Camera { get; private set; }
        public Puppet Player { get; private set; }
        public Set Set { get; private set; }
        Light sun;
        public Light Sun => sun;
        readonly WorldBuilder world = new WorldBuilder();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string scene = SceneManager.GetActiveScene().name;
            // SampleScene boş URP şablonu; orada Play'e basılınca da oyun açılsın.
            if (scene != SceneName && scene != "SampleScene") return;
            if (FindAnyObjectByType<Game>() != null) return;
            Debug.Log("[Kukla] Oyun başlıyor (" + scene + ")");
            new GameObject("KuklaGame").AddComponent<Game>();
        }

        void Awake()
        {
            I = this;
            Camera = Camera.main;
            if (Camera == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                Camera = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Color.black;
            Camera.fieldOfView = 38f;
            Camera.nearClipPlane = 0.1f;
            Camera.farClipPlane = 200f;
            Cam = Camera.gameObject.AddComponent<CameraRig>();

            // Her ekranda 16:9 (ekibin letterbox kamerası) + şeritleri siyaha boyayan arka kamera
            if (Camera.GetComponent<PuppetGame.LetterboxCamera>() == null)
                Camera.gameObject.AddComponent<PuppetGame.LetterboxCamera>();
            var bars = new GameObject("Letterbox Bars Camera").AddComponent<Camera>();
            bars.transform.SetParent(transform, false);
            bars.clearFlags = CameraClearFlags.SolidColor;
            bars.backgroundColor = Color.black;
            bars.cullingMask = 0;
            bars.depth = Camera.depth - 10f;

            // Boyalı 2D görsellerin rengini bozmasın: sahnedeki bloom/tonemapping volume'unu kapat
            var volume = FindAnyObjectByType<UnityEngine.Rendering.Volume>();
            if (volume != null) volume.gameObject.SetActive(false);

            sun = FindAnyObjectByType<Light>();
            if (sun == null || sun.type != LightType.Directional)
            {
                sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;

            Ui = GameUi.Create(transform);
            Sfx.Init(gameObject);

            Player = Puppet.CreateEdmund("Edmund", null, true);
        }

        void Start() => StartChapter(Chapter.Day1);

        void OnDestroy()
        {
            if (I == this) I = null;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Update()
        {
            Inputs.Hook();
            if (Inputs.Pressed(Key.F5)) StartChapter(Chapter.Day1);
            else if (Inputs.Pressed(Key.F6)) StartChapter(Chapter.Day1Street);
            else if (Inputs.Pressed(Key.F7)) StartChapter(Chapter.Day2);
            else if (Inputs.Pressed(Key.F8)) StartChapter(Chapter.Final);
            if (State != null && State.Ended && Inputs.Pressed(Key.R)) StartChapter(Chapter.Day1);
        }

        public void StartChapter(Chapter c)
        {
            StopAllCoroutines();
            BalloonBridge.Cleanup(this);
            Ui.ResetAll();
            Player.ResetState();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;

            State = GameState.New(c);
            Player.SetCuts(State.ArmsCut, State.HeadCut, State.LegsCut);
            StartCoroutine(new Story(this).Run(c));
        }

        /// <summary>Mekânı kurar, kuklayı noktaya koyar, kamerayı ve ışığı ayarlar.</summary>
        public Set Goto(Location loc, string point)
        {
            Set = world.Build(loc, State);

            Player.StopAllCoroutines();
            Player.Walking = false;
            Player.SetSitInstant(false);
            Player.transform.rotation = Quaternion.identity;
            Player.transform.position = Set.P(point);
            Player.SetVisible(true);
            Player.SnapHand();

            Cam.Follow = Player.transform;
            Cam.MinX = Set.CamMinX;
            Cam.MaxX = Set.CamMaxX;
            Cam.Height = Set.CamHeight;
            Cam.LookHeight = Set.CamLook;
            Cam.Distance = Set.CamDistance;
            Cam.LeadX = 0f;
            Cam.Release();
            Cam.Snap();

            Camera.backgroundColor = Set.Bg;
            RenderSettings.ambientLight = Set.Ambient;
            sun.color = Set.Sun;
            sun.intensity = Set.SunIntensity;
            sun.transform.rotation = Quaternion.Euler(Set.SunEuler);
            return Set;
        }
    }
}
