using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using BalloonGameT = Puppet.Prototype.BalloonGame;

namespace Kukla
{
    /// <summary>
    /// Minigame 1: Efe'nin balon/klavye oyunu ("Efe's Scene Puppet").
    /// Sahne ek (additive) olarak yüklenir. O sırada Kukla'nın kamerası, arayüzü ve EventSystem'i kapanır.
    /// Bronz ip kopunca sahne kapanır ve hikâye devam eder. Sahne yüklenemezse false döner (yedek: TypingGame).
    /// </summary>
    public static class BalloonBridge
    {
        public const string ScenePath = "Assets/_Project/Scenes/Efe's Scene Puppet.unity";

        /// <summary>Hikâyede ilk minigame kaç ip (aşama) sürsün. 1 = sadece Bronz.</summary>
        public const int Stages = 1;

        static Scene loaded;
        static bool hidden;

        public static bool Available => SceneUtility.GetBuildIndexByScenePath(ScenePath) >= 0;

        public static IEnumerator Run(Game g, System.Action<bool> done)
        {
            if (!Available)
            {
                Debug.LogWarning("[Kukla] Balon oyunu sahnesi Build Settings'te yok, yerine TypingGame oynanacak: " + ScenePath);
                done(false);
                yield break;
            }

            yield return g.Ui.Fade(1f, 0.3f);

            // Önce Kukla'yı tamamen gizle: Efe'nin kamerası her katmanı çizdiği için
            // ofis, kukla ve el görünmesin; iki EventSystem / AudioListener olmasın.
            Hide(g, true);
            var op = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            while (op != null && !op.isDone) yield return null;
            loaded = SceneManager.GetSceneByPath(ScenePath);
            if (!loaded.IsValid() || !loaded.isLoaded)
            {
                Debug.LogWarning("[Kukla] Balon oyunu sahnesi yüklenemedi, yerine TypingGame oynanacak.");
                Hide(g, false);
                done(false);
                yield break;
            }

            BalloonGameT game = null;
            foreach (var root in loaded.GetRootGameObjects())
            {
                game = root.GetComponentInChildren<BalloonGameT>(true);
                if (game != null) break;
            }
            if (game == null)
            {
                Debug.LogWarning("[Kukla] Sahnede BalloonGame bulunamadı.");
                yield return Unload(g);
                done(false);
                yield break;
            }

            // Hikâye içinde: Enter sahneyi yeniden yüklemesin, sadece ilk ip(ler) oynansın.
            game.restartOnEnter = false;
            if (game.stages.Count > Stages) game.stages.RemoveRange(Stages, game.stages.Count - Stages);

            bool snapped = false;
            game.StringSnapped += _ => snapped = true;

            Inputs.ClearText();

            bool skipped = false;
            while (!snapped && game.CurrentPhase != BalloonGameT.Phase.Free)
            {
                if (Inputs.Skip) { skipped = true; break; }
                yield return null;
            }

            // "İp koptu!" anını biraz göster
            if (!skipped)
                for (float t = 0; t < 2.2f && !Inputs.Skip; t += Time.deltaTime) yield return null;

            yield return Unload(g);
            done(true);
        }

        static void Hide(Game g, bool hide)
        {
            hidden = hide;
            if (g == null) return;
            if (g.Camera != null)
            {
                g.Camera.enabled = !hide;
                var listener = g.Camera.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = !hide;
            }
            if (g.Ui != null && g.Ui.Canvas != null) g.Ui.Canvas.enabled = !hide;
            var es = g.GetComponentInChildren<EventSystem>(true);
            if (es != null) es.gameObject.SetActive(!hide);
            if (g.Set != null && g.Set.Root != null) g.Set.Root.gameObject.SetActive(!hide);
            if (g.Player != null)
            {
                g.Player.gameObject.SetActive(!hide);
                if (g.Player.Hand != null) g.Player.Hand.gameObject.SetActive(!hide && g.Player.Body.gameObject.activeSelf);
            }
            if (g.Sun != null) g.Sun.enabled = !hide;
        }

        static IEnumerator Unload(Game g)
        {
            g.Ui.SetFade(1f);
            if (loaded.IsValid() && loaded.isLoaded)
            {
                var op = SceneManager.UnloadSceneAsync(loaded);
                while (op != null && !op.isDone) yield return null;
            }
            loaded = default;
            Hide(g, false);
        }

        /// <summary>Bölüm atlanırken (F5-F8) açık kalan balon sahnesini kapat.</summary>
        public static void Cleanup(Game g)
        {
            if (loaded.IsValid() && loaded.isLoaded) SceneManager.UnloadSceneAsync(loaded);
            loaded = default;
            if (hidden) Hide(g, false);
        }
    }
}
