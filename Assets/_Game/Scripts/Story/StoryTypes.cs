using UnityEngine;

namespace PuppetGame.Story
{
    public enum LocationId { Home, Office, StorageRoom, Street, Alley, ManagerRoom, Corridor, Outside }

    public enum Chapter { Day1, Day1Street, Day2, Final }

    public enum StringGroup { Arms = 0, Head = 1, Legs = 2 }

    /// <summary>Gün, kesilen ipler ve ipuçları. Tek bir yerde tutulur.</summary>
    public class StoryState
    {
        public int Day = 1;
        public bool ArmsCut, HeadCut, LegsCut;
        public int DrawerNo;          // balon oyunundan sonraki ipucu: hangi çekmece
        public string Password;       // yönetici bilgisayarı (defterde yazıyor)
        public string SafeCode;       // kasa şifresi (gizli dosyada)
        public bool NotebookRead, FileOpened, Ended;

        static readonly string[] Passwords = { "kukla42", "ipler07", "patron1", "mesai99" };

        public static StoryState New(Chapter start)
        {
            var s = new StoryState
            {
                DrawerNo = Random.Range(1, 5),
                Password = Passwords[Random.Range(0, Passwords.Length)],
                SafeCode = Random.Range(1000, 10000).ToString(),
            };
            if (start >= Chapter.Day1Street) s.ArmsCut = true;
            if (start >= Chapter.Day2) { s.HeadCut = true; s.Day = 2; }
            if (start >= Chapter.Final) { s.LegsCut = true; s.NotebookRead = true; s.FileOpened = true; }
            return s;
        }

        public void SetCut(StringGroup g)
        {
            if (g == StringGroup.Arms) ArmsCut = true;
            else if (g == StringGroup.Head) HeadCut = true;
            else LegsCut = true;
        }
    }

    /// <summary>Denge ayarları tek yerde.</summary>
    public static class StoryTuning
    {
        public const float WalkSpeed = 4.2f;            // birim/sn (1 birim = 100 px)
        public const int BalloonStages = 1;             // balon oyununda kaç ip (1 = sadece Bronz)

        public const float RhythmSeconds = 40f;
        public const float RhythmBpm = 96f;
        public const int RhythmMistakes = 5;
        public const float RhythmWindow = 0.18f;
        public const float RhythmFallTime = 1.7f;

        public const float CursorSensitivity = 1f;

        public const float EscapeLength = 330f;
        public const float RunSpeed = 10f;
        public const float HandChaseSpeed = 9.2f;
    }
}
