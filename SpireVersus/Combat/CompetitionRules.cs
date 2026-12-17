using System;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace SpireVersus.Combat
{
    public enum RaceGoal : byte { Classic, ActSprint, Survival, TimedProgression }
    public enum RaceDecision : byte { Pending, HostWins, GuestWins, Draw }

    // Completed acts are counted separately from current act and floor. A player who
    // defeats the last boss has completed the last act even without entering a new one.
    public readonly record struct RaceSnapshot(int CompletedActs, int Floor, bool Finished, bool Defeated)
    {
        public bool IsValid(int actCount) =>
            actCount > 0 && CompletedActs >= 0 && CompletedActs <= actCount && Floor >= 0 &&
            !(Finished && Defeated) && (Finished == (CompletedActs == actCount));
    }

    public readonly record struct RaceRules(RaceGoal Goal = RaceGoal.Classic, byte TargetAct = 0, ushort TimeLimitSeconds = 0)
    {
        public string Caption => Goal switch
        {
            RaceGoal.ActSprint => $"Act Sprint · Act {TargetAct}",
            RaceGoal.TimedProgression => $"Timed Progression · {TimeLimitSeconds / 60} min",
            RaceGoal.Survival => "Survival",
            _ => "Classic"
        };

        public bool IsValid(int actCount) => actCount > 0 && Goal switch
        {
            RaceGoal.Classic or RaceGoal.Survival => TargetAct == 0 && TimeLimitSeconds == 0,
            RaceGoal.ActSprint => TargetAct > 0 && TargetAct <= actCount && TimeLimitSeconds == 0,
            RaceGoal.TimedProgression => TargetAct == 0 && TimeLimitSeconds is >= 60 and <= 3600,
            _ => false
        };

        // The host calls this with authoritative state. For Timed Progression, use
        // native run time and two snapshots from the same agreed cutoff generation.
        // A deadline by itself cannot award a win using a stale snapshot of one peer.
        public RaceDecision Decide(RaceSnapshot host, RaceSnapshot guest, int actCount,
            TimeSpan nativeElapsed, bool cutoffAcknowledged = false)
        {
            if (!IsValid(actCount) || !host.IsValid(actCount) || !guest.IsValid(actCount) || nativeElapsed < TimeSpan.Zero)
                throw new ArgumentException("Invalid race rules or progress snapshot.");

            if (host.Defeated || guest.Defeated) return DecidePair(guest.Defeated, host.Defeated);

            if (Goal == RaceGoal.ActSprint)
                return DecidePair(host.CompletedActs >= TargetAct, guest.CompletedActs >= TargetAct);

            if (Goal == RaceGoal.Survival)
                return host.Finished && guest.Finished ? RaceDecision.Draw : RaceDecision.Pending;

            var finish = DecidePair(host.Finished, guest.Finished);
            if (finish != RaceDecision.Pending || Goal == RaceGoal.Classic) return finish;
            if (nativeElapsed < TimeSpan.FromSeconds(TimeLimitSeconds) || !cutoffAcknowledged) return RaceDecision.Pending;

            int progress = host.CompletedActs.CompareTo(guest.CompletedActs);
            if (progress == 0) progress = host.Floor.CompareTo(guest.Floor);
            return progress == 0 ? RaceDecision.Draw : progress > 0 ? RaceDecision.HostWins : RaceDecision.GuestWins;
        }

        private static RaceDecision DecidePair(bool hostMetGoal, bool guestMetGoal) => (hostMetGoal, guestMetGoal) switch
        {
            (true, true) => RaceDecision.Draw,
            (true, false) => RaceDecision.HostWins,
            (false, true) => RaceDecision.GuestWins,
            _ => RaceDecision.Pending
        };
    }

    public enum DuelStartingPlayer : byte { Alternating, Randomized }

    public readonly record struct ArenaRules(DuelStartingPlayer StartingPlayer = DuelStartingPlayer.Alternating,
        byte RoundLimit = 0)
    {
        public bool IsValid => StartingPlayer is DuelStartingPlayer.Alternating or DuelStartingPlayer.Randomized &&
            RoundLimit <= 50;

        // A resumed match uses its original series seed with the committed duel index.
        // A transport lobby session regenerated on reconnect is unsuitable here.
        public int Starter(ulong seriesSeed, int duelIndex)
        {
            if (!IsValid || duelIndex < 0) throw new ArgumentException("Invalid arena rules or duel index.");
            if (StartingPlayer == DuelStartingPlayer.Alternating)
                return (int)((seriesSeed ^ (uint)duelIndex) & 1);

            Span<byte> input = stackalloc byte[12];
            BinaryPrimitives.WriteUInt64LittleEndian(input, seriesSeed);
            BinaryPrimitives.WriteInt32LittleEndian(input[8..], duelIndex);
            Span<byte> digest = stackalloc byte[32];
            SHA256.HashData(input, digest);
            return digest[0] & 1;
        }

        // Count complete regular turn pairs. The caller checks for lethal resolution
        // first, and should only call after the current turn's queued effects settle.
        public bool ReachedRoundLimit(int completedRegularTurns) =>
            IsValid && RoundLimit > 0 && completedRegularTurns >= 2 * RoundLimit;
    }

    public enum ProgressiveReward : byte { AddOrUpgrade, AddOnly, UpgradeOnly }

    public readonly record struct ProgressiveRules(byte StartingDeckSize, ProgressiveReward Reward)
    {
        public const byte MinimumDeckSize = 4;
        public const byte MaximumDeckSize = 16;
        public static ProgressiveRules Default { get; } = new(8, ProgressiveReward.AddOrUpgrade);
        public bool IsValid => StartingDeckSize is >= MinimumDeckSize and <= MaximumDeckSize &&
            Reward is ProgressiveReward.AddOrUpgrade or ProgressiveReward.AddOnly or ProgressiveReward.UpgradeOnly;

        public ProgressiveReward? AvailableReward(bool hasUpgradeableCards)
        {
            if (hasUpgradeableCards) return Reward;
            return Reward == ProgressiveReward.UpgradeOnly ? null : ProgressiveReward.AddOnly;
        }
    }
}
