using System.Linq;
using Puppet.Apartment;
using Puppet.Prototype;
using PuppetGame;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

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
            set.minX = -20f;
            set.maxX = 10f;
            set.landingX = -2.2f;
            set.sun = sun;
            set.cam = cam;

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

            var stageCam = new GameObject("Stage Camera").AddComponent<StageCamera>();
            stageCam.walker = walker;
            stageCam.set = set;
            stageCam.walkCam = vcam;

            EditorSceneManager.SaveScene(scene, ScenePath);

            // The stage goes first in the build.
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log($"[Puppet] Built {ScenePath}");
        }
    }
}
