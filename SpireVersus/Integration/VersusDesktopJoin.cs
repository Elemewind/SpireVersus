using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireVersus.Integration
{
    internal static class VersusDesktopJoin
    {
        internal static void AddControls(NJoinFriendScreen __instance)
        {
            // The mobile launcher already supplies its own Direct IP screen.
            if (!OperatingSystem.IsWindows() || __instance.HasNode("SpireVersusDirectJoin")) return;

            var panel = VersusUi.InfoPanel(12);
            panel.Name = "SpireVersusDirectJoin";
            __instance.AddChild(panel);
            __instance.MoveChild(panel, __instance.GetNode<Control>("LoadingOverlay").GetIndex());
            panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
            panel.OffsetLeft = -414; panel.OffsetRight = 414;
            panel.OffsetTop = -162; panel.OffsetBottom = -66;

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            panel.AddChild(row);
            var address = new LineEdit
            {
                PlaceholderText = $"Host IPv4 · UDP {VersusLanHost.Port}",
                TooltipText = "Enter the IPv4 address shown in the host's LAN lobby.",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            row.AddChild(address);
            bool joining = false;
            NPopupYesNoButton join = null;
            async Task Join()
            {
                if (joining) return;
                if (!IPAddress.TryParse(address.Text.Trim(), out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
                {
                    NModalContainer.Instance.Add(NErrorPopup.Create("Join by IP", "Enter the host's IPv4 address.", false));
                    return;
                }
                joining = true;
                join.SetEnabled(false);
                try { await __instance.JoinGameAsync(VersusLanHost.Client(ip.ToString())); }
                catch (Exception error)
                {
                    GD.PushError($"[Spire Versus] Direct IP join failed: {error}");
                    NModalContainer.Instance.Add(NErrorPopup.Create("Join by IP", "The LAN connection could not be started.", false));
                }
                finally
                {
                    joining = false;
                    if (GodotObject.IsInstanceValid(join)) join.SetEnabled(true);
                }
            }
            join = VersusUi.Action(row, "Join by IP", () => _ = Join());
            address.TextSubmitted += text => { _ = Join(); };
        }
    }
}
