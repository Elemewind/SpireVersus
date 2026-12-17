using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using SpireVersus.Integration;
using SpireVersus.Combat;
using SpireVersus.Network;
using SpireVersus.Save;

public class RecoveryEndpoint : DispatchProxy
{
    private ulong id;
    private NetGameType role;
    private readonly Dictionary<Type,Delegate> handlers = new();
    private readonly Queue<object> outgoing = new();
    private static INetGameService Endpoint(ulong id, NetGameType role, out RecoveryEndpoint proxy)
    {
        var service = Create<INetGameService, RecoveryEndpoint>();
        proxy = (RecoveryEndpoint)service;
        proxy.id = id; proxy.role = role;
        return service;
    }

    protected override object Invoke(MethodInfo method, object[] args)
    {
        switch (method.Name)
        {
            case "get_NetId": return id;
            case "get_Type": return role;
            case "get_IsConnected": return true;
            case "RegisterMessageHandler": handlers.Add(method.GetGenericArguments()[0], (Delegate)args[0]); break;
            case "UnregisterMessageHandler": handlers.Remove(method.GetGenericArguments()[0]); break;
            case "SendMessage":
                var packet = (INetMessage)args[0];
                var writer = new PacketWriter();
                packet.Serialize(writer);
                var reader = new PacketReader();
                reader.Reset(writer.Buffer);
                var clone = (INetMessage)Activator.CreateInstance(packet.GetType());
                clone.Deserialize(reader);
                outgoing.Enqueue(clone);
                break;
            default: throw new Exception(method.Name);
        }
        return null;
    }

    private static void Pump(RecoveryEndpoint a, RecoveryEndpoint b)
    {
        for (int i = 0; i < 50; i++)
        {
            if (a.outgoing.Count + b.outgoing.Count == 0) return;
            if (a.outgoing.TryDequeue(out var packet))
                b.handlers[packet.GetType()].DynamicInvoke(packet, a.id);
            (a,b) = (b,a);
        }
        throw new Exception("Protocol did not settle");
    }

    private static CheckpointJournal Open(Dictionary<string,byte[]> files) => new(
        new CheckpointStorage(() => files.Keys, key => files.GetValueOrDefault(key),
            (key, bytes) => { files[key] = bytes; return true; }));

    private static void Verify(VersusMode mode, bool lan)
    {
        var host = Endpoint(11, NetGameType.Host, out var a);
        var guest = Endpoint(22, NetGameType.Client, out var b);
        var left = new Dictionary<string,byte[]>(); var right = new Dictionary<string,byte[]>();
        var id = new SaveIdentity(Guid.NewGuid(),11,22,MatchRecovery.Build,ProgressMessage.CurrentProtocol);
        var settings = new SavedSettings(mode.Art.ToString(),lan ? VersusTransport.Lan : VersusTransport.Steam,
            Preparation: mode.ResolvePreparation(DuelPreparation.None));
        var setup = new MatchSetup(settings, 101, 3, "IRONCLAD", "IRONCLAD");
        var series = mode.HasDuel ? new CheckpointSeries(3,1,mode.Progressive ? 0 : 3).Capture(101) : null;
        byte[] roster = { 1, 2, 3 };
        var digest = new byte[64];
        var hash = System.Security.Cryptography.SHA256.HashData(roster);
        hash.CopyTo(digest, 0); hash.CopyTo(digest, 32);
        var progress = new SavedProgress(Enum.Parse<SavedMatchMode>(settings.Mode),"SAMESEED",
            JsonSerializer.SerializeToUtf8Bytes(setup),mode.HasDuel ? SaveBoundary.DuelStart : SaveBoundary.Exploration,
            0,series?.HostLives,series?.GuestLives,mode.HasDuel ? new SavedDuel("SV0000000000000065R0",1,digest) : null);
        byte[] Payload(int seat, int counter)
        {
            var run = RunSnapshotChecks.NativeFixture(mode.HasDuel ? 0 : seat,seat+1,counter);
            run.GameMode = mode.GameMode;
            return JsonSerializer.SerializeToUtf8Bytes(new SeatData(NativeRunSnapshot.Encode(run),series,mode.HasDuel ? roster : null));
        }
        using var x = new SaveChannel(Open(left),id,host,22,101,0);
        using var y = new SaveChannel(Open(right),id,guest,11,101,0);
        int leftMenu = 0;
        x.Leave += () => leftMenu++;
        y.Leave += () => leftMenu++;
        x.Error += Console.Error.WriteLine;
        y.Error += Console.Error.WriteLine;
        x.Capture(progress,Payload(0,4));
        Pump(a,b);
        if (x.Generation != 0) throw new Exception("Unilateral checkpoint");
        y.Capture(progress,Payload(1,6));
        Pump(a,b);
        if (x.Generation != 1 || y.Generation != 1) throw new Exception("Missing commit");
        if (!mode.HasDuel)
        {
            y.Capture(progress,Payload(1,17));
            Pump(a,b);
            if (x.Generation != 2 || y.Generation != 2) throw new Exception("Asymmetric update failed");
        }
        y.Quit();
        Pump(a,b);
        if (leftMenu != 2 || a.handlers.Count + b.handlers.Count != 0) throw new Exception("Quit lifecycle failed");
        for (ulong attempt=0; attempt<2; attempt++)
        {
            ulong newPeer = lan ? 52 + attempt : 22;
            host = Endpoint(11,NetGameType.Host,out a);
            guest = Endpoint(newPeer,NetGameType.Client,out b);
            using var offer = new RaceAgreement(host,newPeer,102+attempt,mode.Checkpoints,mode.Progressive,1,false,
                MatchRules.Default,(byte)settings.Preparation);
            using var join = new RaceAgreement(guest,11,0);
            var h = new MatchRecovery(offer,id.Slot,true,lan,11,newPeer,Open(left),1,1);
            var g = new MatchRecovery(join,null,false,lan,newPeer,11,Open(right),1,1);
            offer.RecoveryHandshake = h.Exchange; join.RecoveryHandshake = g.Exchange;
            join.Announce();
            Pump(a,b);
            if (!offer.Ready || !join.Ready || offer.Session != 102+attempt || h.Entry.Seal() != g.Entry.Seal() ||
                h.Native.VisitedMapCoords.Count != 2 || g.Native.VisitedMapCoords.Count != 3 ||
                h.Series != series || g.Series != series) throw new Exception("Restore failed for "+mode.Title);
        }
        // A fresh lobby must fail closed if a seat lost its pages, or a
        // different Steam account tries to use the former guest's pages.
        for (var fault = 0; mode == VersusMode.All[0] && fault < 3; fault++)
        {
            ulong newPeer = fault == 1 ? 41UL : 22UL;
            if (lan && fault == 1) continue;
            host = Endpoint(11,NetGameType.Host,out a);
            guest = Endpoint(newPeer,NetGameType.Client,out b);
            using var offer = new RaceAgreement(host,newPeer,201,mode.Checkpoints,mode.Progressive,1,false,
                MatchRules.Default,(byte)settings.Preparation);
            using var join = new RaceAgreement(guest,11,0);
            var h = new MatchRecovery(offer,id.Slot,true,lan,11,newPeer,Open(left),1,1);
            var g = new MatchRecovery(join,null,false,lan,newPeer,11,Open(fault == 0 ? new() : right),1,1);
            offer.RecoveryHandshake = h.Exchange;
            join.RecoveryHandshake = (step, session, wire) =>
            {
                var packet = g.Exchange(step, session, wire);
                if (fault == 2 && step == LobbyStep.Offer)
                    packet = JsonSerializer.Serialize(JsonSerializer.Deserialize<ResumePacket>(packet) with { Proof = "invalid" });
                return packet;
            };
            join.Announce();
            Pump(a,b);
            if (offer.Ready || join.Ready || offer.Error == null || join.Error == null)
                throw new Exception("Invalid save, account or proof accepted");
        }
        Open(left).Delete(id.Slot);
        if (Open(left).Slots().Count != 0) throw new Exception("Deleted save remains visible");
    }

    public static int Main()
    {
        try
        {
            foreach(var mode in VersusMode.All) { Verify(mode,false); Verify(mode,true); }
            Console.WriteLine("Passed all five modes through two simulated recovery sessions per transport, native packets, independent runs, paired quit, LAN ID changes, cleanup and deletion. Rejected missing pages, wrong Steam identity and invalid proof.");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
