using System;

namespace Puppet.Prototype
{
    /// <summary>How well a key was hit (Dropped = released too early).</summary>
    public enum Judgement { Perfect, Good, Miss, Dropped }

    /// <summary>
    /// Mode-agnostic feedback bus, so the puppet / camera react the same way no matter
    /// which input prototype (chart, balloon, ...) is driving them.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<Judgement> Judged;
        public static void Raise(Judgement j) => Judged?.Invoke(j);

        /// <summary>Arg: string index (0 = bronze, 1 = silver, 2 = gold).</summary>
        public static event Action<int> StringCut;
        public static void RaiseStringCut(int index) => StringCut?.Invoke(index);
    }

    /// <summary>Carries info between scenes.</summary>
    public static class GameFlow
    {
        /// <summary>True when the player comes from the apartment: the street skips its lessons.</summary>
        public static bool SkipLessons;
    }
}
