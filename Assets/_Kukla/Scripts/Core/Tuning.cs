namespace Kukla
{
    /// <summary>Oyun dengesi için tek yer. Süreleri ve zorluğu buradan ayarla.</summary>
    public static class Tuning
    {
        // Minigame 1: Klavye koruma
        public const float TypingSeconds = 120f;   // süre dolunca oyun biter
        public const int TypingWords = 12;         // ya da bu kadar kelime yazılınca

        // Minigame 2: Ritim
        public const float RhythmSeconds = 40f;
        public const float RhythmBpm = 96f;
        public const int RhythmMistakes = 5;
        public const float RhythmWindow = 0.18f;   // saniye, ± isabet aralığı
        public const float RhythmFallTime = 1.7f;  // notanın ekranın üstünden çizgiye düşme süresi

        // Minigame 3: Kaçak imleç
        public const float CursorSensitivity = 1.0f;

        // Final: Kaçış
        public const float EscapeLength = 330f;    // ~33 sn
        public const float RunSpeed = 10f;
        public const float HandChaseSpeed = 9.2f;

        // Kilitli seçeneğe tıklayınca el imleci zorunlu seçeneğe çeksin mi?
        public const bool PullCursorToForcedChoice = true;
    }
}
