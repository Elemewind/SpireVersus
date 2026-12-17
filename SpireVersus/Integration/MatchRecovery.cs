#if STS2_115
using System;
using System.IO;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Saves;
using SpireVersus.Network;
using SpireVersus.Save;
using SpireVersus.Combat;

namespace SpireVersus.Integration
{
    internal sealed record MatchSetup(SavedSettings Settings, ulong OriginalSession, int Ascension,
        string HostCharacter, string GuestCharacter);
    internal sealed record SeatData(byte[] Run, SeriesCheckpoint Series, byte[] Roster = null);
    internal sealed record ResumePacket(ResumeOffer Offer, string Proof);

    internal sealed class MatchRecovery
    {
        internal const string Build = "v0.115.0-5b7e59a8";
        internal static CheckpointJournal Open() => new(CheckpointStorage.ForMod());
        internal static MatchSetup Setup(MatchCheckpoint entry) =>
            JsonSerializer.Deserialize<MatchSetup>(entry.Progress.Rules) ?? throw new InvalidDataException();
        internal MatchCheckpoint Entry { get; private set; }
        internal SerializableRun Native { get; private set; }
        internal byte[] Roster { get; private set; }
        internal SeriesCheckpoint Series { get; private set; }
        private readonly Guid? selected;
        private readonly RaceAgreement agreement;
        private readonly bool host, lan;
        private readonly ulong local, peer;
        private CheckpointJournal journal;
        private readonly int? schema;
        private readonly ulong? soloId;
        private ResumeOffer other, advertised;
        internal MatchRecovery(RaceAgreement agreement, Guid? slot, bool host, bool lan, ulong local, ulong peer,
            CheckpointJournal journal = null, int? schema = null, ulong? soloId = null)
        {
            this.agreement = agreement; selected = slot; this.host = host; this.lan = lan;
            this.journal = journal; this.schema = schema; this.soloId = soloId;
            this.local = local; this.peer = peer;
        }

        // Bind each reply to this lobby and its sender role. LAN IDs are ephemeral.
        private string Proof(ulong session, bool fromHost)
        {
            var key = Convert.FromHexString(fromHost ? Entry.HostRunHash : Entry.GuestRunHash);
            return Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(
                $"{session:X16}/{Entry.Seal().Digest}/{(fromHost ? "host" : "guest")}")));
        }

        internal string Exchange(LobbyStep step, ulong session, string wire)
        {
            if (step == LobbyStep.Listening)
            {
                if (selected == null) return "";
                journal ??= Open();
                var offer = journal.Describe(selected.Value) ?? throw new InvalidDataException();
                advertised = offer;
                return JsonSerializer.Serialize(new ResumePacket(offer, ""));
            }
            if (string.IsNullOrEmpty(wire))
            {
                if (selected != null || Entry != null) throw new InvalidDataException();
                return "";
            }
            if (wire.Length > 2048 || (host && !selected.HasValue) || agreement.NativeDuel)
                throw new InvalidDataException();
            var packet = JsonSerializer.Deserialize<ResumePacket>(wire);
            var remote = packet.Offer;
            var id = remote.Identity;
            if (host && selected != id.Slot || remote.Seat != (host ? id.Guest : id.Host) ||
                (!lan && (remote.Seat != peer || id.OtherSeat(remote.Seat) != local)))
                throw new InvalidDataException();
            journal ??= Open();
            var candidate = journal.Resolve(id.Slot, remote.Seat, remote, Build, ProgressMessage.CurrentProtocol);
            if (Entry != null && Entry.Seal() != candidate.Seal()) throw new InvalidDataException();
            Entry = candidate;
            var setup = Setup(candidate);
            var options = new VersusLobbyOptions();
            setup.Settings.Apply(options);
            if (options.Mode.Art.ToString() != candidate.Progress.Mode.ToString() ||
                options.Mode.Checkpoints != agreement.Checkpoints || options.Mode.Progressive != agreement.Progressive ||
                options.Rules != agreement.Rules || options.HpMultiplier != agreement.HpMultiplier ||
                (byte)options.Preparation != agreement.Preparation || (options.Transport == VersusTransport.Lan) != lan)
                throw new InvalidDataException();
            var payload = JsonSerializer.Deserialize<SeatData>(candidate.NativeRun);
            Roster = payload.Roster;
            Series = payload.Series;
            if (options.Mode.HasDuel != (Series != null)) throw new InvalidDataException();
            if (Series != null)
            {
                var restored = CheckpointSeries.Restore(Series);
                if (candidate.Progress.Duel is { } duel &&
                    (Roster is not { Length: > 0 } || duel.InitialState.Length != 64 ||
                     !System.Security.Cryptography.SHA256.HashData(Roster).AsSpan().SequenceEqual(
                         duel.InitialState.AsSpan(host ? 0 : 32, 32)) ||
                     duel.Seed != restored.RoundSeed(Series.MatchSeed) ||
                     duel.StarterSeat != options.Rules.Arena.Starter(Series.MatchSeed, restored.Round)))
                    throw new InvalidDataException("Invalid saved duel roster, first player or seed.");
                if (Series.MatchSeed != setup.OriginalSession || Series.CompletedRounds != candidate.Progress.CompletedRounds ||
                    Series.HostLives != candidate.Progress.HostLives || Series.GuestLives != candidate.Progress.GuestLives)
                    throw new InvalidDataException();
            }
            Native = NativeRunSnapshot.Decode(payload.Run, schema ?? SaveManager.Instance.GetLatestSchemaVersion<SerializableRun>(),
                options.Mode.GameMode, candidate.Progress.Seed, setup.Ascension, soloId ?? new NetSingleplayerGameService().NetId);
            if (Native.Players[0].CharacterId.Entry != (host ? setup.HostCharacter : setup.GuestCharacter))
                throw new InvalidDataException("Saved character mismatch.");
            if (step == LobbyStep.Offer) other = remote;
            else
            {
                if (packet.Proof == null || packet.Proof.Length != 64 ||
                    !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(packet.Proof),
                        Encoding.ASCII.GetBytes(Proof(session, !host))) || !host && other != remote)
                    throw new InvalidDataException();
                journal.ConfirmResume(id.Slot, remote.Seat, remote, Entry.Seal(), Build, ProgressMessage.CurrentProtocol);
            }
            var mine = advertised ?? journal.Describe(id.Slot);
            return JsonSerializer.Serialize(new ResumePacket(mine, Proof(session, host)));
        }
    }
}
#endif
