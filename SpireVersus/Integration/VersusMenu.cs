using System;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Runs;

namespace SpireVersus.Integration
{
    internal static class VersusMenu
    {
        private static readonly string[] fields = {"_standardButton","_blitzButton","_dailyButton","_dreadButton","_customButton"};
        private static readonly string[] handlers = {"OnStandardPressed","OnBlitzPressed","OnDailyPressed","OnDreadPressed","OnCustomPressed"};
        private static readonly string[] titles = {"Standard Race","Blitz Race","Standard PvP","Blitz PvP","Progressive Duel"};
        private static bool choosing;
        internal static int Pending { get; private set; } = -1;
        internal static int TakeMode() { int mode=Pending; Pending=-1; return mode; }

        internal static void Install(Harmony h)
        {
            void Hook(Type t,string name,string callback,bool prefix)
            {
                var patch=new HarmonyMethod(typeof(VersusMenu),callback);
                h.Patch(AccessTools.Method(t,name),prefix ? patch : null,prefix ? null : patch);
            }
            Hook(typeof(NMultiplayerSubmenu),"_Ready",nameof(AddPanel),false);
            Hook(typeof(NMultiplayerSubmenu),"OnSubmenuOpened",nameof(Clear),true);
            Hook(typeof(NMultiplayerHostSubmenu),"OnSubmenuOpened",nameof(ShowModes),false);
            foreach (var method in handlers) Hook(typeof(NMultiplayerHostSubmenu),method,nameof(Select),true);
        }

        private static void Clear() { choosing=false; Pending=-1; }
        private static void LabelPanel(NSubmenuButton panel,string text)
        {
            var title=(Label)AccessTools.Field(typeof(NSubmenuButton),"_title").GetValue(panel);
            title.Text=text;
            ((CanvasItem)AccessTools.Field(typeof(NSubmenuButton),"_description").GetValue(panel)).Hide();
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

        private static void ShowModes(NMultiplayerHostSubmenu __instance)
        {
            for (int i=0;i<fields.Length;i++)
            {
                var panel=(NSubmenuButton)AccessTools.Field(typeof(NMultiplayerHostSubmenu),fields[i]).GetValue(__instance);
                if (!choosing) { ((CanvasItem)AccessTools.Field(typeof(NSubmenuButton),"_description").GetValue(panel)).Show(); continue; }
                panel.Show();
                panel.SetEnabled(true);
                LabelPanel(panel,titles[i]);
            }
        }
        private static bool Select(NMultiplayerHostSubmenu __instance,MethodBase __originalMethod)
        {
            if (!choosing) return true;
            Pending=Array.IndexOf(handlers,__originalMethod.Name);
            var nativeMode=Pending==1 || Pending==3 ? GameMode.Blitz : GameMode.Standard;
            AccessTools.Method(typeof(NMultiplayerHostSubmenu),"StartHost").Invoke(__instance,new object[]{nativeMode,false});
            return false;
        }
    }
}
