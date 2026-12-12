using System.Reflection;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Runs;

namespace SpireVersus.Integration
{
    internal static class VersusMenu
    {
        private static MethodInfo startSteam;
        private static VersusHostOptions pending;

        internal static void RegisterHooks(StartupHooks hooks)
        {
            startSteam = StartupHooks.RequireDeclared(typeof(NMultiplayerHostSubmenu), "StartHostAsync",
                typeof(GameMode), typeof(bool), typeof(Control), typeof(NSubmenuStack));
            var target = StartupHooks.RequireDeclared(typeof(NMultiplayerSubmenu), "_Ready");
            hooks.Add(target, typeof(VersusMenu), nameof(AddEntry), true);
            hooks.Add(StartupHooks.RequireDeclared(typeof(NJoinFriendScreen), "_Ready"),
                typeof(VersusDesktopJoin), nameof(VersusDesktopJoin.AddControls), false);
        }

        private static void AddEntry(NMultiplayerSubmenu __instance)
        {
            var buttons = __instance.GetNode<HBoxContainer>("ButtonContainer");
            if (buttons.HasNode("SpireVersusPanel")) return;
            var entry = VersusUi.SelectionPanel(buttons, "SpireVersusPanel", "Spire Versus",
                "Challenge another player in competitive races and PvP battles.", VersusArt.Multiplayer);
            VersusModeScreen screen = null;
            entry.Released += _ =>
            {
                var stack = (NSubmenuStack)HarmonyLib.AccessTools.DeclaredField(typeof(NSubmenu), "_stack").GetValue(__instance);
                if (!GodotObject.IsInstanceValid(screen))
                {
                    screen = new VersusModeScreen(stack) { Name = "SpireVersusModes", Visible = false };
                    screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                    stack.AddChild(screen);
                    screen.EnsureBuilt();
                }
                if (__instance.Visible && !screen.Visible)
                    stack.Push(screen);
            };
        }

        internal static void OpenRematchHost(VersusHostOptions options,
            MegaCrit.Sts2.Core.Multiplayer.Game.INetGameService net, NSubmenuStack stack)
        {
            pending = options;
            try
            {
                if (options.Mode.GameMode == GameMode.Blitz)
                {
                    var screen = stack.GetSubmenuType<MegaCrit.Sts2.Core.Nodes.Screens.Blitz.NBlitzScreen>();
                    screen.InitializeMultiplayerAsHost(net, 2);
                    stack.Push(screen);
                    screen.Lobby.AdmitClientsConnectedBeforeLobbyExisted();
                }
                else
                {
                    var screen = stack.GetSubmenuType<MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectScreen>();
                    screen.InitializeMultiplayerAsHost(net, 2);
                    stack.Push(screen);
                    screen.Lobby.AdmitClientsConnectedBeforeLobbyExisted();
                }
            }
            finally { pending = null; }
        }

        internal static VersusHostOptions TakeHostOptions()
        {
            var options = pending;
            pending = null;
            return options;
        }

        internal static async Task CreateLobby(VersusHostOptions options, Control loading, NSubmenuStack stack)
        {
            pending = options;
            try
            {
                if (options.Transport == VersusTransport.Lan)
                    VersusLanHost.Start(options.Mode.GameMode, loading, stack);
                else
                    await (Task)startSteam.Invoke(null, new object[] { options.Mode.GameMode, false, loading, stack });
            }
            finally { pending = null; }
        }
    }
}
