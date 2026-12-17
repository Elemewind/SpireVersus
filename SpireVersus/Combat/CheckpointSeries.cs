using System;
using System.Globalization;
namespace SpireVersus.Combat
{
    public sealed record SeriesCheckpoint(int StartingLives, int InitialStarter, int Mask,
        int Act, int CompletedRounds, int HostLives, int GuestLives, bool Final, ulong MatchSeed);

    public sealed class CheckpointSeries
    {
        private readonly int startingLives;
        private readonly int initialStarter;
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
            this.startingLives = startingLives;
            initialStarter = starter;
            this.checkpointMask = checkpointMask;
            if (checkpointMask != 0) while (!Includes(Act)) Act++;
            lives = new[]{startingLives, startingLives};
            Starter = starter;
        }

        public string RoundSeed(ulong matchSeed) =>
            string.Create(CultureInfo.InvariantCulture, $"SV{matchSeed:X16}R{Round}");

        public SeriesCheckpoint Capture(ulong matchSeed)
        {
            if (matchSeed == 0) throw new ArgumentOutOfRangeException(nameof(matchSeed));
            if (Winner >= 0) throw new InvalidOperationException("A completed series cannot be saved as unfinished.");
            bool final = checkpointMask == 0 ? Final : LastSelected(Act);
            return new(startingLives, initialStarter, checkpointMask, Act, Round, lives[0], lives[1], final, matchSeed);
        }

        public static CheckpointSeries Restore(SeriesCheckpoint save)
        {
            ArgumentNullException.ThrowIfNull(save);
            var series = new CheckpointSeries(save.StartingLives, save.InitialStarter, save.Mask);
            if (save.MatchSeed == 0 || save.Act < 0 || save.CompletedRounds < 0 ||
                save.HostLives <= 0 || save.HostLives > save.StartingLives ||
                save.GuestLives <= 0 || save.GuestLives > save.StartingLives ||
                save.CompletedRounds != 2 * save.StartingLives - save.HostLives - save.GuestLives)
                throw new ArgumentException("Invalid saved series state.", nameof(save));

            int earlierActs = save.Act;
            if (save.Mask != 0)
            {
                if (!series.Includes(save.Act) || save.Final != series.LastSelected(save.Act))
                    throw new ArgumentException("Saved checkpoint does not match its schedule.", nameof(save));
                earlierActs = 0;
                for (int act = 0; act < save.Act; act++)
                    if (series.Includes(act)) earlierActs++;
            }
            if (save.CompletedRounds < earlierActs || (!save.Final && save.CompletedRounds != earlierActs))
                throw new ArgumentException("Saved round does not match its checkpoint.", nameof(save));

            series.Act = save.Act;
            series.Round = save.CompletedRounds;
            series.Final = save.Final;
            series.Starter = (save.InitialStarter + save.CompletedRounds) & 1;
            series.lives[0] = save.HostLives;
            series.lives[1] = save.GuestLives;
            // Readiness is renewed by both peers in the restored session.
            return series;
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
