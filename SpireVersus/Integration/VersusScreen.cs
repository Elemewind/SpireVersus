using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;

namespace SpireVersus.Integration
{
    internal sealed partial class VersusScreen : NSubmenu
    {
        private readonly NSubmenuStack stack;
        private readonly VersusLobbyOptions options = new();
        private readonly NSettingsTab[] tabs = new NSettingsTab[VersusMode.All.Length];
        private NBackButton back;
        private NPopupYesNoButton steam, lan, health, preparation, create, join;
        private Label title, description, connection, feedback;
        private Control modeSettings, preparationGroup, lanJoin, loading;
        private LineEdit address;
        private bool busy;

        internal VersusScreen(NSubmenuStack stack) => this.stack = stack;
        protected override Control InitialFocusedControl => tabs[Array.IndexOf(VersusMode.All, options.Mode)];

        public override void _Ready() => EnsureBuilt();

        internal void EnsureBuilt()
        {
            if (back != null) return;
            back = GD.Load<PackedScene>("res://scenes/ui/back_button.tscn").Instantiate<NBackButton>();
            back.Name = "BackButton";
            AddChild(back);
            ConnectSignals();

            var margin = VersusUi.Margin(32, 20);
            AddChild(margin);
            margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            margin.AnchorLeft = .1f; margin.AnchorRight = .9f;
            margin.AnchorTop = .08f; margin.AnchorBottom = .91f;
            margin.MouseFilter = MouseFilterEnum.Ignore;

            var layout = VersusUi.Column(14);
            margin.AddChild(layout);
            layout.AddChild(VersusUi.Text("Spire Versus", 46, true));
            var split = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            split.AddThemeConstantOverride("separation", 42);
            layout.AddChild(split);

            var modesScroll = new ScrollContainer
            {
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                CustomMinimumSize = new Vector2(282, 0),
                FollowFocus = true
            };
            split.AddChild(modesScroll);
            var modes = VersusUi.Column(4);
            modesScroll.AddChild(modes);
            var tabScene = GD.Load<PackedScene>("res://scenes/screens/settings_tab.tscn");
            for (int index = 0; index < tabs.Length; index++)
            {
                var mode = VersusMode.All[index];
                var tab = tabs[index] = tabScene.Instantiate<NSettingsTab>();
                modes.AddChild(tab);
                tab.SetLabel(mode.Title);
                tab.Released += _ => { if (!busy) { options.Mode = mode; Refresh(); } };
            }

            var details = VersusUi.Column(12);
            details.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            split.AddChild(details);
            var scroll = new ScrollContainer
            {
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                FollowFocus = true
            };
            var panel = VersusUi.Parchment();
            panel.SizeFlagsVertical = SizeFlags.ExpandFill;
            details.AddChild(panel);
            panel.AddChild(scroll);
            var body = VersusUi.Column(14);
            body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            scroll.AddChild(body);
            title = VersusUi.Text("", 40, true); body.AddChild(title);
            description = VersusUi.Text(""); body.AddChild(description);

            modeSettings = VersusUi.Column(8); body.AddChild(modeSettings);
            modeSettings.AddChild(VersusUi.Text("Mode settings", 30, true));
            var hp = VersusUi.Column(5); modeSettings.AddChild(hp);
            hp.AddChild(VersusUi.Text("Duel HP only. Your run HP is preserved."));
            health = VersusUi.Action(hp, "", () => { options.HpMultiplier = (byte)(options.HpMultiplier % 4 + 1); Refresh(); });
            var prep = VersusUi.Column(5); modeSettings.AddChild(prep); preparationGroup = prep;
            prep.AddChild(VersusUi.Text("Starting deck preparation for you. Your opponent chooses their own."));
            preparation = VersusUi.Action(prep, "", () => { options.Preparation = (DuelPreparation)(((int)options.Preparation + 1) % 4); Refresh(); });

            body.AddChild(VersusUi.Text("Connection", 30, true));
            var transports = new HBoxContainer(); transports.AddThemeConstantOverride("separation", 16); body.AddChild(transports);
            steam = VersusUi.Action(transports, "Steam", () => ChangeTransport(VersusTransport.Steam));
            lan = VersusUi.Action(transports, "LAN / Direct IP", () => ChangeTransport(VersusTransport.Lan));
            lan.Visible = OperatingSystem.IsWindows();
            connection = VersusUi.Text(""); body.AddChild(connection);

            var joinRow = new HBoxContainer(); body.AddChild(joinRow); lanJoin = joinRow;
            address = new LineEdit { PlaceholderText = "Host IPv4 address", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            joinRow.AddChild(address);
            address.TextSubmitted += value => { _ = Join(); };
            join = VersusUi.Action(joinRow, "Join by IP", () => _ = Join());

            var footer = new HBoxContainer(); footer.AddThemeConstantOverride("separation", 20); details.AddChild(footer);
            create = VersusUi.Action(footer, "Create Lobby", () => _ = Create());
            feedback = VersusUi.Text("", 22); footer.AddChild(feedback);
            foreach (var tab in tabs) tab.FocusNeighborRight = tab.GetPathTo(create);
            create.FocusNeighborLeft = create.GetPathTo(tabs[0]);

            loading = GD.Load<PackedScene>("res://scenes/screens/main_menu/loading_overlay.tscn").Instantiate<Control>();
            AddChild(loading);
            loading.Hide();

            // Add the native Back button last in draw order so it remains above the margins.
            MoveChild(back, GetChildCount() - 1);
            Refresh();
        }

        private void ChangeTransport(VersusTransport transport)
        {
            options.Transport = transport;
            Refresh();
        }

        private void Refresh()
        {
            title.Text = options.Mode.Title;
            description.Text = options.Mode.Description;
            for (int index = 0; index < tabs.Length; index++)
                if (VersusMode.All[index] == options.Mode) tabs[index].Select();
                else tabs[index].Deselect();
            modeSettings.Visible = options.Mode.HasDuel;
            preparationGroup.Visible = options.Mode.Progressive;
            health.SetText($"Duel HP ×{options.HpMultiplier}");
            preparation.SetText(options.Preparation == DuelPreparation.ChooseInLobby ? "Choose in lobby" : options.Preparation.ToString());
            bool direct = options.Transport == VersusTransport.Lan;
            steam.SetText(direct ? "Steam" : "Steam ✓");
            lan.SetText(direct ? "LAN / Direct IP ✓" : "LAN / Direct IP");
            lanJoin.Visible = direct;
            connection.Text = direct
                ? $"Host on your local network, including compatible mobile clients.\nLocal address: {VersusLanHost.AddressText()}"
                : "Host an online lobby using Steam multiplayer.";
        }

        private async Task Create()
        {
            if (busy) return;
            var request = options.ForHost();
            await RunBusy("Creating lobby…", () => VersusMenu.CreateLobby(request, loading, stack));
        }

        private async Task Join()
        {
            if (busy || options.Transport != VersusTransport.Lan) return;
            if (!IPAddress.TryParse(address.Text.Trim(), out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            {
                feedback.Text = "Enter the host's IPv4 address.";
                return;
            }
            await RunBusy("Joining LAN lobby…", () => stack.PushSubmenuType<NJoinFriendScreen>()
                .JoinGameAsync(VersusLanHost.Client(ip.ToString())));
        }

        private async Task RunBusy(string label, Func<Task> action)
        {
            busy = true;
            feedback.Text = label;
            foreach (var button in new[] { create, steam, lan, health, preparation, join }) button.SetEnabled(false);
            back.SetEnabled(false);
            try { await action(); }
            catch (Exception error)
            {
                GD.PushError($"[Spire Versus] {error}");
                NModalContainer.Instance.Add(NErrorPopup.Create("Spire Versus", "The connection could not be started.", false));
            }
            finally
            {
                if (GodotObject.IsInstanceValid(this))
                {
                    busy = false;
                    feedback.Text = "";
                    foreach (var button in new[] { create, steam, lan, health, preparation, join }) button.SetEnabled(true);
                    back.SetEnabled(true);
                }
            }
        }
    }
}
