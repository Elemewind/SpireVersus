using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.Blitz;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Runs;

namespace SpireVersus.Integration
{
    internal static class VersusLanHost
    {
        // Match the Android launcher's native LAN join default.
        internal const ushort Port = 33771;
        private const int Capacity = 2;
        internal static void Start(NMultiplayerHostSubmenu screen, GameMode mode)
        {
            // Use the same screen state that native StartHost passes to StartHostAsync.
            var loadingOverlay = (Control)AccessTools.DeclaredField(typeof(NMultiplayerHostSubmenu), "_loadingOverlay").GetValue(screen);
            var stack = (NSubmenuStack)AccessTools.DeclaredField(typeof(NSubmenu), "_stack").GetValue(screen);
            NetHostGameService service = null;
            loadingOverlay.Visible = true;
            try
            {
                service = new NetHostGameService(PeerVersionInfo.LocalDefault());
                if (service.StartENetHost(Port, Capacity) is NetErrorInfo error)
                {
                    VersusMenu.ClearPendingHost();
                    NModalContainer.Instance.Add(NErrorPopup.Create(error));
                    return;
                }

                switch (mode)
                {
                    case GameMode.Standard:
                        var standard = stack.GetSubmenuType<NCharacterSelectScreen>();
                        standard.InitializeMultiplayerAsHost(service, Capacity);
                        stack.Push(standard);
                        break;
                    case GameMode.Blitz:
                        var blitz = stack.GetSubmenuType<NBlitzScreen>();
                        blitz.InitializeMultiplayerAsHost(service, Capacity);
                        stack.Push(blitz);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported Versus LAN lobby mode.");
                }
                Console.WriteLine($"[Spire Versus] LAN lobby listening on UDP {Port}.");
            }
            catch (Exception error)
            {
                VersusMenu.ClearPendingHost();
                if (service?.IsConnected == true) service.Disconnect(NetError.Quit, false);
                Console.Error.WriteLine($"[Spire Versus] Could not start LAN host on UDP {Port}.\n{error}");
                NModalContainer.Instance.Add(NErrorPopup.Create(
                    "Could not start a Versus LAN lobby", $"Check UDP {Port} and try again.", showReportBugButton: false));
            }
            finally { loadingOverlay.Visible = false; }
        }
    }
}
