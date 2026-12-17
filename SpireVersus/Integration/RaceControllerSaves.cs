#if STS2_115
using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu;
using MegaCrit.Sts2.Core.Runs;
using SpireVersus.Network;
using SpireVersus.Save;

namespace SpireVersus.Integration
{
    public static partial class RaceController
    {
        private static MatchRecovery recovery;
        private static MatchSetup setup;
        private static SaveChannel saves;
        private static byte[] earlyRun;
        private static bool leavingSave;

        private static void BeginSaving()
        {
            checkpoints?.Restore(recovery);
            try
            {
                bool host = service.Type == NetGameType.Host;
                var rules = agreement.Rules;
                var mode = details.Mode;
                var entry = recovery?.Entry;
                var key = new byte[16];
                BitConverter.GetBytes(agreement.Session).CopyTo(key, 0);
                BitConverter.GetBytes(host ? service.NetId : opponent).CopyTo(key, 8);
                var identity = entry?.Identity ?? new SaveIdentity(new Guid(key),
                    host ? service.NetId : opponent, host ? opponent : service.NetId,
                    MatchRecovery.Build, ProgressMessage.CurrentProtocol);
                var settings = new SavedSettings(mode.Art.ToString(), details.Lan ? VersusTransport.Lan : VersusTransport.Steam,
                    agreement.HpMultiplier, details.Preparation, rules.StartingLives, rules.CheckpointMask,
                    rules.NoPotions, rules.ExtraEnergy, rules.TurnSeconds, mode.Progressive ? null : run.Rng.StringSeed)
                {
                    Race = rules.Race, Arena = rules.Arena, ProgressiveDeckSize = rules.Progressive.StartingDeckSize,
                    ProgressiveReward = rules.Progressive.Reward
                };
                setup = entry != null ? MatchRecovery.Setup(entry) : new MatchSetup(settings, agreement.Session,
                    run.AscensionLevel, (host ? details.LocalCharacter : details.Opponent).Id.Entry,
                    (host ? details.Opponent : details.LocalCharacter).Id.Entry);
                saves = new SaveChannel(MatchRecovery.Open(), identity, service, opponent, agreement.Session, entry?.Generation ?? 0);
                if (rules.Race.Goal == Combat.RaceGoal.TimedProgression && host)
                    saves.RefreshOnQuit = bytes =>
                    {
                        var seat = JsonSerializer.Deserialize<SeatData>(bytes);
                        var native = System.Text.Json.JsonSerializer.Deserialize<MegaCrit.Sts2.Core.Saves.SerializableRun>(
                            seat.Run, MegaCrit.Sts2.Core.Saves.JsonSerializationUtility.Options);
                        native.RunTime = Math.Max(native.RunTime, RunManager.Instance.RunTime);
                        return JsonSerializer.SerializeToUtf8Bytes(seat with { Run = NativeRunSnapshot.Encode(native) });
                    };
                saves.Error += message => { GD.PushWarning(message); feedback?.Notice(message); };
                saves.Leave += () =>
                {
                    leavingSave = true;
                    checkpoints?.Stop("Match saved");
                    Callable.From(() => _ = ExitSaved()).CallDeferred();
                };
                if (entry != null && entry.Progress.Boundary == SaveBoundary.Exploration)
                    CaptureBoundary(JsonSerializer.Deserialize<SeatData>(entry.NativeRun).Run, SaveBoundary.Exploration);
                else if (entry == null)
                {
                    var first = earlyRun ?? (mode.Progressive || run.VisitedMapCoords.Count == 0 ? CaptureSolo() : null);
                    if (first != null) CaptureBoundary(first, mode.Progressive ? SaveBoundary.Preparation : SaveBoundary.Exploration);
                }
                earlyRun = null;
            }
            catch (Exception e) { SaveError(e); }
        }

        private static async Task ExitSaved()
        {
            try
            {
                RunManager.Instance.IsPaused = false;
                await NGame.Instance.ReturnToMainMenu();
            }
            catch (Exception e) { leavingSave = false; SaveError(e); }
        }

        private static void SaveError(Exception e)
        {
            GD.PushError($"[Spire Versus] Checkpoint: {e}");
            if (saves != null) saves.Fail(e.Message);
            else feedback?.Notice("Match saving unavailable");
        }

        private static void ShowSave(NPauseMenuButton ____saveAndQuitButton)
        {
            if (!pumping) return;
            ____saveAndQuitButton.Visible = !interrupted && saves != null && !saves.Failed;
            if (____saveAndQuitButton.Visible) ____saveAndQuitButton.Enable();
        }

        private static bool SaveAndQuit()
        {
            if (!pumping) return true;
            try
            {
                if (saves == null || interrupted) feedback?.Notice("No active checkpoint");
                else saves.Quit();
            }
            catch (Exception e) { SaveError(e); }
            return false;
        }

        // The native room roll happens after advancing the coordinate and before
        // consuming encounter RNG. Capture that state, never a partial card play.
        private static void BeforeRoomRoll(RunManager __instance)
        {
            if (!launching || agreement == null || agreement.Progressive || interrupted ||
                __instance.ShouldSave || __instance.NetService is not NetSingleplayerGameService ||
                checkpoints?.InCombat == true || recovery?.Entry != null && !pumping) return;
            try
            {
                if (!pumping) earlyRun = NativeRunSnapshot.Encode(__instance.ToSave(null));
                else if (saves != null && __instance.DebugOnlyGetState() == run)
                    CaptureBoundary(CaptureSolo(), SaveBoundary.Exploration);
            }
            catch (Exception e) { SaveError(e); }
        }

        internal static byte[] CaptureSolo()
        {
            try
            {
                var manager = RunManager.Instance;
                if (saves == null || saves.Failed || manager.ShouldSave || manager.DebugOnlyGetState() != run ||
                    manager.NetService is not NetSingleplayerGameService) return null;
                return NativeRunSnapshot.Encode(manager.ToSave(null));
            }
            catch (Exception e) { SaveError(e); return null; }
        }

        private static SavedProgress CaptureBoundary(byte[] bytes, SaveBoundary boundary, SavedDuel duel = null, byte[] roster = null)
        {
            var series = checkpoints?.Snapshot();
            var progress = new SavedProgress(Enum.Parse<SavedMatchMode>(setup.Settings.Mode), run.Rng.StringSeed,
                JsonSerializer.SerializeToUtf8Bytes(setup), boundary, series?.CompletedRounds ?? 0,
                series?.HostLives, series?.GuestLives, duel);
            saves.Capture(progress, JsonSerializer.SerializeToUtf8Bytes(new SeatData(bytes, series, roster)));
            return progress;
        }

        internal static async Task SaveRound(byte[] bytes, byte[] roster, SavedDuel duel, CancellationToken token)
        {
            var channel = saves;
            if (bytes == null || channel == null || channel.Failed) return;
            try
            {
                var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                SavedProgress target = null;
                void Saved(SavedProgress p) { if (ReferenceEquals(p, target)) completion.TrySetResult(true); }
                void Failed(string reason) => completion.TrySetResult(false);
                channel.Saved += Saved;
                channel.Error += Failed;
                try
                {
                    target = CaptureBoundary(bytes, duel == null ? SaveBoundary.BetweenRounds : SaveBoundary.DuelStart, duel, roster);
                    await completion.Task.WaitAsync(TimeSpan.FromSeconds(35), token);
                }
                finally { channel.Saved -= Saved; channel.Error -= Failed; }
            }
            catch (Exception e) when (e is not OperationCanceledException) { SaveError(e); }
            token.ThrowIfCancellationRequested();
        }
    }
}
#endif
