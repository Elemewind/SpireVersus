using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using SpireVersus.Combat;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    // The same initialization sequence used by RunManager on v0.114.0. Neither a new
    // ascension loadout nor a save-slot reload should be applied to an acquired build.
    internal sealed class ArenaRun : IDisposable
    {
        private static readonly MethodInfo SetState = StartupHooks.RequireDeclared(typeof(RunManager),
            "set_State", typeof(RunState));
        private static readonly MethodInfo SetLobby = StartupHooks.RequireDeclared(typeof(RunManager),
            "set_RunLobby", typeof(MegaCrit.Sts2.Core.Multiplayer.Game.Lobby.RunLobby));
        private static readonly MethodInfo Shared = StartupHooks.RequireDeclared(typeof(RunManager),
            "InitializeShared", typeof(INetGameService), typeof(PeerInputSynchronizer), typeof(bool),
            typeof(DateTimeOffset?), typeof(long), typeof(long), typeof(long), typeof(int));
        private static readonly MethodInfo Lobby = StartupHooks.RequireDeclared(typeof(RunManager),
            "InitializeRunLobby", typeof(INetGameService), typeof(RunState), typeof(IEnumerable<RunLobbyPlayer>));

        private readonly RunState solo;
        private readonly RunManager manager = RunManager.Instance;
        private ArenaService connection;
        private long elapsed;
        internal bool Switching { get; private set; }
        internal bool InCombat => connection != null;

        internal ArenaRun(RunState solo) { this.solo = solo; }

        private static readonly MethodInfo ExitRooms = StartupHooks.RequireDeclared(typeof(RunManager), "ExitCurrentRooms");

        private async Task Release(CancellationToken token)
        {
            // Unfocus the outgoing controls while LocalContext still owns their combat.
            NRun.Instance.SetCurrentRoom(new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
            await (Task)ExitRooms.Invoke(manager, null);
            token.ThrowIfCancellationRequested();
            Switching = true;
            try
            {
                // Detach this room's handlers before native cleanup disconnects its service.
                ReleaseConnection();
                manager.CleanUp(false);
                SetLobby.Invoke(manager, new object[] { null });
            }
            finally { Switching = false; }
        }

        private void Initialize(RunState state, INetGameService net, long runTime)
        {
            SetState.Invoke(manager, new object[] { state });
            Shared.Invoke(manager, new object[] { net, new PeerInputSynchronizer(net), false, null,
                DateTimeOffset.UtcNow.ToUnixTimeSeconds(), runTime, 0L, 0 });
            var seats = state.Players.Select(p => new RunLobbyPlayer { id = p.NetId, isModded = true }).ToArray();
            Lobby.Invoke(manager, new object[] { net, state, seats });
        }

#if STS2_115
        private static readonly MethodInfo Saved = StartupHooks.RequireDeclared(typeof(RunManager),
            "InitializeSavedRun", typeof(MegaCrit.Sts2.Core.Saves.SerializableRun));
        private static readonly MethodInfo EnterRoom = StartupHooks.RequireDeclared(typeof(RunManager),
            "EnterRoomInternal", typeof(MegaCrit.Sts2.Core.Rooms.AbstractRoom), typeof(bool));

        internal static async Task<RunState> Restore(MegaCrit.Sts2.Core.Saves.SerializableRun save, bool hold)
        {
            var manager = RunManager.Instance;
            if (manager.DebugOnlyGetState() != null) throw new InvalidOperationException("Another run is active.");
            var state = RunState.FromSerializable(save);
            var net = new NetSingleplayerGameService();
            SetState.Invoke(manager, new object[] { state });
            Shared.Invoke(manager, new object[] { net, new PeerInputSynchronizer(net), false, save.DailyTime,
                save.StartTime, save.RunTime, save.WinTime, save.NumReloads });
            Lobby.Invoke(manager, new object[] { net, state, new[] { new RunLobbyPlayer { id = net.NetId, isModded = true } } });
            Saved.Invoke(manager, new object[] { save });
            if (manager.ShouldSave) throw new InvalidOperationException("Versus requires a detached run.");
            if (!hold) await NGame.Instance.LoadRun(state, save.PreFinishedRoom);
            else
            {
                // A completed boss must not run again before the restored duel.
                await PreloadManager.LoadRunAssets(state.Players.Select(p => p.Character));
                await PreloadManager.LoadActAssets(state.Act);
                manager.Launch();
                NGame.Instance.RootSceneContainer.SetCurrentScene(NRun.Create(state));
                await manager.GenerateMap();
                await (Task)EnterRoom.Invoke(manager, new object[] { new MegaCrit.Sts2.Core.Rooms.MapRoom(), false });
                NMapScreen.Instance.SetTravelEnabled(false);
                NMapScreen.Instance.Close(false);
            }
            return state;
        }
#endif

        internal async Task<RunState> Bind(INetGameService net, ulong opponent, CheckpointPlayer local, CheckpointPlayer remote,
            string seed, int multiplier, int starter, Action<ulong> finish, CancellationToken token)
        {
            bool host = net.Type == NetGameType.Host;
            // RunState.CreateShared binds the deck owners exactly once.
            var mine = local.RestoreForRun(net.NetId);
            var theirs = remote.RestoreForRun(opponent);
            var players = host ? new[] { mine, theirs } : new[] { theirs, mine };
            foreach (var player in players)
            {
                var body = player.Creature;
                int max = PvpHealth.Scale(body.MaxHp, multiplier);
                body.SetMaxHpInternal(max);
                body.SetCurrentHpInternal(max);
            }
            var acts = solo.Acts.Select(a => a.CanonicalInstance.ToMutable()).ToArray();
            var state = RunState.CreateForNewRun(players, acts, Array.Empty<ModifierModel>(),
                GameMode.Standard, false, solo.AscensionLevel, seed);
            state.ExtraFields.StartedWithNeow = true;
            if (connection == null) elapsed = manager.RunTime;
            await Release(token);
            connection = ArenaService.Borrow(net);
            Initialize(state, connection, 0);
            NGame.Instance.RemoteCursorContainer.Initialize(manager.InputSynchronizer, players.Select(p => p.NetId));
            manager.GenerateRooms();
            NativeDuel.BeginRound(connection, opponent, starter, state, finish);
            return state;
        }

        internal async Task Enter(RunState state, CancellationToken token)
        {
            await NGame.Instance.LoadRun(state, null);
            token.ThrowIfCancellationRequested();
            if (manager.DebugOnlyGetState() != state || connection == null)
                throw new InvalidOperationException("The arena run changed before combat was entered.");
            NMapScreen.Instance.SetTravelEnabled(false);
            NMapScreen.Instance.Close(false);
            await manager.EnterMapCoord(state.Map.StartingMapPoint.coord);
        }

        internal async Task Resume(bool progressive, CancellationToken token)
        {
            await Release(token);
            Initialize(solo, new NetSingleplayerGameService(), elapsed);
            await PreloadManager.LoadRunAssets(solo.Players.Select(p => p.Character));
            token.ThrowIfCancellationRequested();
            await PreloadManager.LoadActAssets(solo.Act);
            token.ThrowIfCancellationRequested();
            if (manager.DebugOnlyGetState() != solo)
                throw new InvalidOperationException("The preparation or exploration run changed during resume.");
            manager.Launch();
            NGame.Instance.RootSceneContainer.SetCurrentScene(NRun.Create(solo));
            if (progressive)
            {
                await manager.LoadIntoLatestMapCoord(null);
                token.ThrowIfCancellationRequested();
                NMapScreen.Instance.SetTravelEnabled(false);
                NMapScreen.Instance.Close(false);
            }
            else await manager.EnterAct(solo.CurrentActIndex + 1, false);
        }

        public void Dispose() => ReleaseConnection();

        private void ReleaseConnection()
        {
            if (connection == null) return;
            // The native cursor container owns this room's input subscription.
            NGame.Instance.RemoteCursorContainer.Deinitialize();
            connection.Dispose();
            connection = null;
        }
    }
}
