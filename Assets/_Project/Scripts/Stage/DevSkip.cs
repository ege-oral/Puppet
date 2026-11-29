using Puppet.Prototype;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Puppet.Apartment
{
    /// <summary>
    /// Dev only (editor and development builds): Tab skips to the next section.
    ///   apartment -> office -> street -> next morning's apartment ... (3 days = 9 sections)
    ///   Day 3 street -> the contest is won and the finale starts; in Phase 1, Tab jumps to the door;
    ///   in the Phase 2 duel, Tab answers every round.
    /// Cheats (same builds), for whatever puzzle is running right now:
    ///   1 = solve it instantly (it reports success, so the story moves on as usual)
    ///   2 = restart it from the beginning
    ///   3 = skip to the next section (same as Tab)
    /// Skipping keeps the story consistent: the morning counts as done, a skipped scissors moment
    /// still cuts its string. (Inside Deniz's cursor game, Tab skips the minigame instead.)
    /// </summary>
    public class DevSkip : MonoBehaviour
    {
        public StageDirector director;
        public StageWalker walker;
        public ApartmentRoutine apartment;
        public OfficeRoutine office;
        public StreetPerformance performance;
        public StreetShop shop;
        public StreetContest contest;
        public FinaleBoss finale;
        public FinaleDuel duel;
        public CursorEscape cursorGame;
        [Tooltip("Cheat targets. Empty = found in the scene.")]
        public BalloonGame game;
        public SimonGame simon;
        public SignatureGame signature;

        bool tabWas, oneWas, twoWas, threeWas;
        float lastSkip = -99f;
        [Tooltip("Real seconds between skips: one press = one section (no key bounce or repeat).")]
        public float cooldown = 0.35f;

        void Update()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            bool tab = kb.tabKey.isPressed;
            bool one = kb.digit1Key.isPressed || kb.numpad1Key.isPressed;
            bool two = kb.digit2Key.isPressed || kb.numpad2Key.isPressed;
            bool three = kb.digit3Key.isPressed || kb.numpad3Key.isPressed;
            bool solve = one && !oneWas, restart = two && !twoWas;
            bool pressed = (tab && !tabWas) || (three && !threeWas);
            tabWas = tab; oneWas = one; twoWas = two; threeWas = three;

            if ((solve || restart) && Time.realtimeSinceStartup - lastSkip >= cooldown)
            {
                lastSkip = Time.realtimeSinceStartup;
                FindTargets();
                Debug.Log(solve ? $"[Dev] 1 solve: {Solve()}" : $"[Dev] 2 restart: {Restart()}");
                return;
            }
            if (!pressed || director.Busy || Time.realtimeSinceStartup - lastSkip < cooldown) return;
            if (cursorGame != null && cursorGame.Running) return; // its own Tab skip
            lastSkip = Time.realtimeSinceStartup;
            Skip();
        }

        void FindTargets()
        {
            if (game == null) game = FindAnyObjectByType<BalloonGame>();
            if (simon == null) simon = FindAnyObjectByType<SimonGame>();
            if (signature == null) signature = FindAnyObjectByType<SignatureGame>();
            if (cursorGame == null) cursorGame = FindAnyObjectByType<CursorEscape>();
        }

        /// <summary>Cheat: the puzzle running now succeeds. Returns what it did (for the log).</summary>
        public string Solve()
        {
            if (cursorGame != null && cursorGame.Running) return cursorGame.DevWin() ? "files opened" : "-";
            if (simon != null && simon.Running) return simon.DevWin() ? "drill done" : "-";
            if (signature != null && signature.Running) return signature.DevWin() ? "paper signed" : "-";
            if (game != null && game.InTask) return game.DevSolve() ? $"task '{game.CurrentTask?.name}' done" : "-";
            if (duel != null && duel.Active) { duel.DevWin(); return "duel won"; }
            if (finale != null && finale.Current == FinaleBoss.Phase.Run) { finale.DevSkipRun(); return "run done (at the door)"; }
            return "nothing running";
        }

        /// <summary>Cheat: the puzzle running now starts over. Returns what it did (for the log).</summary>
        public string Restart()
        {
            if (cursorGame != null && cursorGame.Running) return "the cursor game can't restart (Esc leaves it, walk back in)";
            if (simon != null && simon.Running) return simon.DevRestart() ? "drill restarted" : "-";
            if (signature != null && signature.Running) return signature.DevRestart() ? "paper restarted" : "-";
            if (game != null && game.InTask) return game.DevRestart() ? $"task '{game.CurrentTask?.name}' restarted" : "-";
            if (finale != null && finale.Current == FinaleBoss.Phase.Run) return finale.DevRestartRun() ? "run restarted" : "-";
            return "nothing running";
        }

        public void Skip()
        {
            var set = director.current;
            int day = director.Day;
            apartment.bubble?.Hide(); // the sets share one bubble: don't carry a line into the next set

            if (duel != null && duel.Active)
            {
                duel.DevWin();
                return;
            }
            if (finale != null && finale.Current != FinaleBoss.Phase.None)
            {
                finale.DevSkipRun();
                return;
            }
            if (set == apartment.set)
            {
                if (apartment.Night) { apartment.DevMorning(); director.DevJump(apartment.set); return; }
                apartment.DevFinishAll();
                director.DevJump(office.set);
            }
            else if (set == office.set)
            {
                office.DevFinishAll();
                director.DevJump(contest.street);
            }
            else if (set == contest.street)
            {
                performance.DevStop();
                if (day >= contest.contestDay) { contest.DevWin(); return; }
                if (day == 1) shop.DevBuy();
                // Home, asleep, and straight into the next morning.
                apartment.DevMorning();
                director.DevJump(apartment.set);
            }
            Debug.Log($"[Dev] Tab skip -> Day {director.Day}, {director.current.name}");
        }
    }
}
