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
