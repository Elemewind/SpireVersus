using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using RandomNumberGenerator = System.Security.Cryptography.RandomNumberGenerator;
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Connection;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.Blitz;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Runs;

namespace SpireVersus.Integration
{
    internal static class VersusLanHost
    {
        internal const ushort Port = 33771;
        private const int Capacity = 2;
        private static readonly Lazy<ulong> clientId = new(NewClientId);

        internal static ENetClientConnectionInitializer Client(string address) => new(clientId.Value, address, Port);

        private static ulong NewClientId()
        {
            ulong id;
            do { id = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8)) & 0x7FFFFFFFFFFFFFFF; } while (id <= 1);
            return id;
        }

        internal static string AddressText(int maxAddresses = 3)
        {
            try
            {
                var addresses = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up &&
                        adapter.NetworkInterfaceType is not NetworkInterfaceType.Loopback and not NetworkInterfaceType.Tunnel)
                    .Select(adapter => adapter.GetIPProperties())
                    .OrderByDescending(properties => properties.GatewayAddresses.Any(gateway => gateway.Address.AddressFamily == AddressFamily.InterNetwork))
                    .SelectMany(properties => properties.UnicastAddresses)
                    .Where(address => address.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(address => $"{address.Address}:{Port}").Distinct().Take(maxAddresses).ToArray();
                if (addresses.Length != 0) return string.Join("  ·  ", addresses);
            }
            catch (NetworkInformationException error)
            {
                Log.Warn($"[Spire Versus] Could not enumerate local LAN addresses: {error.Message}");
            }
            return $"Check your local IPv4 address · UDP {Port}";
        }

        internal static void Start(GameMode mode, Control loadingOverlay, NSubmenuStack stack)
        {
            NetHostGameService service = null;
            bool attached = false;
            loadingOverlay.Show();
            Log.Info($"[Spire Versus] Create Lobby: LAN / Direct IP, {mode}, UDP {Port}.");
            try
            {
                service = new NetHostGameService(PeerVersionInfo.LocalDefault());
                if (service.StartENetHost(Port, Capacity) is NetErrorInfo error)
                {
                    Log.Error($"[Spire Versus] LAN listener failed on UDP {Port}: {error}");
                    NModalContainer.Instance.Add(NErrorPopup.Create(error));
                    return;
                }
                if (!service.IsConnected)
                    throw new InvalidOperationException("The native host returned without an active ENet listener.");

                service.Disconnected += _ => Log.Info($"[Spire Versus] LAN listener closed on UDP {Port}.");
                Log.Info($"[Spire Versus] LAN listener active on UDP {Port}. Join at {AddressText()}.");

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
                attached = true;
            }
            catch (Exception error)
            {
                Log.Error($"[Spire Versus] LAN lobby creation failed on UDP {Port}: {error}");
                NModalContainer.Instance.Add(NErrorPopup.Create(
                    "Could not start a Versus LAN lobby", $"Check UDP {Port} and try again.", showReportBugButton: false));
            }
            finally
            {
                if (!attached && service?.IsConnected == true) service.Disconnect(NetError.Quit, false);
                loadingOverlay.Hide();
            }
        }
    }
}
