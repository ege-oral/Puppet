using System;

namespace Puppet.Prototype
{
    /// <summary>
    /// Mode-agnostic feedback bus, so the puppet / camera react the same way no matter
    /// which input prototype (chart, balloon, ...) is driving them.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<Judgement> Judged;
        public static void Raise(Judgement j) => Judged?.Invoke(j);
    }
}
