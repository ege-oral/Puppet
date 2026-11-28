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

        bool tabWas;
        float lastSkip = -99f;
        [Tooltip("Real seconds between skips: one press = one section (no key bounce or repeat).")]
        public float cooldown = 0.35f;

        void Update()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var kb = Keyboard.current;
            bool tab = kb != null && kb.tabKey.isPressed;
            bool pressed = tab && !tabWas;
            tabWas = tab;
            if (!pressed || director.Busy || Time.realtimeSinceStartup - lastSkip < cooldown) return;
            if (cursorGame != null && cursorGame.Running) return; // its own Tab skip
            lastSkip = Time.realtimeSinceStartup;
            Skip();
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
