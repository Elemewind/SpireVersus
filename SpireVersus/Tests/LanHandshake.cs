using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Connection;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Platform;
using SpireVersus.Integration;

internal static class LanHandshake
{
    private const ulong Host = 1;
    private const ulong Mobile = 0x62FF123456789ABC;

    // Keep the game's handshake manager and codec. Replace only packet transit so no
    // Godot scene, socket, or game process is needed to test the version checks.
    private sealed class Endpoint : IHandshakeHandler
    {
        internal Endpoint(NetGameType type, ulong id, PeerVersionInfo version)
        {
            Type = type;
            Id = id;
            Manager = new HandshakeManager(this, version, new PacketWriter());
        }

        private ulong Id { get; }
        public NetGameType Type { get; }
        internal readonly HandshakeManager Manager;
        internal Endpoint Peer;
        internal readonly Queue<byte[]> Inbox = new();
        internal bool Succeeded;
        internal bool Failed;

        public void SendHandshakeMessage(ulong peerId, PacketWriter writer)
        {
            if (peerId != Peer.Id) throw new InvalidOperationException("Wrong handshake recipient.");
            Peer.Inbox.Enqueue((byte[])writer.Buffer.Clone());
        }

        public void HandshakeSucceeded(ulong peerId, PeerVersionInfo version)
        {
            if (peerId != Peer.Id) throw new InvalidOperationException("Wrong successful peer.");
            Succeeded = true;
        }

        public void HandshakeFailed(ulong peerId, NetErrorInfo error)
        {
            if (peerId != Peer.Id) throw new InvalidOperationException("Wrong rejected peer.");
            Failed = true;
        }

        internal void Pump()
        {
            while (Inbox.TryDequeue(out var bytes))
            {
                var reader = new PacketReader();
                reader.Reset(bytes);
                Manager.HandshakeMessageReceived(Peer.Id, reader);
            }
        }
    }

    private static (bool Accepted, bool Rejected) Exchange(PeerVersionInfo desktop, PeerVersionInfo mobile)
    {
        var host = new Endpoint(NetGameType.Host, Host, desktop);
        var client = new Endpoint(NetGameType.Client, Mobile, mobile);
        host.Peer = client;
        client.Peer = host;
        try
        {
            host.Manager.BeginHandshakeFor(Mobile);
            client.Manager.BeginHandshakeFor(Host);
            client.Pump();
            host.Pump();
            return (host.Succeeded && client.Succeeded, host.Failed);
        }
        finally
        {
            host.Manager.AbortHandshake(Mobile);
            client.Manager.AbortHandshake(Host);
        }
    }

    private static bool SkipNativeLog() => false;

    internal static void Verify()
    {
        var desktop = new PeerVersionInfo
        {
#if STS2_115
            version = "v0.115.0",
#else
            version = "v0.114.0",
#endif
            branch = PlatformBranch.PublicBeta,
            idDatabaseHash = 100,
            gameplayAffectingMods = new List<string> { "Spire Versus" }
        };
        var mobile = desktop;
        mobile.branch = PlatformBranch.None;
        mobile.otherMods = new List<string> { "Android compatibility fixture" };

        var lan = typeof(RaceController).Assembly.GetType("SpireVersus.Integration.VersusLanHost", true);
        var port = (ushort)lan.GetField("Port", BindingFlags.NonPublic | BindingFlags.Static).GetRawConstantValue();
        var logHooks = new Harmony("SpireVersus.Tests.LanHandshake");
        try
        {
            // The managed probe has no Godot log sink.
            var quiet = new HarmonyMethod(typeof(LanHandshake), nameof(SkipNativeLog));
            logHooks.Patch(AccessTools.DeclaredMethod(typeof(Logger), "GetIsRunningFromGodotEditor"), prefix: quiet);
            foreach (var type in new[] { typeof(Log), typeof(Logger) })
                foreach (var name in new[] { "Info", "Warn", "Error", "Debug" })
                    logHooks.Patch(AccessTools.DeclaredMethod(type, name, new[] { typeof(string), typeof(int) }), prefix: quiet);

            var client = new ENetClientConnectionInitializer(Mobile, "127.0.0.1", port);
            if (port != 33771 || client.Platform != PlatformType.None || new NetHostGameService(desktop).Platform != PlatformType.None)
                throw new InvalidOperationException("The native LAN endpoints do not match the launcher's LAN default.");

            if (Exchange(desktop, mobile) != (true, false))
                throw new InvalidOperationException("Matching Windows and Android peer metadata was rejected.");
            var wrongVersion = mobile;
            wrongVersion.version = "v0.113.1";
            var wrongModelHash = mobile;
            wrongModelHash.idDatabaseHash++;
            var missingMod = mobile;
            missingMod.gameplayAffectingMods = null;
            foreach (var incompatible in new[] { wrongVersion, wrongModelHash, missingMod })
                if (Exchange(desktop, incompatible) != (false, true))
                    throw new InvalidOperationException("Native handshake accepted incompatible metadata.");
        }
        finally { logHooks.UnpatchAll(logHooks.Id); }
        Console.WriteLine("Passed native LAN handshake with distinct host/mobile IDs and matching metadata; rejected wrong version, model hash and missing gameplay mod.");
    }
}
