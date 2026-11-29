using System;
using System.Collections.Generic;

namespace SpireVersus.Combat
{
    // One queue per defender. The combat owner resolves on-hit effects between hits.
    public sealed class IncomingAttacks
    {
        private readonly Queue<IncomingHit> pending = new Queue<IncomingHit>();

        public int Count => pending.Count;

        public void Enqueue(ulong attackerId, int amount, Action<int> resolved = null)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            pending.Enqueue(new IncomingHit(attackerId, amount, resolved));
        }

        // Consume one hit so the caller can handle reactions or lethal damage
        // before applying another. Clear remaining hits when the duel ends.
        public IncomingHit TakeNext() => pending.Dequeue();

        public void Clear() => pending.Clear();
    }

    public readonly struct IncomingHit
    {
        public ulong AttackerId { get; }
        public int Amount { get; }

        internal Action<int> Resolved { get; }

        internal IncomingHit(ulong attackerId, int amount, Action<int> resolved)
        {
            Resolved = resolved;
            AttackerId = attackerId;
            Amount = amount;
        }

        public int AbsorbedBy(int availableBlock)
        {
            if (availableBlock < 0) throw new ArgumentOutOfRangeException(nameof(availableBlock));
            return Math.Min(Amount, availableBlock);
        }
    }
}
