using System;

namespace SpireVersus.Combat
{
    // Never flows into an unrelated task. A host-pumped continuation re-enters explicitly.
    internal static class DuelThreadScope<T> where T : class
    {
        [ThreadStatic] private static T active;
        internal static T Active => active;

        internal static void Run(T owner, Action action)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            var previous = active;
            if (previous != null && !ReferenceEquals(previous,owner))
                throw new InvalidOperationException("Overlapping checkpoint contexts.");
            active = owner;
            try { action(); }
            finally { active = previous; }
        }
    }
}
