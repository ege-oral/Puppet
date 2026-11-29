using System.Linq;
using Puppet.Apartment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Puppet.PrototypeEditor
{
    /// <summary>
    /// Menu: Puppet ▸ Apply New Art to Efe's Stage (in place). Puts the latest drawings into the
    /// stage scene WITHOUT rebuilding it, so hand-made scene edits are kept: the close-up silhouettes
    /// (seats, footlights, fern, fly ropes) in every set, and the empty chair the accordion leaves.
    /// The scene builder runs the same thing at the end of a rebuild.
    /// </summary>
    public static class StageArtPatch
    {
        const string Props = "Assets/_Game/Art/Props/";

        [MenuItem("Puppet/Apply New Art to Efe's Stage (in place)")]
        static void ApplyMenu()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.path != StageSceneBuilder.ScenePath)
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                active = EditorSceneManager.OpenScene(StageSceneBuilder.ScenePath);
            }
            Apply();
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
            Debug.Log("[Puppet] New art applied to " + active.path + " (in place)");
        }

        [MenuItem("Puppet/Apply Office Exit Door (in place)")]
        static void ApplyExitDoorMenu()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.path != StageSceneBuilder.ScenePath)
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                active = EditorSceneManager.OpenScene(StageSceneBuilder.ScenePath);
            }
            var door = AssetDatabase.LoadAllAssetsAtPath(Props + "Office_ExitDoor.png").OfType<Sprite>().FirstOrDefault();
            foreach (var office in Object.FindObjectsByType<OfficeSet>(FindObjectsInactive.Include))
            {
                office.exitDoorSprite = door;
                office.ApplyExitDoor();
                EditorUtility.SetDirty(office);
            }
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
            Debug.Log("[Puppet] Office exit door applied (in place)");
        }

        public static void Apply()
        {
            Sprite S(string n) => AssetDatabase.LoadAllAssetsAtPath(Props + n + ".png").OfType<Sprite>().FirstOrDefault();
            var seats = S("Silhouette_Seats");
            var lamp = S("Silhouette_Lamp");
            var plant = S("Silhouette_Plant");
            var ropes = S("Silhouette_Ropes");
            if (seats != null && lamp != null && plant != null && ropes != null)
                foreach (var set in Object.FindObjectsByType<StageSet>(FindObjectsInactive.Include))
                {
                    set.ApplySilhouettes(seats, lamp, plant, ropes);
                    EditorUtility.SetDirty(set);
                }

            // The finale: the hand grabs him with its fingers, then comes with the iron cage.
            Sprite C(string n) => AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art/Characters/" + n + ".png").OfType<Sprite>().FirstOrDefault();
            foreach (var boss in Object.FindObjectsByType<FinaleBoss>(FindObjectsInactive.Include))
            {
                boss.grabOpenSprite = C("HandGrab_Open");
                boss.grabClosedSprite = C("HandGrab_Closed");
                boss.cageHandSprite = C("HandCage_0");
                // Gentler run: fewer, slower cages with a longer warning.
                boss.fistEveryStart = 2.4f;
                boss.fistEveryEnd = 1.5f;
                boss.telegraph = 1.25f;
                EditorUtility.SetDirty(boss);
            }
            foreach (var duel in Object.FindObjectsByType<FinaleDuel>(FindObjectsInactive.Include))
            {
                duel.cageStates = new[] { C("HandCage_0"), C("HandCage_1"), C("HandCage_2"), C("HandCage_3") };
                duel.cageAlone = C("Cage");
                duel.creditsBackdrop = AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art/UI/Menu/UI_MenuBackdrop.png").OfType<Sprite>().FirstOrDefault();
                duel.cageWaitSide = 1.6f; // beside him, fully in frame
                duel.stepOut = -2.6f; // out of the cage to the left, into the light
                EditorUtility.SetDirty(duel);
            }

            // The office exit door: the drawn, closed one instead of the slanted cut-out.
            var exitDoor = S("Office_ExitDoor");
            if (exitDoor != null)
                foreach (var office in Object.FindObjectsByType<OfficeSet>(FindObjectsInactive.Include))
                {
                    office.exitDoorSprite = exitDoor;
                    office.ApplyExitDoor();
                    EditorUtility.SetDirty(office);
                }

            var chair = S("Prop_Chair");
            foreach (var st in Object.FindObjectsByType<Station>(FindObjectsInactive.Include))
                if (st.kind == StationKind.Accordion && chair != null)
                {
                    st.paintedEmptySprite = chair;
                    EditorUtility.SetDirty(st);
                }
        }
    }
}
