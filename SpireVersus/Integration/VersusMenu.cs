using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Runs;

namespace SpireVersus.Integration
{
    internal static class VersusMenu
    {
        private static readonly string[] fields = {"_standardButton","_blitzButton","_dailyButton","_dreadButton","_customButton"};
        private static readonly string[] handlers = {"OnStandardPressed","OnBlitzPressed","OnDailyPressed","OnDreadPressed","OnCustomPressed"};
        private static readonly string[] titles = {"Standard Race","Blitz Race","Standard PvP","Blitz PvP","Progressive Duel"};
        private static readonly ConditionalWeakTable<NMultiplayerHostSubmenu, ModeMenu> activeMenus = new();
        private static bool choosing;
        private static MethodInfo startHost;
        internal static int Pending { get; private set; } = -1;
        internal static int TakeMode() { int mode=Pending; Pending=-1; return mode; }

        internal static void RegisterHooks(StartupHooks hooks)
        {
            var multiplayer = typeof(NMultiplayerSubmenu);
            var host = typeof(NMultiplayerHostSubmenu);
            startHost = StartupHooks.RequireDeclared(host, "StartHost", typeof(GameMode), typeof(bool));
            Register(multiplayer, "_Ready", nameof(AddPanel), false);
            Register(multiplayer, "OnSubmenuShown", nameof(Clear), true);
            Register(multiplayer, "OnHostPressed", nameof(Clear), true, typeof(NButton));
            Register(host, "OnSubmenuOpened", nameof(RestoreModes), true);
            Register(host, "OnSubmenuOpened", nameof(ShowModes), false);
            foreach (var method in handlers) Register(host, method, nameof(Select), true, typeof(NButton));

            void Register(Type type, string name, string callback, bool prefix, params Type[] parameters) =>
                hooks.Add(StartupHooks.RequireDeclared(type, name, parameters), typeof(VersusMenu), callback, prefix);
        }

        private static void Clear() { choosing=false; Pending=-1; }
        private static Label Title(NSubmenuButton panel) =>
            (Label)AccessTools.Field(typeof(NSubmenuButton), "_title").GetValue(panel);

        private static CanvasItem Description(NSubmenuButton panel) =>
            (CanvasItem)AccessTools.Field(typeof(NSubmenuButton), "_description").GetValue(panel);

        private static void LabelPanel(NSubmenuButton panel,string text)
        {
            Title(panel).Text = text;
            Description(panel).Hide();
        }
        private static void AddPanel(NMultiplayerSubmenu __instance,NSubmenuButton ____hostButton)
        {
            var panel=(NSubmenuButton)____hostButton.Duplicate((int)Node.DuplicateFlags.UseInstantiation);
            panel.Name="Versus";
            ____hostButton.GetParent().AddChild(panel);
            LabelPanel(panel,"Versus");
            panel.Released += _ => {
                choosing=true;
                var stack=(NSubmenuStack)AccessTools.Field(typeof(NMultiplayerSubmenu),"_stack").GetValue(__instance);
                stack.PushSubmenuType<NMultiplayerHostSubmenu>();
            };
        }

        private sealed record PanelState(NSubmenuButton Panel, string Title, bool DescriptionVisible, bool Visible, bool Enabled);
        private sealed record ModeMenu(PanelState[] Panels, Control LanRow, CheckButton LanSwitch);

        private static void RestoreModes(NMultiplayerHostSubmenu __instance)
        {
            if (!activeMenus.TryGetValue(__instance, out var menu)) return;
            activeMenus.Remove(__instance);
            if (GodotObject.IsInstanceValid(menu.LanRow))
            {
                menu.LanRow.Hide();
                menu.LanRow.QueueFree();
            }
            foreach (var state in menu.Panels)
            {
                Title(state.Panel).Text = state.Title;
                Description(state.Panel).Visible = state.DescriptionVisible;
                state.Panel.Visible = state.Visible;
                state.Panel.SetEnabled(state.Enabled);
            }
        }

        private static void ShowModes(NMultiplayerHostSubmenu __instance)
        {
            if (!choosing) return;
            var states = new PanelState[fields.Length];
            for (int i = 0; i < fields.Length; i++)
            {
                var panel = (NSubmenuButton)AccessTools.Field(typeof(NMultiplayerHostSubmenu), fields[i]).GetValue(__instance);
                states[i] = new PanelState(panel, Title(panel).Text, Description(panel).Visible, panel.Visible, panel.IsEnabled);
                panel.Show();
                panel.SetEnabled(true);
                LabelPanel(panel, titles[i]);
            }
            CheckButton lan = null;
            CenterContainer row = null;
            if (OperatingSystem.IsWindows())
            {
                lan = new CheckButton { Text = $"Host over LAN (UDP {VersusLanHost.Port})" };
                row = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
                __instance.AddChild(row);
                row.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
                row.OffsetTop = -105;
                row.OffsetBottom = -55;
                row.AddChild(lan);
            }
            activeMenus.Add(__instance, new ModeMenu(states, row, lan));
        }
        private static bool Select(NMultiplayerHostSubmenu __instance,MethodBase __originalMethod)
        {
            if (!choosing || !activeMenus.TryGetValue(__instance, out var menu)) return true;
            Pending=Array.IndexOf(handlers,__originalMethod.Name);
            var nativeMode=Pending==1 || Pending==3 ? GameMode.Blitz : GameMode.Standard;
            try
            {
                if (menu.LanSwitch?.ButtonPressed == true)
                    VersusLanHost.Start(__instance, nativeMode);
                else
                    startHost.Invoke(__instance, new object[] { nativeMode, false });
            }
            catch
            {
                Pending = -1;
                throw;
            }
            return false;
        }

        internal static void ClearPendingHost() => Pending = -1;
    }
}
