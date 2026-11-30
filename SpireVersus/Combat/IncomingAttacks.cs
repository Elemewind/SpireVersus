using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SpireVersus.Combat
{
    // One queue per defender. The combat owner resolves on-hit effects between hits.
    public sealed class IncomingAttacks
    {
        private readonly Queue<IncomingHit> pending = new Queue<IncomingHit>();

        public int Count => pending.Count;

        public string FormatIntent()
        {
            var groups = new List<string>();
            int count = 0, previous = 0;
            void Flush()
            {
                if (count > 0) groups.Add(count == 1 ? previous.ToString() : $"{previous}\u00D7{count}");
            }
            foreach (var hit in pending)
            {
                if (count > 0 && previous != hit.Amount) { Flush(); count = 0; }
                previous = hit.Amount;
                count++;
            }
            Flush();
            return string.Join(" + ",groups);
        }

        public void Enqueue(ulong attackerId, int amount, Action<int> resolved = null, Func<int> settle = null)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            pending.Enqueue(new IncomingHit(attackerId, amount, resolved, null, settle));
        }

        internal Task<int> EnqueueResult(ulong attackerId, int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            pending.Enqueue(new IncomingHit(attackerId, amount, null, completion, null));
            return completion.Task;
        }

        // Consume one hit so the caller can handle reactions or lethal damage
        // before applying another. Clear remaining hits when the duel ends.
        public IncomingHit TakeNext() => pending.Dequeue();

        public void Clear()
        {
            while (pending.Count > 0) pending.Dequeue().Completion?.TrySetCanceled();
        }
    }

    public readonly struct IncomingHit
    {
        public ulong AttackerId { get; }
        public int Amount { get; }

        internal Action<int> Resolved { get; }

        internal TaskCompletionSource<int> Completion { get; }

        internal Func<int> Settle { get; }

        internal IncomingHit(ulong attackerId, int amount, Action<int> resolved, TaskCompletionSource<int> completion, Func<int> settle)
        {
            Settle = settle;
            Completion = completion;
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
