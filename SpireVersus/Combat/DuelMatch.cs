using System;

namespace SpireVersus.Combat
{
    public sealed class DuelMatch
    {
        private readonly int[] lives;
        private readonly int[] runHp = new int[2];
        private readonly int[] health = new int[2];
        private readonly int[] maxHp = new int[2];
        private readonly IncomingAttacks[] incoming = { new IncomingAttacks(), new IncomingAttacks() };
        private int nextStarter;
        private bool showdown;
        public bool InDuel { get; private set; }
        public int Active { get; private set; }
        public int Winner { get; private set; } = -1;
        public long Revision { get; private set; }
        public int Lives(int player) => lives[player];
        public int Health(int player) => health[player];
        public int PendingHits(int player) => incoming[player].Count;

        public DuelMatch(int startingLives, int initialStarter)
        {
            if (startingLives < 1) throw new ArgumentOutOfRangeException(nameof(startingLives));
            if ((uint)initialStarter > 1) throw new ArgumentOutOfRangeException(nameof(initialStarter));
            lives = new[] { startingLives, startingLives };
            nextStarter = initialStarter;
        }

        public void BeginCheckpoint(int hp0, int max0, int hp1, int max1, bool final)
        {
            if (InDuel || Winner >= 0) throw new InvalidOperationException();
            if (hp0 <= 0 || hp0 > max0 || hp1 <= 0 || hp1 > max1)
                throw new ArgumentOutOfRangeException();
            runHp[0] = hp0;
            runHp[1] = hp1;
            maxHp[0] = max0;
            maxHp[1] = max1;
            showdown = final;
            BeginRound();
        }

        private void BeginRound()
        {
            Array.Copy(maxHp, health, 2);
            foreach (var queue in incoming) queue.Clear();
            Active = nextStarter;
            nextStarter = 1 - nextStarter;
            InDuel = true;
            Revision++;
        }

        private void CheckTurn(int player, long revision)
        {
            if (!InDuel || player != Active || revision != Revision)
                throw new InvalidOperationException("Inactive player or stale action.");
        }

        public void QueueHit(int player, long revision, int amount) => QueueHit(player, revision, amount, null);

        public void QueueHit(int player, long revision, int amount, Action<int> resolved)
        {
            QueueHit(player,revision,amount,resolved,null);
        }

        internal void QueueHit(int player,long revision,int amount,Action<int> resolved,Func<int> settle)
        {
            CheckTurn(player, revision);
            incoming[1 - player].Enqueue((ulong)player, amount, resolved, settle);
            Revision++;
        }

        public System.Threading.Tasks.Task<int> QueueHitResult(int player, long revision, int amount)
        {
            CheckTurn(player, revision);
            var result = incoming[1-player].EnqueueResult((ulong)player, amount);
            Revision++;
            return result;
        }

        public void Abort()
        {
            InDuel = false;
            foreach (var queue in incoming) queue.Clear();
        }

        // Pure rules for basic attacks. The native adapter must supply actual Block.
        public void EndTurn(int player, long revision, int block)
        {
            if (block < 0) throw new ArgumentOutOfRangeException(nameof(block));
            EndTurn(player, revision, hit =>
            {
                int absorbed = hit.AbsorbedBy(block);
                block -= absorbed;
                return Math.Max(0, health[player] - (hit.Amount - absorbed));
            });
        }

        public void EndTurn(int player, long revision, Func<IncomingHit, int> resolveHp)
        {
            CheckTurn(player, revision);
            if (resolveHp == null) throw new ArgumentNullException(nameof(resolveHp));
            Revision++;
            var queue = incoming[player];
            while (queue.Count > 0)
            {
                var hit = queue.TakeNext();
                int before = health[player];
                try
                {
                    health[player] = hit.Settle != null ? hit.Settle() : resolveHp(hit);
                    int lost = Math.Max(0, before - health[player]);
                    hit.Completion?.TrySetResult(lost);
                    hit.Resolved?.Invoke(lost);
                }
                catch (Exception error)
                {
                    hit.Completion?.TrySetException(error);
                    Abort();
                    throw;
                }
                if (health[player] == 0)
                {
                    FinishDefeat(player);
                    return;
                }
            }
            Active = 1 - Active;
        }

        public void SyncActiveHp(int hp)
        {
            if (!InDuel || hp < 0 || hp > maxHp[Active]) throw new InvalidOperationException();
            health[Active] = hp;
            if (hp == 0) FinishDefeat(Active);
        }

        private void FinishDefeat(int player)
        {
            InDuel = false;
            foreach (var queue in incoming) queue.Clear();
            if (--lives[player] == 0)
                Winner = 1 - player;
            else if (showdown)
                BeginRound();
            else
                Array.Copy(runHp, health, 2);
        }
    }
}


