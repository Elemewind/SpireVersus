using MegaCrit.Sts2.Core.Runs;

namespace SpireVersus.Integration
{
    internal enum VersusTransport { Steam, Lan }
    internal enum DuelPreparation { ChooseInLobby, Drafted, Constructed, Randomized }

    internal sealed record VersusMode(string Title, string Description, GameMode GameMode, bool Checkpoints = false,
        bool Progressive = false)
    {
        public bool HasDuel => Checkpoints || Progressive;

        public static readonly VersusMode[] All =
        {
            new("Standard Race", "Race through separate Standard runs on the same seed. Finish first or outlast your opponent. There are no direct PvP fights.", GameMode.Standard),
            new("Blitz Race", "Race through separate runs using native Blitz progression and the same seed. Finish first or outlast your opponent, without direct PvP fights.", GameMode.Blitz),
            new("Standard PvP", "Build your own deck through a Standard run, then duel at act checkpoints using your eligible cards, relics and potions. You start with three lives and lose one per PvP defeat. The final showdown lasts until elimination.", GameMode.Standard, Checkpoints: true),
            new("Blitz PvP", "Use native Blitz progression to build your deck. Face your opponent at act checkpoints and enter a final showdown. Each player starts with three lives and loses one per PvP defeat.", GameMode.Blitz, Checkpoints: true),
            new("Progressive Duel", "Skip the map. Prepare an eight-card deck and a starting relic, then duel until one player loses all three lives. Add or upgrade a card after each round that both players survive.", GameMode.Standard, Progressive: true)
        };

        public static VersusMode FromLobby(GameMode gameMode, bool checkpoints, bool progressive) =>
            All[progressive ? 4 : (checkpoints ? 2 : 0) + (gameMode == GameMode.Blitz ? 1 : 0)];
    }

    internal sealed record VersusHostOptions(VersusMode Mode, VersusTransport Transport, byte HpMultiplier,
        DuelPreparation Preparation);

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
