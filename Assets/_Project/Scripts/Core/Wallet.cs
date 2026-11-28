namespace Puppet.Prototype
{
    /// <summary>Edmund's busking money. Coins are only earned on the street.</summary>
    public static class Wallet
    {
        public static int Coins { get; private set; }
        /// <summary>(new total, change)</summary>
        public static event System.Action<int, int> Changed;

        public static void Add(int amount)
        {
            if (amount == 0) return;
            Coins += amount;
            Changed?.Invoke(Coins, amount);
        }

        public static bool Spend(int amount)
        {
            if (Coins < amount) return false;
            Coins -= amount;
            Changed?.Invoke(Coins, -amount);
            return true;
        }

        public static void Reset() { Coins = 0; Changed?.Invoke(0, 0); }
    }
}
