namespace SpireVersus.Network
{
    public sealed record MatchRules(byte StartingLives = 3, byte CheckpointMask = 7,
        bool NoPotions = false, byte ExtraEnergy = 0, byte TurnSeconds = 0)
    {
        public static MatchRules Default { get; } = new();

        public bool IsValid(bool checkpoints, bool progressive, bool starter)
        {
            if (StartingLives is < 1 or > 10 || CheckpointMask is < 1 or > 7 ||
                ExtraEnergy > 3 || TurnSeconds is not (0 or 30 or 60 or 90 or 120)) return false;
            if (!checkpoints && !progressive) return this == Default;
            return !(checkpoints && progressive) && (checkpoints || CheckpointMask == 7) &&
                (!starter || (progressive && StartingLives == 3));
        }
    }
}
