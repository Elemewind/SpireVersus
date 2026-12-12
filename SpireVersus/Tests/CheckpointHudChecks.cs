using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using SpireVersus.Integration;
using SpireVersus.Network;

internal static class CheckpointHudChecks
{
    public static void Verify()
    {
        var type = typeof(RaceController).Assembly.GetType("SpireVersus.Integration.NativeSeries", true);
        var arena = type.Assembly.GetType("SpireVersus.Integration.ArenaRun", true);
        var exitRooms = (MethodInfo)arena.GetField("ExitRooms", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        if (exitRooms.DeclaringType != typeof(MegaCrit.Sts2.Core.Runs.RunManager) || exitRooms.ReturnType != typeof(Task))
            throw new Exception("Native room exit must be awaitable on this game build.");
        var check = type.GetMethod("IsReadyBuild", BindingFlags.Static | BindingFlags.NonPublic);
        var build = new CheckpointReady { Step = ArenaStep.Build, Act = 2, Round = 4, Final = true, Roster = new byte[1] };
        bool IsReady(CheckpointReady value) => (bool)check.Invoke(null, new object[] { value, 4, 2, true });
        if (!IsReady(build)) throw new InvalidOperationException("Valid current checkpoint should be ready.");
        var invalid = build;
        invalid.Round++;
        if (IsReady(invalid)) throw new InvalidOperationException("Future checkpoint should not be ready.");
        invalid.Round -= 2;
        if (IsReady(invalid)) throw new InvalidOperationException("Old checkpoint should not be ready.");
        invalid = build; invalid.Act--;
        if (IsReady(invalid)) throw new InvalidOperationException("Different act should not be ready.");
        invalid = build; invalid.Final = false;
        if (IsReady(invalid)) throw new InvalidOperationException("Mismatched final checkpoint should not be ready.");
        invalid = build; invalid.Roster = Array.Empty<byte>();
        if (IsReady(invalid)) throw new InvalidOperationException("Empty roster should not be ready.");
        invalid = build; invalid.Step = ArenaStep.Result;
        if (IsReady(invalid)) throw new InvalidOperationException("Result packets should not set readiness.");
        var wait = type.GetMethod("WaitForPeer", BindingFlags.Static | BindingFlags.NonPublic);
        var pending = new TaskCompletionSource<CheckpointReady>();
        using var cancel = new CancellationTokenSource();
        Task<CheckpointReady> Wait(ArenaStep step) => (Task<CheckpointReady>)wait.Invoke(null,
            new object[] { step, pending.Task, TimeSpan.Zero, cancel.Token });
        var preparation = Wait(ArenaStep.Build);
        if (preparation.IsCompleted) throw new Exception("Player preparation was timed out.");
        foreach (var step in new[] { ArenaStep.Armed, ArenaStep.Result })
        {
            try { Wait(step).GetAwaiter().GetResult(); throw new Exception("Missing protocol timeout."); }
            catch (TimeoutException) { }
        }
        cancel.Cancel();
        if (!preparation.IsCanceled) throw new Exception("Interrupted preparation remained pending.");
        Console.WriteLine("Passed checkpoint readiness, cancellation and bounded protocol waits.");
    }
}
