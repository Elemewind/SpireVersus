using System;
namespace SpireVersus.Combat
{
    public sealed class CheckpointSeries
    {
        private readonly int[] lives;
        public int Act { get; private set; }
        public int Round { get; private set; }
        public int Starter { get; private set; }
        public int Winner { get; private set; } = -1;
        public bool Final { get; private set; }
        public bool BothReady => local && remote;
        private bool local, remote;
        public int Lives(int seat) => lives[seat];

        public CheckpointSeries(int startingLives, int starter)
        {
            if (startingLives < 1 || (uint)starter > 1) throw new ArgumentOutOfRangeException();
            lives = new[]{startingLives, startingLives};
            Starter = starter;
        }

        public bool Ready(int act, bool final, bool mine)
        {
            if (act != Act || Winner >= 0 || (mine ? local : remote) ||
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
            if (!Final && Winner < 0) { Act++; local = remote = false; }
            return true;
        }
    }
}
