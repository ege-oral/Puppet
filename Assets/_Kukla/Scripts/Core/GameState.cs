using UnityEngine;

namespace Kukla
{
    public enum Chapter { Day1, Day1Street, Day2, Final }

    public enum StringGroup { Arms = 0, Head = 1, Legs = 2 }

    /// <summary>Gün, kesilen ipler ve ipuçları. Tek bir yerde tutulur.</summary>
    public class GameState
    {
        public int Day = 1;
        public bool ArmsCut, HeadCut, LegsCut;

        public int DrawerNo;          // Minigame 1 ipucu: hangi çekmece
        public string Password;       // Yönetici bilgisayarı şifresi (defterde yazıyor)
        public string SafeCode;       // Kasa şifresi (gizli dosyada yazıyor)

        public bool NotebookRead;
        public bool FileOpened;
        public bool Ended;

        static readonly string[] Passwords = { "kukla42", "ipler07", "patron1", "mesai99" };

        public static GameState New(Chapter start)
        {
            var s = new GameState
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
}
