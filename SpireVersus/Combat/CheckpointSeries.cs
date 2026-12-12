using System;
namespace SpireVersus.Combat
{
    public sealed class CheckpointSeries
    {
        private readonly int[] lives;
        // Zero denotes the continuing sequence of Progressive Duel rounds.
        private readonly int checkpointMask;

        public static int Reachable(int mask, int actCount) =>
            mask & ((1 << Math.Clamp(actCount, 0, 3)) - 1);

        public bool Includes(int act) => act is >= 0 and < 3 && (checkpointMask & (1 << act)) != 0;
        public bool LastSelected(int act) => Includes(act) && (checkpointMask >> (act + 1)) == 0;
        public int Act { get; private set; }
        public int Round { get; private set; }
        public int Starter { get; private set; }
        public int Winner { get; private set; } = -1;
        public bool Final { get; private set; }
        public bool BothReady => local && remote;
        private bool local, remote;
        public int Lives(int seat) => lives[seat];

        public CheckpointSeries(int startingLives, int starter, int checkpointMask = 0)
        {
            if (startingLives is < 1 or > 10 || (uint)starter > 1 || checkpointMask is < 0 or > 7)
                throw new ArgumentOutOfRangeException();
            this.checkpointMask = checkpointMask;
            if (checkpointMask != 0) while (!Includes(Act)) Act++;
            lives = new[]{startingLives, startingLives};
            Starter = starter;
        }

        public bool Ready(int act, bool final, bool mine)
        {
            if (act != Act || Winner >= 0 || (checkpointMask != 0 && final != LastSelected(act)) || (mine ? local : remote) ||
                ((local || remote) && final != Final)) return false;
            Final = final;
            if (mine) local = true; else remote = true;
            return true;
        }

        public bool Finish(int act, int round, int winner)
        {
            if (!BothReady || Winner >= 0 || Act != act || Round != round || (uint)winner > 1) return false;
            if (--lives[1-winner] == 0) Winner = winner;
            Round++;
            Starter = 1-Starter;
            if (!Final && Winner < 0)
            {
                do { Act++; } while (checkpointMask != 0 && !Includes(Act));
                local = remote = false;
            }
            return true;
        }
    }
}
