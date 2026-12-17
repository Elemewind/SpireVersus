using MegaCrit.Sts2.Core.Runs;
using SpireVersus.Combat;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    internal enum VersusTransport { Steam, Lan }
    internal enum DuelPreparation { None, Drafted, Constructed, Randomized }

    internal sealed record VersusMode(string Title, string ShortDescription, string Description, VersusArt Art,
        GameMode GameMode, bool Checkpoints = false,
        bool Progressive = false)
    {
        public bool HasDuel => Checkpoints || Progressive;

        internal DuelPreparation ResolvePreparation(DuelPreparation saved) => Progressive
            ? saved == DuelPreparation.None ? DuelPreparation.Drafted : saved
            : DuelPreparation.None;

        public string LobbySummary(bool lan, byte hpMultiplier, string hostAddress, int startingLives = 3)
        {
            var connection = lan ? "LAN" : "Steam";
            var settings = HasDuel ? $" · {startingLives} {(startingLives == 1 ? "Life" : "Lives")} · {hpMultiplier}× HP" : "";
            var endpoint = lan && !string.IsNullOrWhiteSpace(hostAddress) ? $"\n{hostAddress}" : "";
            return $"{Title}\n{connection}{settings}{endpoint}";
        }

        public static readonly VersusMode[] All =
        {
            new("Standard Race", "Race through the Spire and outlast your opponent.",
                "Race through separate Standard runs on the same seed. Finish first or outlast your opponent. There are no direct PvP fights.",
                VersusArt.StandardRace, GameMode.Standard),
            new("Blitz Race", "Compete in a faster race using Blitz progression.",
                "Race through separate runs using native Blitz progression and the same seed. Finish first or outlast your opponent. There are no direct PvP fights.",
                VersusArt.BlitzRace, GameMode.Blitz),
            new("Standard PvP", "Climb the Spire and battle your opponent at act checkpoints.",
                "Build your own deck through a Standard run, then duel with your full build at the selected acts. Each decisive duel costs the loser one life. PvE defeat ends the match.",
                VersusArt.StandardPvp, GameMode.Standard, Checkpoints: true),
            new("Blitz PvP", "Experience checkpoint-based PvP with Blitz progression.",
                "Progress through native Blitz and duel with your full build at the selected acts. Each decisive duel costs the loser one life. PvE defeat ends the match.",
                VersusArt.BlitzPvp, GameMode.Blitz, Checkpoints: true),
            new("Progressive Duel", "Fight successive duels and strengthen your deck between rounds.",
                "Skip the map. Prepare a deck and starting relic, then duel until one player runs out of lives. Choose how decks improve between rounds.",
                VersusArt.ProgressiveDuel, GameMode.Standard, Progressive: true)
        };

        public static VersusMode FromLobby(GameMode gameMode, bool checkpoints, bool progressive) =>
            All[progressive ? 4 : (checkpoints ? 2 : 0) + (gameMode == GameMode.Blitz ? 1 : 0)];
    }

    internal sealed record VersusHostOptions(VersusMode Mode, VersusTransport Transport, byte HpMultiplier,
        DuelPreparation Preparation, bool NativeDuel = false)
    {
        public System.Guid? RestoreSlot { get; init; }
        public MatchRules Rules { get; init; } = MatchRules.Default;
        public string CustomSeed { get; init; }
        public bool ReuseSeedOnRematch { get; init; }
    }

    internal sealed class VersusLobbyOptions
    {
        public VersusTransport Transport { get; set; }
        public byte HpMultiplier { get; set; } = 1;
        public MatchRules Rules { get; set; } = MatchRules.Default;
        public DuelPreparation Preparation { get; set; }
        public VersusMode Mode { get; set; } = VersusMode.All[0];
        public string CustomSeed { get; set; }
        public bool ReuseSeedOnRematch { get; set; }

        public VersusHostOptions ForHost()
        {
            if (!VersusSeed.TryNormalize(CustomSeed, out string seed))
                throw new System.ArgumentException("Invalid shared seed.");
            return new(Mode, Transport, Mode.HasDuel ? HpMultiplier : (byte)1, Mode.ResolvePreparation(Preparation))
            {
                Rules = Mode.HasDuel ? Rules with
                {
                    CheckpointMask = Mode.Checkpoints ? Rules.CheckpointMask : (byte)7,
                    Progressive = Mode.Progressive ? Rules.Progressive : ProgressiveRules.Default
                } : MatchRules.Default with { Race = Rules.Race },
                CustomSeed = Mode.Progressive ? null : seed,
                ReuseSeedOnRematch = !Mode.Progressive && ReuseSeedOnRematch
            };
        }
    }
}
