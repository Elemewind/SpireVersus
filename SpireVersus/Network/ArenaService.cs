using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Quality;
using MegaCrit.Sts2.Core.Multiplayer.Messages.Game.Flavor;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Platform;

namespace SpireVersus.Network
{
    // RunManager owns a disposable view of the match connection for one combat.
    // The match continues to pump the underlying Steam/ENet service across room changes.
    internal abstract class ArenaService : INetGameService, IDisposable
    {
        private readonly INetGameService net;
        private readonly Dictionary<Delegate, Action> registrations = new();
        private bool disposed;
        protected ArenaService(INetGameService net)
        {
            this.net = net;
            net.Disconnected += Lost;
        }
        public static ArenaService Borrow(INetGameService net) => net switch
        {
            INetHostGameService host => new Host(host),
            INetClientGameService client => new Client(client),
            _ => throw new ArgumentException("Native arena requires multiplayer.")
        };
        public ulong NetId => net.NetId;
        public bool IsConnected => !disposed && net.IsConnected;
        public bool IsGameLoading => net.IsGameLoading;
        public NetGameType Type => net.Type;
        public PlatformType Platform => net.Platform;
        public PeerVersionInfo LocalVersion => net.LocalVersion;
        public event Action<NetErrorInfo> Disconnected;
        private void Lost(NetErrorInfo info) => Disconnected?.Invoke(info);
        public void Update() { }
        public void SetBufferMessages(bool buffer) { }
        public void SetGameLoading(bool loading) { if (!disposed) net.SetGameLoading(loading); }
        public string GetRawLobbyIdentifier() => net.GetRawLobbyIdentifier();
        public ConnectionStats GetStatsForPeer(ulong peer) => net.GetStatsForPeer(peer);
        // Borrowed combat rooms have no shared exploration map. Native map nodes can
        // emit deferred drawing updates even after travel was disabled.
        private static bool ArenaMapUpdate<T>(T message) where T : INetMessage =>
            message is MapDrawingMessage or MapDrawingModeChangedMessage or ClearMapDrawingsMessage;

        public void SendMessage<T>(T message) where T : INetMessage
        {
            if (!disposed && !ArenaMapUpdate(message)) net.SendMessage(message);
        }
        public void SendMessage<T>(T message, ulong peer) where T : INetMessage
        {
            if (!disposed && !ArenaMapUpdate(message)) net.SendMessage(message, peer);
        }
        public void RegisterMessageHandler<T>(MessageHandlerDelegate<T> handler) where T : INetMessage
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            registrations.Add(handler, () => net.UnregisterMessageHandler(handler));
            try { net.RegisterMessageHandler(handler); }
            catch { registrations.Remove(handler); throw; }
        }
        public void UnregisterMessageHandler<T>(MessageHandlerDelegate<T> handler) where T : INetMessage
        {
            if (registrations.Remove(handler, out var remove)) remove();
        }
        public void Disconnect(NetError reason, bool now)
        {
            if (!disposed) net.Disconnect(reason, now);
        }
        public virtual void Dispose()
        {
            if (disposed) return;
            disposed = true;
            net.Disconnected -= Lost;
            foreach (var remove in registrations.Values) remove();
            registrations.Clear();
        }

        private sealed class Host : ArenaService, INetHostGameService
        {
            private readonly INetHostGameService host;
            public Host(INetHostGameService host) : base(host)
            {
                this.host = host;
                host.ClientConnected += Joined;
                host.ClientDisconnected += Left;
                host.ClientConnectionFailed += Failed;
            }
            public NetHost NetHost => host.NetHost;
            public IReadOnlyList<NetClientData> ConnectedPeers => host.ConnectedPeers;
            public event Action<ulong> ClientConnected;
            public event Action<ulong, NetErrorInfo> ClientDisconnected;
            public event Action<ulong, NetErrorInfo> ClientConnectionFailed;
            private void Joined(ulong id) => ClientConnected?.Invoke(id);
            private void Left(ulong id, NetErrorInfo info) => ClientDisconnected?.Invoke(id, info);
            private void Failed(ulong id, NetErrorInfo info) => ClientConnectionFailed?.Invoke(id, info);
            public void DisconnectClient(ulong id, NetError error, bool now, string reason) =>
                host.DisconnectClient(id, error, now, reason);
            public void SetPeerReadyForBroadcasting(ulong id) => host.SetPeerReadyForBroadcasting(id);
            public PeerVersionInfo? GetVersionInfoForPeer(ulong id) => host.GetVersionInfoForPeer(id);
            public override void Dispose()
            {
                host.ClientConnected -= Joined;
                host.ClientDisconnected -= Left;
                host.ClientConnectionFailed -= Failed;
                base.Dispose();
            }
        }

        private sealed class Client : ArenaService, INetClientGameService
        {
            private readonly INetClientGameService client;
            public Client(INetClientGameService client) : base(client)
            {
                this.client = client;
                client.ConnectionFailed += Failed;
            }
            public NetClient NetClient => client.NetClient;
            public void Initialize(NetClient transport, PlatformType platform) => client.Initialize(transport, platform);
            public void OnConnectedToHost() => client.OnConnectedToHost();
            public void OnDisconnectedFromHost(ulong id, NetErrorInfo info) => client.OnDisconnectedFromHost(id, info);
            public void OnPacketReceived(ulong id, byte[] packet, NetTransferMode mode, int channel) =>
                client.OnPacketReceived(id, packet, mode, channel);
            public event Action<NetErrorInfo> ConnectionFailed;
            private void Failed(NetErrorInfo info) => ConnectionFailed?.Invoke(info);
            public override void Dispose()
            {
                client.ConnectionFailed -= Failed;
                base.Dispose();
            }
        }
    }
}
