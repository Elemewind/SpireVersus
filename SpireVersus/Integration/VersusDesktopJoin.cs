using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Transport.ENet;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireVersus.Integration
{
    internal static class VersusDesktopJoin
    {
        // v0.114.0's ENetClient keeps the connected Godot peer private. Read it only
        // to display the actual remote endpoint, including when the launcher joined.
        private static readonly FieldInfo Peer = typeof(ENetClient).GetField("_peer",
            BindingFlags.Instance | BindingFlags.NonPublic);

        internal static string HostAddress(INetGameService net)
        {
            if (net is not INetClientGameService client || !net.IsConnected ||
                client.NetClient is not ENetClient transport ||
                Peer?.GetValue(transport) is not ENetPacketPeer peer || !GodotObject.IsInstanceValid(peer) ||
                peer.GetState() != ENetPacketPeer.PeerState.Connected)
                return null;

            if (!IPAddress.TryParse(peer.GetRemoteAddress(), out var ip)) return null;
            if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
            int port = peer.GetRemotePort();
            return ip.AddressFamily == AddressFamily.InterNetwork && port is > 0 and <= 65535
                ? $"{ip}:{port}" : null;
        }

        internal static bool TryAddress(string value, out string address)
        {
            address = null;
            string input = value?.Trim();
            if (string.IsNullOrEmpty(input)) return false;
            var parts = input.Split(':');
            if (parts.Length > 2 || (parts.Length == 2 && parts[1] != VersusLanHost.Port.ToString(CultureInfo.InvariantCulture)))
                return false;
            var octets = parts[0].Split('.');
            if (octets.Length != 4) return false;
            var bytes = new byte[4];
            for (int i = 0; i < bytes.Length; i++)
            {
                if (octets[i].Length is < 1 or > 3 ||
                    !byte.TryParse(octets[i], NumberStyles.None, CultureInfo.InvariantCulture, out bytes[i]))
                    return false;
            }
            address = new IPAddress(bytes).ToString();
            return true;
        }

        internal static void AddControls(NJoinFriendScreen __instance)
        {
            if (!OperatingSystem.IsWindows() || __instance.HasNode("SpireVersusDirectJoin")) return;

            var loading = __instance.GetNode<Control>("LoadingOverlay");
            var refresh = __instance.GetNode<Control>("RefreshButton");
            NGenericPopup dialog = null;
            bool joining = false;
            string lastAddress = "";
            NPopupYesNoButton direct = null;
            bool Available() => GodotObject.IsInstanceValid(__instance) && __instance.IsVisibleInTree() &&
                !loading.Visible && !joining;

            void Dismiss()
            {
                if (GodotObject.IsInstanceValid(dialog)) NModalContainer.Instance?.ClearIfOpen(dialog);
            }

            void ShowError(string message)
            {
                if (!Available() || NModalContainer.Instance?.OpenModal != null) return;
                NModalContainer.Instance?.Add(NErrorPopup.Create("Join by IP", message, false));
            }

            void Open()
            {
                var modals = NModalContainer.Instance;
                if (!Available() || modals == null || modals.OpenModal != null) return;
                var opened = NGenericPopup.Create();
                dialog = opened;
                opened.TreeExited += () =>
                {
                    if (dialog != opened) return;
                    dialog = null;
                    if (Available() && GodotObject.IsInstanceValid(direct) && direct.IsVisibleInTree() &&
                        direct.GetFocusModeWithOverride() != Control.FocusModeEnum.None && modals.OpenModal == null)
                        direct.GrabFocus();
                };
                void Build()
                {
                    var panel = opened.GetNode<NVerticalPopup>("VerticalPopup");
                    panel.SetText("Join by IP", "");
                    var bodySlot = panel.GetNode<Control>("Description");
                    bodySlot.Hide();
                    var fields = VersusUi.Column(12);
                    panel.AddChild(fields);
                    fields.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                    fields.OffsetLeft = bodySlot.OffsetLeft;
                    fields.OffsetRight = bodySlot.OffsetRight;
                    fields.OffsetTop = bodySlot.OffsetTop;
                    fields.OffsetBottom = bodySlot.OffsetBottom;
                    fields.Alignment = BoxContainer.AlignmentMode.Center;
                    fields.AddChild(VersusUi.Text("Host IPv4 address", 24));
                    var address = new LineEdit { PlaceholderText = "192.168.1.10", Text = lastAddress,
                        MaxLength = 64, CustomMinimumSize = new Vector2(0, 52), SelectAllOnFocus = true };
                    address.AddThemeFontOverride("font", GD.Load<Font>("res://themes/kreon_regular_shared.tres"));
                    address.AddThemeFontSizeOverride("font_size", 24);
                    fields.AddChild(address);
                    fields.AddChild(VersusUi.Text($"UDP port {VersusLanHost.Port}", 22));
                    panel.NoButton.SetText("Cancel");
                    panel.NoButton.IsYes = false;
                    panel.NoButton.Released += sender => Dismiss();
                    panel.YesButton.DisconnectHotkeys();
                    panel.YesButton.SetText("Connect");

                    void Submit()
                    {
                        if (!Available() || modals.OpenModal != opened || opened.IsQueuedForDeletion()) return;
                        lastAddress = address.Text;
                        if (TryAddress(lastAddress, out var ip)) { _ = Connect(ip); return; }
                        Dismiss();
                        Callable.From(() => ShowError($"Enter a dotted IPv4 address. Port {VersusLanHost.Port} is optional."))
                            .CallDeferred();
                    }
                    address.TextSubmitted += input => Submit();
                    panel.YesButton.Released += sender => Submit();
                    address.FocusNeighborBottom = address.GetPathTo(panel.YesButton);
                    panel.YesButton.FocusNeighborTop = panel.YesButton.GetPathTo(address);
                    panel.NoButton.FocusNeighborTop = panel.NoButton.GetPathTo(address);
                    Callable.From(() =>
                    {
                        if (GodotObject.IsInstanceValid(address) && address.IsInsideTree() && modals.OpenModal == opened)
                            address.GrabFocus();
                    }).CallDeferred();
                }
                opened.Ready += Build;
                modals.Add(opened);
            }

            async Task Connect(string ip)
            {
                if (!Available()) return;
                joining = true;
                lastAddress = ip;
                direct.SetEnabled(false);
                try
                {
                    // Native JoinGameAsync owns loading, transport errors and cancellation
                    // on leaving the screen. Release the dialog before that flow begins.
                    Dismiss();
                    await __instance.JoinGameAsync(VersusLanHost.Client(ip));
                }
                catch (OperationCanceledException) { }
                catch (Exception error)
                {
                    GD.PushError($"[Spire Versus] LAN join failed: {error}");
                    if (GodotObject.IsInstanceValid(__instance) && __instance.IsVisibleInTree() &&
                        NModalContainer.Instance?.OpenModal == null)
                        NModalContainer.Instance?.Add(NErrorPopup.Create("Join by IP",
                            $"Could not connect to {ip} on UDP {VersusLanHost.Port}.", false));
                }
                finally
                {
                    joining = false;
                    if (GodotObject.IsInstanceValid(direct)) direct.SetEnabled(true);
                }
            }

            direct = VersusUi.Action(__instance, "Direct IP", Open);
            direct.Name = "SpireVersusDirectJoin";
            __instance.MoveChild(direct, loading.GetIndex());
            // JoinFriendSubmenu has Refresh below the roster and Back at bottom left.
            // Follow the native footer's anchors. Preserve the friend-list container.
            direct.AnchorLeft = direct.AnchorRight = refresh.AnchorRight;
            direct.AnchorTop = direct.AnchorBottom = refresh.AnchorTop;
            var nativeRight = refresh.FocusNeighborRight;
            var nativeBottom = refresh.FocusNeighborBottom;
            void FitFooter()
            {
                const float width = 180, height = 72, gap = 22;
                float refreshRight = __instance.Size.X * refresh.AnchorRight + refresh.OffsetRight;
                bool stack = refreshRight + gap + width + 16 > __instance.Size.X;
                direct.OffsetLeft = stack ? -width / 2 : refresh.OffsetRight + gap;
                direct.OffsetRight = direct.OffsetLeft + width;
                direct.OffsetTop = stack ? refresh.OffsetBottom + 8 : refresh.OffsetTop + 3;
                direct.OffsetBottom = direct.OffsetTop + height;
                direct.FocusNeighborLeft = stack ? "" : direct.GetPathTo(refresh);
                direct.FocusNeighborTop = stack ? direct.GetPathTo(refresh) : "";
                refresh.FocusNeighborRight = stack ? nativeRight : refresh.GetPathTo(direct);
                refresh.FocusNeighborBottom = stack ? refresh.GetPathTo(direct) : nativeBottom;
            }
            FitFooter();
            __instance.Resized += FitFooter;
            __instance.VisibilityChanged += () =>
            {
                if (!__instance.IsVisibleInTree()) Dismiss();
            };
            __instance.TreeExiting += () =>
            {
                __instance.Resized -= FitFooter;
                Dismiss();
            };
        }
    }

}
