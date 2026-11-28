using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using BalloonGameT = Puppet.Prototype.BalloonGame;

namespace PuppetGame.Story
{
    /// <summary>
    /// Minigame 1: Efe'nin balon oyunu ("Efe's Scene Puppet") ek sahne olarak yüklenir.
    /// O sırada hikâyenin tüm dünyası, kamerası, arayüzü ve EventSystem'i kapanır.
    /// İlk ip kopunca (StoryTuning.BalloonStages) sahne kapanır ve hikâye devam eder.
    /// </summary>
    public static class BalloonBridge
    {
        public const string ScenePath = "Assets/_Project/Scenes/Efe's Scene Puppet.unity";

        static Scene loaded;
        static StoryDirector hiddenFor;

        public static bool Available => SceneUtility.GetBuildIndexByScenePath(ScenePath) >= 0;

        public static IEnumerator Run(StoryDirector d, System.Action<bool> done)
        {
            if (!Available)
            {
                Debug.LogWarning("[Story] Balon oyunu sahnesi Build Settings'te yok: " + ScenePath);
                done(false);
                yield break;
            }

            yield return d.ui.Fade(1f, 0.3f);
            d.SetStoryVisible(false);
            hiddenFor = d;

            var op = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            while (op != null && !op.isDone) yield return null;
            loaded = SceneManager.GetSceneByPath(ScenePath);

            BalloonGameT game = null;
            if (loaded.IsValid() && loaded.isLoaded)
                foreach (var root in loaded.GetRootGameObjects())
                    if ((game = root.GetComponentInChildren<BalloonGameT>(true)) != null) break;
            if (game == null)
            {
                Debug.LogWarning("[Story] Balon oyunu yüklenemedi.");
                yield return Unload(d);
                done(false);
                yield break;
            }

            // Hikâye içinde Enter sahneyi yeniden yüklemesin; sadece ilk ip(ler) oynansın
            game.restartOnEnter = false;
            if (game.stages.Count > StoryTuning.BalloonStages)
                game.stages.RemoveRange(StoryTuning.BalloonStages, game.stages.Count - StoryTuning.BalloonStages);
            bool snapped = false;
            game.StringSnapped += _ => snapped = true;
            StoryInput.ClearText();

            bool skipped = false;
            while (!snapped && game.CurrentPhase != BalloonGameT.Phase.Free)
            {
                if (StoryInput.Skip) { skipped = true; break; }
                yield return null;
            }
            if (!skipped)
                for (float t = 0; t < 2.2f && !StoryInput.Skip; t += Time.deltaTime) yield return null;

            yield return Unload(d);
            done(true);
        }

        static IEnumerator Unload(StoryDirector d)
        {
            d.ui.SetFade(1f);
            if (loaded.IsValid() && loaded.isLoaded)
            {
                var op = SceneManager.UnloadSceneAsync(loaded);
                while (op != null && !op.isDone) yield return null;
            }
            loaded = default;
            d.SetStoryVisible(true);
            hiddenFor = null;
        }

        /// <summary>Bölüm atlanırken açık kalan balon sahnesini kapat.</summary>
        public static void Cleanup()
        {
            if (loaded.IsValid() && loaded.isLoaded) SceneManager.UnloadSceneAsync(loaded);
            loaded = default;
            if (hiddenFor != null) hiddenFor.SetStoryVisible(true);
            hiddenFor = null;
        }
    }
}
