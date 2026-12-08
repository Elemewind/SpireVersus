using System;
using System.Text.Json;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace SpireVersus.Integration
{
    // The game uses the same solo net ID on both independent runs. Rebind only
    // the restored player to its lobby seat. The captured run remains untouched.
    public sealed class CheckpointPlayer
    {
        private readonly byte[] saved;
        private CheckpointPlayer(byte[] saved) { this.saved = saved; }

        internal byte[] Export() => (byte[])saved.Clone();
        internal static CheckpointPlayer Import(byte[] data) => new CheckpointPlayer((byte[])data.Clone());

        public static CheckpointPlayer Capture(Player player)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            return new CheckpointPlayer(JsonSerializer.SerializeToUtf8Bytes(
                player.ToSerializable(), JsonSerializationUtility.Options));
        }

        public Player Restore(ulong peerId)
        {
            var restored = RestoreForRun(peerId);
            // Legacy standalone fixtures have no parent RunState to assign owners.
            foreach (var card in restored.Deck.Cards) card.Owner = restored;
            return restored;
        }

        internal Player RestoreForRun(ulong peerId)
        {
            var record = JsonSerializer.Deserialize<SerializablePlayer>(saved, JsonSerializationUtility.Options);
            record.NetId = peerId;
            record.CurrentHp = record.MaxHp;
            var restored = Player.FromSerializable(record);
            var cards = restored.Deck.Cards;
            if (cards.Count != record.Deck.Count)
                throw new InvalidOperationException("Native restore changed the checkpoint deck size.");
            for (int i = 0; i < cards.Count; i++)
                if (!cards[i].Id.Equals(record.Deck[i].Id) ||
                    cards[i].CurrentUpgradeLevel != record.Deck[i].CurrentUpgradeLevel)
                    throw new InvalidOperationException($"Native restore changed checkpoint card {i} ({record.Deck[i].Id}).");
            return restored;
        }
    }
}



