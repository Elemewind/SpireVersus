using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Transform2D = Godot.Transform2D;
using Vector2 = Godot.Vector2;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions;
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
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using SpireVersus.Integration;

internal static class StartupTest
{
    private const string Owner = "SpireVersus.Race";
    private sealed record Registration(Type TargetType, string Target, string PatchType, string Patch, bool? Prefix);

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
#if STS2_115
        yield return new(typeof(RunManager), "RollRoomTypeFor", "RaceController", "BeforeRoomRoll", true);
        yield return new(typeof(MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu.NPauseMenu), "OnSaveAndQuitButtonPressed", "RaceController", "SaveAndQuit", true);
        yield return new(typeof(MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu.NPauseMenu), "OnSubmenuOpened", "RaceController", "ShowSave", false);
#endif
        yield return new(typeof(RunManager), "CleanUp", "RaceController", "RunClosed", false);
        yield return new(typeof(RunManager), "EnterNextAct", "RaceController", "EnterNextAct", true);
        yield return new(typeof(RunManager), "SetStartedWithNeowFlag", "RaceController", "PreparationMap", false);
        yield return new(typeof(RunManager), "OnEnded", "RaceController", "Ended", true);

        var eyesPlay = AccessTools.DeclaredMethod(typeof(GoForTheEyes), "OnPlay");
        var eyesStateMachine = eyesPlay.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType;
        yield return new(eyesStateMachine, "MoveNext", "NativeDuel", "EyesIntentTranspiler", null);
        yield return new(typeof(GoForTheEyes), "get_ShouldGlowGoldInternal", "NativeDuel", "EyesGlow", true);
        foreach (var power in new[] { typeof(IntangiblePower), typeof(TemporaryThornsPower),
            typeof(WeakPower), typeof(FrailPower), typeof(VulnerablePower) })
            yield return new(power, "AfterSideTurnEnd", "NativeDuel", "MapDuelPowerBoundary", true);

        foreach (var (type, target, patch, prefix) in new (Type, string, string, bool)[]
        {
            (typeof(MegaCrit.Sts2.Core.Nodes.Multiplayer.NRemoteMouseCursorContainer), "UpdateCursorVisibility", "CursorVisibility", false),
            (typeof(MegaCrit.Sts2.Core.Nodes.Multiplayer.NRemoteMouseCursorContainer), "AddCursor", "CursorVisibility", false),
            (typeof(PotionModel), "EnqueueManualUse", "AllowManualPotion", true),
            (typeof(MegaCrit.Sts2.Core.Models.Potions.FairyInABottle), "ShouldDie", "FairyDeath", false),
            (typeof(PlayerCombatState), "ResetEnergy", "BonusEnergy", false),
            (typeof(PlayerCombatState), "AddMaxEnergyToCurrent", "BonusEnergy", false),
            (typeof(RunManager), "SetUpNewMultiplayer", "BindRun", true),
            (typeof(RunManager), "CreateRoom", "CreateArena", true),
            (typeof(RunManager), "RemotePlayerDisconnected", "PeerLeft", false),
            (typeof(NCombatRoom), "PositionPlayersAndPets", "Position", false),
            (typeof(CombatState), "GetOpponentsOf", "Opponents", true),
            (typeof(CombatState), "GetTeammatesOf", "Teammates", true),
            (typeof(CombatState), "get_HittableEnemies", "Hittable", true),
            (typeof(CardModel), "IsValidTarget", "CardTarget", true),
            (typeof(PotionModel), "IsValidTarget", "PotionTarget", true),
            (typeof(NTargetManager), "AllowedToTargetCreature", "PointerTarget", true),
            (typeof(CombatManager), "StartTurn", "SelectActor", true),
            (typeof(PlayerCombatState), "IncrementTurnNumber", "AdvanceActor", true),
            (typeof(ActionQueueSynchronizer), "RequestEnqueue", "LocalAction", true),
            (typeof(ActionQueueSynchronizer), "EnqueueAction", "HostAction", true),
            (typeof(CombatManager), "IsCombatEnding", "KeepArenaOpen", true),
            (typeof(CombatManager), "CheckWinCondition", "CheckOutcome", true)
        })
            yield return new(type, target, "NativeDuel", patch, prefix);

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
            foreach (var (patches, prefix) in new[]
                { (info.Prefixes, (bool?)true), (info.Postfixes, (bool?)false), (info.Transpilers, (bool?)null) })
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
        const string portraits = "res://images/ui/main_menu/submenu_";
        const string cards = "res://images/packed/card_portraits/ironclad/";
        var mainArt = (string)resourcePath.Invoke(null,
            new[] { Enum.Parse(resourcePath.GetParameters()[0].ParameterType, "Multiplayer") });
        if (mainArt != portraits + "custom.png" ||
            assembly.GetManifestResourceNames().Any(name => name.StartsWith("SpireVersus.Artwork.", StringComparison.Ordinal)))
            throw new InvalidOperationException("Expected vanilla portraits and no embedded artwork.");
        var artSlots = new HashSet<string> { mainArt };
        var expectedArt = new[] { portraits + "standard.png", portraits + "blitz.png",
            cards + "fight_me.png", cards + "sword_boomerang.png", portraits + "compendium_card_library.png" };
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
                art != expectedArt[i] || !artSlots.Add(art) ||
                Read(selected, "GameMode").ToString() != (i is 1 or 3 ? "Blitz" : "Standard") ||
                (bool)Read(selected, "Checkpoints") != (i is 2 or 3) || (bool)Read(selected, "Progressive") != (i == 4) ||
                Read(snapshot, "Transport").ToString() != "Lan" || (byte)Read(snapshot, "HpMultiplier") != (i < 2 ? 1 : 3) ||
                Read(snapshot, "Preparation").ToString() != (i == 4 ? "Constructed" : "None"))
                throw new InvalidOperationException($"Incorrect route or settings for {name}.");

            string Summary(bool lan, string address) => (string)mode.GetMethod("LobbySummary")
                .Invoke(selected, new object[] { lan, (byte)3, address, 3 });
            string hostAddress = "192.0.2.1:33771";
            string summary = Summary(true, hostAddress);
            var settingsText = i < 2 ? "" : " · 3 Lives · 3× HP";
            if (summary != $"{name}\nLAN{settingsText}\n{hostAddress}" ||
                Summary(true, null) != $"{name}\nLAN{settingsText}" ||
                Summary(false, hostAddress) != $"{name}\nSteam{settingsText}")
                throw new InvalidOperationException($"Incorrect lobby caption for {name}.");
        }
        Console.WriteLine("Passed all five mode routes and captions, six distinct vanilla artwork paths, Steam default and retained LAN settings.");
    }

    private static void VerifyConfigurationControls()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var assembly = typeof(RaceController).Assembly;
        var step = assembly.GetType("SpireVersus.Integration.VersusSettingControls", true)
            .GetMethod("StepValue", flags);
        int Adjust(int value, int direction, int min, int max) =>
            (int)step.Invoke(null, new object[] { value, direction, min, max });
        // HP multiplier, starting lives, timer option index and extra energy.
        foreach (var (min, max) in new[] { (1, 4), (1, 10), (0, 4), (0, 3) })
        {
            for (int value = min; value <= max; value++)
            {
                if (Adjust(value, -1, min, max) != Math.Max(min, value - 1) ||
                    Adjust(value, 1, min, max) != Math.Min(max, value + 1))
                    throw new InvalidOperationException("The UI selector stepped outside its setting range.");
            }
        }
        var stack = assembly.GetType("SpireVersus.Integration.VersusScreen", true).GetMethod("UseStackedLayout", flags);
        bool Stacks(float width) => (bool)stack.Invoke(null, new object[] { width });
        if (!Stacks(640f) || Stacks(1200f) || Stacks(1920f))
            throw new InvalidOperationException("Incorrect mode configuration layout for narrow or wide viewports.");
        Console.WriteLine("Passed configuration stepper limits and narrow/wide setup layout selection.");
    }

    // Inert identity fixtures only. Never start a game, execute effects or initialize ModelDb here.
    private static void VerifyArenaRouting()
    {
        var type = typeof(RaceController).Assembly.GetType("SpireVersus.Integration.NativeDuel", true);
        static T Shell<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        static void Set(object instance, string field, object value) =>
            AccessTools.Field(instance.GetType(), field).SetValue(instance, value);
        var arena = RuntimeHelpers.GetUninitializedObject(type);
        var state = Shell<CombatState>();
        var run = Shell<RunState>();
        var players = new List<Player> { Shell<Player>(), Shell<Player>() };
        var bodies = new List<Creature>();
        for (int i = 0; i < 2; i++)
        {
            var body = Shell<Creature>();
            Set(players[i], "<NetId>k__BackingField", (ulong)(11 + i));
            Set(players[i], "<Creature>k__BackingField", body);
            Set(body, "<Player>k__BackingField", players[i]);
            Set(body, "<CombatState>k__BackingField", state);
            bodies.Add(body);
        }
        Set(run, "_players", players);
        Set(state, "_allies", bodies);
        Set(state, "_enemies", new List<Creature>());
        Set(state, "<CurrentSide>k__BackingField", CombatSide.Player);
        Set(arena, "run", run);
        Set(arena, "combat", state);
        var active = AccessTools.Field(type, "current");
        var choose = AccessTools.Method(type, "ChooseActor");
        var hostAction = AccessTools.Method(type, "HostAction");
        bool Accept(int seat, ulong sender)
        {
            var action = Shell<EndPlayerTurnAction>();
            Set(action, "_player", players[seat]);
            return (bool)hostAction.Invoke(null, new object[] { action, sender });
        }
        active.SetValue(null, arena);
        try
        {
            for (int i = 0; i < 2; i++)
            {
                if (state.GetOpponentsOf(bodies[i]).Single() != bodies[1-i] ||
                    state.GetTeammatesOf(bodies[i]).Single() != bodies[i])
                    throw new InvalidOperationException("Incorrect native arena allegiance.");
            }
            Set(arena, "opponent", players[1].NetId);
            Set(arena, "activeTurn", new object());
            var caption = type.GetProperty("TurnCaption", BindingFlags.NonPublic | BindingFlags.Static);
            foreach (int starter in new[] { 0, 1 })
            {
                Set(arena, "nextSeat", starter);
                for (int step = 0; step < 4; step++)
                {
                    int seat = step == 2 ? 1-starter : starter;
                    var participants = new List<Player>();
                    if (step == 1) participants.Add(players[starter]);
                    choose.Invoke(arena, new object[] { participants });
                    if ((string)caption.GetValue(null) != (seat == 0 ? "Your turn" : "Opponent’s turn") ||
                        participants.Single() != players[seat] || !Accept(seat, players[seat].NetId) ||
                        Accept(1-seat, players[1-seat].NetId) || Accept(seat, players[1-seat].NetId))
                        throw new InvalidOperationException("Incorrect native actor or sender guard.");
                    foreach (var owner in players)
                    {
                        var potion = Shell<UsePotionAction>();
                        Set(potion, "<Player>k__BackingField", owner);
                        foreach (var sender in players)
                            if ((bool)hostAction.Invoke(null, new object[] { potion, sender.NetId }) !=
                                (owner == players[seat] && owner == sender))
                                throw new InvalidOperationException("Incorrect potion turn or owner.");
                    }
                }
            }
            VerifyArenaPowersAndEyes(type, arena, state, players, bodies);
            var turnType = AccessTools.Field(type, "Turn").GetValue(null) as Type;
            var check = AccessTools.Method(typeof(CombatManager), "CheckWinCondition", new[] { turnType });
            var manager = Shell<CombatManager>();
            if ((int)AccessTools.Field(type, "regularTurns").GetValue(arena) != 6)
                throw new Exception("Bonus turn counted toward the round limit.");
            var capped = Activator.CreateInstance(turnType, new object[] { state });
            turnType.GetProperty("IsInProgress").SetValue(capped, true);
            foreach (var body in bodies) Set(body, "_currentHp", 3);
            Set(arena, "rules", new SpireVersus.Network.MatchRules {
                Arena = new SpireVersus.Combat.ArenaRules(RoundLimit: 3) });
            int draws = 0;
            Set(arena, "roundEnded", (Action<ulong?>)(winner => {
                if (winner != null) throw new Exception("Expected a draw at the cap.");
                draws++;
            }));
            var select = AccessTools.Method(type, "SelectActor");
            select.Invoke(null, new[] { capped });
            select.Invoke(null, new[] { capped });
            if (draws != 1 || (bool)turnType.GetProperty("IsLive").GetValue(capped))
                throw new Exception("Duel cap did not stop the turn loop exactly once.");
            Set(arena, "rules", SpireVersus.Network.MatchRules.Default);
            foreach (int survivor in new[] { 0, 1, -1 })
            {
                var turn = Activator.CreateInstance(turnType, new object[] { state });
                var inProgress = turnType.GetProperty("IsInProgress");
                var live = turnType.GetProperty("IsLive");
                inProgress.SetValue(turn, true);
                Set(arena, "ended", false);
                foreach (var body in bodies) Set(body, "_currentHp", 3);
                bool Check() => ((Task<bool>)check.Invoke(manager, new[] { turn })).GetAwaiter().GetResult();
                if (Check() || !(bool)live.GetValue(turn)) throw new Exception("Nonlethal duel ended early.");
                int reports = 0;
                Set(arena, "roundEnded", (Action<ulong?>)(winner =>
                {
                    if ((bool)live.GetValue(turn) || winner != (survivor < 0 ? (ulong?)null : players[survivor].NetId))
                        throw new Exception("Published before native turn loop stopped or wrong winner.");
                    reports++;
                }));
                var waiting = new TaskCompletionSource<Func<Task>>(TaskCreationOptions.RunContinuationsAsynchronously);
                turnType.GetProperty("BeginEnemyTurnSignalSource").SetValue(turn, waiting);
                for (int i = 0; i < 2; i++) if (i != survivor) Set(bodies[i], "_currentHp", 0);
                if (!Check() || !Check() || !waiting.Task.IsCanceled || reports != 1)
                    throw new Exception("Lethal check leaked a pending enemy turn or published duplicate results.");
            }
            Console.WriteLine("Passed native win checks for nonlethal, either player dying, and simultaneous death. Terminal checks canceled the enemy-turn wait before one result.");
            var sessionFlag = AccessTools.Field(typeof(RaceController), "launching");
            var cursor = AccessTools.Property(type, "HideCursors");
            bool Hidden() => (bool)cursor.GetValue(null);
            try
            {
                sessionFlag.SetValue(null, true);
                Set(arena, "ended", true);
                if (!Hidden()) throw new Exception("Cursor visible after shared combat.");
                Set(arena, "ended", false);
                if (Hidden()) throw new Exception("Cursor hidden during shared combat.");
                Set(arena, "activeTurn", null);
                if (!Hidden()) throw new Exception("Cursor visible during independent preparation.");
            }
            finally { sessionFlag.SetValue(null, false); }
            if (Hidden()) throw new Exception("Cursor gate leaked into vanilla.");
            Set(arena, "rules", new SpireVersus.Network.MatchRules(5, 6, true, 2, 60));
            Set(arena, "actor", players[0]);
            var blockedPotion = Shell<UsePotionAction>();
            Set(blockedPotion, "<Player>k__BackingField", players[0]);
            if ((bool)hostAction.Invoke(null, new object[] { blockedPotion, players[0].NetId }))
                throw new Exception("Configured potion ban was bypassed by an owned action.");
            var playerState = Shell<PlayerCombatState>();
            Set(playerState, "_player", players[0]);
            var energy = AccessTools.Method(type, "BonusEnergy");
            energy.Invoke(null, new object[] {playerState, players[1]});
            if (playerState.Energy != 0) throw new Exception("Energy granted to wrong seat.");
            energy.Invoke(null, new object[] {playerState, players[0]});
            energy.Invoke(null, new object[] {playerState, players[0]});
            if (playerState.Energy != 2) throw new Exception("Turn bonus was skipped or duplicated.");
            Set(arena, "ended", true);
            if (Accept(1, 12)) throw new InvalidOperationException("Accepted an action after duel completion.");
        }
        finally { active.SetValue(null, null); }
        if (!Accept(1, 12)) throw new InvalidOperationException("Native guard leaked outside the duel.");
        Console.WriteLine("Passed native allegiance, both starters, alternating and bonus turns, sender and completion guards with inert fixtures.");
    }

    private static void VerifyArenaPowersAndEyes(Type duel, object arena, CombatState state,
        List<Player> players, List<Creature> creatures)
    {
        var actor = AccessTools.Field(duel, "actor");
        var ended = AccessTools.Field(duel, "ended");
        var activeTurn = AccessTools.Field(duel, "activeTurn");
        var map = AccessTools.Method(duel, "MapDuelPowerBoundary");
        var eyes = AccessTools.Method(duel, "TryGetEyesDuelIntent");
        var hp = AccessTools.Field(typeof(Creature), "_currentHp");
        var combat = AccessTools.Field(typeof(Creature), "<CombatState>k__BackingField");
        CombatSide Boundary(PowerModel power, CombatSide side)
        {
            var args = new object[] { power, side };
            map.Invoke(null, args);
            return (CombatSide)args[1];
        }
        (bool HandlesTarget, bool MayAttack) Intent(Creature target)
        {
            var args = new object[] { target, false };
            return ((bool)eyes.Invoke(null, args), (bool)args[1]);
        }

        foreach (int owner in new[] { 0, 1 })
        {
            int rival = 1 - owner;
            foreach (var (powerType, source, waitsForRival) in new[]
            {
                (typeof(IntangiblePower), owner, true),
                (typeof(ChoBarbsPower), owner, true),
                (typeof(WeakPower), rival, false),
                (typeof(FrailPower), rival, false),
                (typeof(VulnerablePower), rival, false),
                (typeof(VulnerablePower), owner, true)
            })
            {
                var power = (PowerModel)RuntimeHelpers.GetUninitializedObject(powerType);
                AccessTools.Field(typeof(AbstractModel), "<IsMutable>k__BackingField").SetValue(power, true);
                AccessTools.Field(typeof(PowerModel), "_owner").SetValue(power, creatures[owner]);
                AccessTools.Field(typeof(PowerModel), "_applier").SetValue(power, creatures[source]);
                actor.SetValue(arena, players[owner]);
                if (Boundary(power, CombatSide.Player) != (waitsForRival ? CombatSide.Player : CombatSide.Enemy) ||
                    Boundary(power, CombatSide.Enemy) != CombatSide.Player)
                    throw new Exception($"Incorrect {powerType.Name} timing on the owner or empty enemy turn.");
                actor.SetValue(arena, players[rival]);
                if (Boundary(power, CombatSide.Player) != (waitsForRival ? CombatSide.Enemy : CombatSide.Player))
                    throw new Exception($"Incorrect {powerType.Name} timing on the rival turn.");

                combat.SetValue(creatures[owner], null);
                if (Boundary(power, CombatSide.Enemy) != CombatSide.Enemy)
                    throw new Exception($"{powerType.Name} changed an out-of-arena turn boundary.");
                combat.SetValue(creatures[owner], state);
                ended.SetValue(arena, true);
                if (Boundary(power, CombatSide.Enemy) != CombatSide.Enemy)
                    throw new Exception($"{powerType.Name} changed a boundary after the arena ended.");
                ended.SetValue(arena, false);
            }

            actor.SetValue(arena, players[owner]);
            hp.SetValue(creatures[rival], 3);
            if (Intent(creatures[rival]) != (true, true))
                throw new Exception("Go for the Eyes missed a living PvP target.");
            hp.SetValue(creatures[rival], 0);
            if (Intent(creatures[rival]) != (true, false))
                throw new Exception("Lethal Go for the Eyes must finish without applying Weak.");
            ended.SetValue(arena, true);
            if (Intent(creatures[rival]) != (true, false))
                throw new Exception("A finishing card action must skip the absent intent of a defeated player.");
            ended.SetValue(arena, false);
            combat.SetValue(creatures[rival], null);
            if (Intent(creatures[rival]).HandlesTarget)
                throw new Exception("Go for the Eyes intercepted a target outside the arena.");
            combat.SetValue(creatures[rival], state);
        }
        var savedTurn = activeTurn.GetValue(arena);
        activeTurn.SetValue(arena, null);
        if (Intent(creatures[1]).HandlesTarget)
            throw new Exception("An armed arena must not intercept Go for the Eyes before combat starts.");
        activeTurn.SetValue(arena, savedTurn);
        Console.WriteLine("Passed both-seat PvP power boundaries, inactive and foreign-context guards, and living/lethal Go for the Eyes target routing.");
    }

    private static void VerifyPreparationAndFacing()
    {
        var assembly = typeof(RaceController).Assembly;
        var preparation = assembly.GetType("SpireVersus.Integration.ProgressiveDuel", true);
        var options = AccessTools.Method(preparation, "RewardOptions");
        foreach (var poolType in new[] { typeof(SilentCardPool), typeof(IroncladCardPool) })
        {
            var pool = (CardPoolModel)RuntimeHelpers.GetUninitializedObject(poolType);
            var reward = (CardCreationOptions)options.Invoke(null, new object[] { pool, false });
            if (reward.CardPools.Single() != pool || !reward.Flags.HasFlag(CardCreationFlags.NoCardPoolModifications) ||
                (int)AccessTools.Field(preparation, "DraftOfferSize").GetRawConstantValue() != 3)
                throw new Exception("Draft configuration lost the character pool or three-card offer.");
        }
        var mirror = AccessTools.Method(assembly.GetType("SpireVersus.Integration.NativeDuel"), "MirrorVisuals");
        var original = new Transform2D(new Vector2(-2, .6f), new Vector2(.4f, 1.5f), new Vector2(13, -8));
        var flipped = (Transform2D)mirror.Invoke(null, new object[] { original });
        if (flipped.Origin != original.Origin || flipped.X != new Vector2(2, .6f) ||
            flipped.Y != new Vector2(-.4f, 1.5f))
            throw new Exception("Visual mirror changed the authored origin, vertical scale or tilt.");
        Console.WriteLine("Passed Silent and Ironclad reward configuration and mirroring of a custom skin transform.");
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
            VerifyConfigurationControls();
            VerifyArenaRouting();
            VerifyPreparationAndFacing();
            Console.WriteLine($"Passed startup on {RuntimeInformation.FrameworkDescription} with {expected.Length} required hooks, no duplicate registrations and owner-scoped rollback.");
            LanHandshake.Verify();
            DirectIpChecks.Verify();
            CheckpointHudChecks.Verify();
            ResultsChecks.Verify();
            RunSnapshotChecks.Verify();
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
