using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.Blitz;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Runs;
using SpireVersus.Integration;

internal static class StartupTest
{
    private const string Owner = "SpireVersus.Race";
    private sealed record Registration(Type TargetType, string Target, string PatchType, string Patch, bool Prefix);

    private static IEnumerable<Registration> ExpectedHooks()
    {
        yield return new(typeof(NMultiplayerSubmenu), "_Ready", "VersusMenu", "AddEntry", true);
        yield return new(typeof(NJoinFriendScreen), "_Ready", "VersusDesktopJoin", "AddControls", false);

        foreach (var screen in new[] { typeof(NCharacterSelectScreen), typeof(NBlitzScreen) })
        {
            yield return new(screen, "AfterInitialized", "RaceController", "ShowOption", false);
            yield return new(screen, "_Process", "RaceController", "LobbyFrame", false);
            yield return new(screen, "CleanUpLobby", "RaceController", "LobbyClosed", false);
            yield return new(screen, "OnEmbarkPressed", "RaceController", "CanEmbark", true);
        }
        yield return new(typeof(NGame), "StartNewMultiplayerRun", "RaceController", "Launch", true);
        yield return new(typeof(RunManager), "CleanUp", "RaceController", "RunClosed", false);
        yield return new(typeof(RunManager), "EnterNextAct", "RaceController", "EnterNextAct", true);
        yield return new(typeof(RunManager), "OnEnded", "RaceController", "Ended", true);

        foreach (var (type, target, patch) in new (Type, string, string)[]
        {
            (typeof(Hook), "IterateCombatHookListeners", "CombatListeners"),
            (typeof(CombatManager), "get_Instance", "ResolveManager"),
            (typeof(CardPileCmd), "AddGeneratedCardsToCombat", "Generate"),
            (typeof(CreatureCmd), "Add", "AddOwnedCreature"),
            (typeof(CardCmd), "DiscardAndDraw", "DiscardAndDraw"),
            (typeof(CardSelectCmd), "FromHand", "FromHand"),
            (typeof(CardPileCmd), "Draw", "Draw"),
            (typeof(CombatState), "GetOpponentsOf", "Opponents"),
            (typeof(CombatState), "GetTeammatesOf", "Teammates"),
            (typeof(CardModel), "IsValidTarget", "ValidDuelTarget"),
            (typeof(AttackCommand), "Execute", "Attack"),
            (typeof(CreatureCmd), "GainBlock", "GrantBlock"),
            (typeof(PowerCmd), "Apply", "ApplyPower"),
            (typeof(CreatureCmd), "Damage", "PoisonDamage"),
            (typeof(PowerCmd), "Decrement", "Decrease"),
            (typeof(Cmd), "CustomScaledWait", "WaitDuringTick"),
            (typeof(PlayerCmd), "GainEnergy", "GainEnergy"),
            (typeof(PlayerCmd), "LoseEnergy", "LoseEnergy"),
            (typeof(PlayerCmd), "LoseStars", "LoseStars"),
            (typeof(PlayerCmd), "GainStars", "GrantStars"),
            (typeof(CreatureCmd), "TriggerAnim", "Animate")
        })
            yield return new(type, target, "NativeDuelEffects", patch, true);
    }

    private static void VerifyHooks(Registration[] expected)
    {
        var actual = new List<Registration>();
        foreach (var method in Harmony.GetAllPatchedMethods())
        {
            var info = Harmony.GetPatchInfo(method);
            foreach (var (patches, prefix) in new[] { (info.Prefixes, true), (info.Postfixes, false) })
                foreach (var patch in patches.Where(p => p.owner == Owner))
                {
                    if (patch.PatchMethod.DeclaringType.Assembly != typeof(RaceController).Assembly)
                        throw new InvalidOperationException($"Unexpected assembly for {patch.PatchMethod}.");
                    actual.Add(new(method.DeclaringType, method.Name, patch.PatchMethod.DeclaringType.Name,
                        patch.PatchMethod.Name, prefix));
                }
        }
        foreach (var hook in expected)
        {
            int count = actual.Count(patch => patch == hook);
            if (count != 1) throw new InvalidOperationException($"Expected exactly one {hook}, found {count}.");
        }
        if (actual.Count != expected.Length)
            throw new InvalidOperationException($"Found {actual.Count} hooks, expected {expected.Length}.");
    }

    private static void FirstTarget() { }
    private static void SecondTarget() { }
    private static void ValidPrefix() { }
    private static void InvalidPrefix(int nonexistentArgument) { }

    private static void VerifyRollback()
    {
        const string rollbackOwner = "SpireVersus.Tests.Rollback";
        var other = new Harmony("SpireVersus.Tests.Unrelated");
        var first = AccessTools.DeclaredMethod(typeof(StartupTest), nameof(FirstTarget));
        var second = AccessTools.DeclaredMethod(typeof(StartupTest), nameof(SecondTarget));
        other.Patch(first, prefix: new HarmonyMethod(typeof(StartupTest), nameof(ValidPrefix)));
        try
        {
            var type = typeof(RaceController).Assembly.GetType("SpireVersus.Integration.StartupHooks", true);
            var hooks = Activator.CreateInstance(type, new Harmony(rollbackOwner));
            var add = type.GetMethod("Add");
            add.Invoke(hooks, new object[] { first, typeof(StartupTest), nameof(ValidPrefix), true });
            add.Invoke(hooks, new object[] { second, typeof(StartupTest), nameof(InvalidPrefix), true });
            try
            {
                type.GetMethod("Apply").Invoke(hooks, null);
                throw new InvalidOperationException("Accepted a prefix with an invalid argument.");
            }
            catch (TargetInvocationException error) when (
                error.InnerException is InvalidOperationException failure && failure.Message.Contains(nameof(InvalidPrefix)))
            {
                if (Harmony.GetPatchInfo(first)?.Owners.Contains(other.Id) != true ||
                    new Harmony(rollbackOwner).GetPatchedMethods().Any())
                    throw new InvalidOperationException("Rollback left partial hooks or removed an unrelated owner's patch.");
            }
        }
        finally { other.Unpatch(first, HarmonyPatchType.All, other.Id); }
    }

    private static void VerifyModeOptions()
    {
        var assembly = typeof(RaceController).Assembly;
        var mode = assembly.GetType("SpireVersus.Integration.VersusMode", true);
        var options = assembly.GetType("SpireVersus.Integration.VersusLobbyOptions", true);
        var artwork = assembly.GetType("SpireVersus.Integration.VersusArtwork", true);
        var resourcePath = artwork.GetMethod("ResourcePath", BindingFlags.NonPublic | BindingFlags.Static);
        var artSlots = new HashSet<string> { (string)resourcePath.Invoke(null,
            new[] { Enum.Parse(resourcePath.GetParameters()[0].ParameterType, "Multiplayer") }) };
        var settings = Activator.CreateInstance(options);
        object Read(object instance, string name) => instance.GetType().GetProperty(name).GetValue(instance);
        void Write(string name, object value) => options.GetProperty(name).SetValue(settings, value);
        object Snapshot() => options.GetMethod("ForHost").Invoke(settings, null);

        if (Read(settings, "Transport").ToString() != "Steam")
            throw new InvalidOperationException("Steam must be the default.");
        Write("Transport", Enum.Parse(options.GetProperty("Transport").PropertyType, "Lan"));
        Write("HpMultiplier", (byte)3);
        Write("Preparation", Enum.Parse(options.GetProperty("Preparation").PropertyType, "Constructed"));

        var expected = new[] { "Standard Race", "Blitz Race", "Standard PvP", "Blitz PvP", "Progressive Duel" };
        var available = ((IEnumerable)mode.GetField("All").GetValue(null)).Cast<object>().ToArray();
        if (available.Length != expected.Length)
            throw new InvalidOperationException("Expected five public modes.");
        for (int i = 0; i < available.Length; i++)
        {
            Write("Mode", available[i]);
            var snapshot = Snapshot();
            var selected = Read(snapshot, "Mode");
            var name = (string)Read(selected, "Title");
            var description = (string)Read(selected, "Description");
            var art = (string)resourcePath.Invoke(null, new[] { Read(selected, "Art") });
            if (name != expected[i] || string.IsNullOrWhiteSpace(description) ||
                string.IsNullOrWhiteSpace((string)Read(selected, "ShortDescription")) ||
                !art.StartsWith("res://", StringComparison.Ordinal) || !artSlots.Add(art) ||
                Read(selected, "GameMode").ToString() != (i is 1 or 3 ? "Blitz" : "Standard") ||
                (bool)Read(selected, "Checkpoints") != (i is 2 or 3) || (bool)Read(selected, "Progressive") != (i == 4) ||
                Read(snapshot, "Transport").ToString() != "Lan" || (byte)Read(snapshot, "HpMultiplier") != (i < 2 ? 1 : 3) ||
                Read(snapshot, "Preparation").ToString() != (i == 4 ? "Constructed" : "ChooseInLobby"))
                throw new InvalidOperationException($"Incorrect route or settings for {name}.");

            string Summary(bool lan, string address) => (string)mode.GetMethod("LobbySummary")
                .Invoke(selected, new object[] { lan, (byte)3, address });
            string hostAddress = "192.0.2.1:33771";
            string summary = Summary(true, hostAddress);
            var settingsText = i < 2 ? "" : " · 3 Lives · 3× HP";
            if (summary != $"{name}\nLAN{settingsText}\n{hostAddress}" ||
                Summary(true, null) != $"{name}\nLAN{settingsText}" ||
                Summary(false, hostAddress) != $"{name}\nSteam{settingsText}")
                throw new InvalidOperationException($"Incorrect lobby caption for {name}.");
        }
        Console.WriteLine("Passed all five mode routes and captions, six independent artwork slots, Steam default and retained LAN settings.");
    }

    public static int Main()
    {
        try
        {
            if (Environment.Version.Major != 9)
                throw new InvalidOperationException($"Expected the game's .NET 9 runtime, got {RuntimeInformation.FrameworkDescription}.");
            var expected = ExpectedHooks().ToArray();
            RaceController.Initialize();
            VerifyHooks(expected);
            RaceController.Initialize();
            VerifyHooks(expected);
            VerifyRollback();
            VerifyModeOptions();
            Console.WriteLine($"Passed startup on {RuntimeInformation.FrameworkDescription} with {expected.Length} required hooks, no duplicate registrations and owner-scoped rollback.");
            LanHandshake.Verify();
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
