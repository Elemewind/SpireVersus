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
            var target = StartupHooks.RequireDeclared(typeof(NMainMenu), "ConnectMainMenuTextButtonFocusLogic");
            hooks.Add(target, typeof(VersusMenu), nameof(AddEntry), true);
        }

        private static void AddEntry(NMainMenu __instance, NMainMenuTextButton ____multiplayerButton)
        {
            var buttons = ____multiplayerButton.GetParent();
            if (buttons.HasNode("SpireVersusButton")) return;
            var entry = (NMainMenuTextButton)____multiplayerButton.Duplicate((int)(Node.DuplicateFlags.Scripts | Node.DuplicateFlags.UseInstantiation));
            entry.Name = "SpireVersusButton";
            buttons.AddChild(entry);
            buttons.MoveChild(entry, ____multiplayerButton.GetIndex() + 1);
            entry.GetNode<Label>("Label").Text = "Spire Versus";
            VersusScreen screen = null;
            entry.Released += _ =>
            {
                if (!GodotObject.IsInstanceValid(screen))
                {
                    screen = new VersusScreen(__instance.SubmenuStack) { Name = "SpireVersusScreen", Visible = false };
                    __instance.SubmenuStack.AddChild(screen);
                    screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                    screen.EnsureBuilt();
                }
                if (!__instance.SubmenuStack.SubmenusOpen)
                    __instance.SubmenuStack.Push(screen);
            };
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
