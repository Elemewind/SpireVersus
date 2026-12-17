using SpireVersus.Combat;

namespace SpireVersus.Network
{
    public sealed record MatchRules(byte StartingLives = 3, byte CheckpointMask = 7,
        bool NoPotions = false, byte ExtraEnergy = 0, byte TurnSeconds = 0)
    {
        public static MatchRules Default { get; } = new();
        public RaceRules Race { get; init; }
        public ArenaRules Arena { get; init; }
        public ProgressiveRules Progressive { get; init; } = ProgressiveRules.Default;

        public bool IsValid(bool checkpoints, bool progressive, bool starter)
        {
            if (StartingLives is < 1 or > 10 || CheckpointMask is < 1 or > 7 ||
                ExtraEnergy > 3 || TurnSeconds is not (0 or 30 or 60 or 90 or 120) ||
                !Arena.IsValid || (!checkpoints && Arena != default) ||
                !Progressive.IsValid || ((!progressive || starter) && Progressive != ProgressiveRules.Default)) return false;
            if (!checkpoints && !progressive) return Race.IsValid(3) && this == (Default with { Race = Race });
            if (Race != default) return false;
            return !(checkpoints && progressive) && (checkpoints || CheckpointMask == 7) &&
                (!starter || (progressive && StartingLives == 3));
        }
    }
}
