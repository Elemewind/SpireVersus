using MegaCrit.Sts2.Core.Runs;

namespace SpireVersus.Integration
{
    internal enum VersusTransport { Steam, Lan }
    internal enum DuelPreparation { ChooseInLobby, Drafted, Constructed, Randomized }

    internal sealed record VersusMode(string Title, string ShortDescription, string Description, VersusArt Art,
        GameMode GameMode, bool Checkpoints = false,
        bool Progressive = false)
    {
        public bool HasDuel => Checkpoints || Progressive;

        public string LobbySummary(bool lan, byte hpMultiplier, string hostAddress)
        {
            var connection = lan ? "LAN" : "Steam";
            var settings = HasDuel ? $" · 3 Lives · {hpMultiplier}× HP" : "";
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
                "Build your own deck through a Standard run, then duel at act checkpoints using your eligible cards, relics and potions. Both players start with three lives and lose one per PvP defeat. PvE defeat ends the match. The final showdown lasts until elimination.",
                VersusArt.StandardPvp, GameMode.Standard, Checkpoints: true),
            new("Blitz PvP", "Experience checkpoint-based PvP with Blitz progression.",
                "Progress through native Blitz and duel with your eligible deck, relics and potions at act checkpoints. Both players start with three lives and lose one per PvP defeat. PvE defeat ends the match. The final showdown lasts until elimination.",
                VersusArt.BlitzPvp, GameMode.Blitz, Checkpoints: true),
            new("Progressive Duel", "Fight successive duels and strengthen your deck between rounds.",
                "Skip the map. Prepare an eight-card deck and a starting relic, then duel until one player loses all three lives. Add or upgrade a card after each round that both players survive.",
                VersusArt.ProgressiveDuel, GameMode.Standard, Progressive: true)
        };

        public static VersusMode FromLobby(GameMode gameMode, bool checkpoints, bool progressive) =>
            All[progressive ? 4 : (checkpoints ? 2 : 0) + (gameMode == GameMode.Blitz ? 1 : 0)];
    }

    internal sealed record VersusHostOptions(VersusMode Mode, VersusTransport Transport, byte HpMultiplier,
        DuelPreparation Preparation, bool NativeDuel = false);

    internal sealed class VersusLobbyOptions
    {
        public VersusTransport Transport { get; set; }
        public byte HpMultiplier { get; set; } = 1;
        public DuelPreparation Preparation { get; set; }
        public VersusMode Mode { get; set; } = VersusMode.All[0];

        public VersusHostOptions ForHost() => new(Mode, Transport, Mode.HasDuel ? HpMultiplier : (byte)1,
            Mode.Progressive ? Preparation : DuelPreparation.ChooseInLobby);
    }
}
