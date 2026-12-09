using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireVersus.Integration
{
    internal sealed partial class VersusScreen : NSubmenu
    {
        private readonly NSubmenuStack stack;
        private readonly VersusLobbyOptions options;
        private NBackButton back;
        private NPopupYesNoButton steam, lan, health, preparation, create, nativeDuel;
        private Label title, description, connection, feedback;
        private NSubmenuPortrait portrait;
        private Control modeSettings, preparationGroup, loading;
        private bool busy;

        internal VersusScreen(NSubmenuStack stack, VersusLobbyOptions options)
        {
            this.stack = stack;
            this.options = options;
        }

        protected override Control InitialFocusedControl => steam;
        public override Control DefaultFocusedControl => InitialFocusedControl;
        public override void _Ready() => EnsureBuilt();
        protected override void OnSubmenuShown() => VersusUi.RevealBack(back);

        internal void EnsureBuilt()
        {
            if (back != null) return;
            back = VersusUi.AddBack(this);
            ConnectSignals();

            var margin = VersusUi.Margin(25, 18);
            AddChild(margin);
            margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            margin.AnchorLeft = .08f; margin.AnchorRight = .92f;
            margin.OffsetTop = 70; margin.OffsetBottom = -142;
            margin.MouseFilter = MouseFilterEnum.Ignore;

            var split = new HBoxContainer();
            split.AddThemeConstantOverride("separation", 42);
            margin.AddChild(split);
            var identity = VersusUi.Column(20);
            identity.CustomMinimumSize = new Vector2(315, 0);
            identity.Alignment = BoxContainer.AlignmentMode.Center;
            split.AddChild(identity);
            title = VersusUi.Text("", 42, true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            identity.AddChild(title);

            var frame = new CenterContainer();
            identity.AddChild(frame);
            portrait = GD.Load<PackedScene>("res://scenes/screens/main_menu/submenu_portrait.tscn").Instantiate<NSubmenuPortrait>();
            portrait.CustomMinimumSize = new Vector2(252, 192);
            frame.AddChild(portrait);

            var panel = VersusUi.InfoPanel(28);
            panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            split.AddChild(panel);
            var details = VersusUi.Column(14);
            panel.AddChild(details);
            var scroll = new ScrollContainer
            {
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                FollowFocus = true
            };
            details.AddChild(scroll);
            var body = VersusUi.Column(14);
            body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            scroll.AddChild(body);
            body.AddChild(VersusUi.Text("Match rules", 34, true));
            description = VersusUi.Text("");
            body.AddChild(description);

            modeSettings = VersusUi.Column(8);
            body.AddChild(modeSettings);
            modeSettings.AddChild(VersusUi.Text("Mode settings", 30, true));
            modeSettings.AddChild(VersusUi.Text("Duel HP only. Your run HP is preserved."));
            health = VersusUi.Action(modeSettings, "", () =>
            {
                options.HpMultiplier = (byte)(options.HpMultiplier % 4 + 1);
                RefreshSettings();
            });
            var prep = VersusUi.Column(5);
            preparationGroup = prep;
            modeSettings.AddChild(prep);
            prep.AddChild(VersusUi.Text("Use your character’s cards. Drafted: pick 1 of 3 eight times. Constructed: choose eight cards. Randomized: roll an eight-card deck."));
            preparation = VersusUi.Action(prep, "", () =>
            {
                options.Preparation = (DuelPreparation)(((int)options.Preparation + 1) % 4);
                RefreshSettings();
            });

            body.AddChild(VersusUi.Text("Connection", 30, true));
            var transports = new HFlowContainer();
            transports.AddThemeConstantOverride("h_separation", 16);
            body.AddChild(transports);
            steam = VersusUi.Action(transports, "Steam", () => ChangeTransport(VersusTransport.Steam));
            lan = VersusUi.Action(transports, "LAN / Direct IP", () => ChangeTransport(VersusTransport.Lan));
            lan.Visible = OperatingSystem.IsWindows();
            connection = VersusUi.Text("");
            body.AddChild(connection);

            var footer = new HBoxContainer();
            footer.AddThemeConstantOverride("separation", 20);
            details.AddChild(footer);
            feedback = VersusUi.Text("", 22);
            footer.AddChild(feedback);
            nativeDuel = VersusUi.Action(footer, "Starter fight", () => _ = Create(true));
            nativeDuel.TooltipText = "One fight with vanilla starting decks and HP. Skip preparation and use immediate damage.";
            create = VersusUi.Action(footer, "Create Lobby", () => _ = Create());

            loading = GD.Load<PackedScene>("res://scenes/screens/main_menu/loading_overlay.tscn").Instantiate<Control>();
            AddChild(loading);
            loading.Hide();
            MoveChild(back, GetChildCount() - 1);
        }

        internal void RefreshMode()
        {
            title.Text = options.Mode.Title;
            description.Text = options.Mode.Description;
            VersusArtwork.Apply(portrait, options.Mode.Art);
            modeSettings.Visible = options.Mode.HasDuel;
            preparationGroup.Visible = options.Mode.Progressive;
            nativeDuel.Visible = options.Mode.Progressive;
            RefreshSettings();
        }

        private void ChangeTransport(VersusTransport transport)
        {
            options.Transport = transport;
            RefreshSettings();
        }

        private void RefreshSettings()
        {
            health.SetText($"Duel HP ×{options.HpMultiplier}");
            preparation.SetText(options.Preparation == DuelPreparation.ChooseInLobby ? "Choose after ready" : options.Preparation.ToString());
            bool direct = options.Transport == VersusTransport.Lan;
            steam.SetText(direct ? "Steam" : "Steam ✓");
            lan.SetText(direct ? "LAN / Direct IP ✓" : "LAN / Direct IP");
            connection.Text = direct
                ? $"Host on your local network. Guests join through Multiplayer → Join.\nLocal address (UDP {VersusLanHost.Port}): {VersusLanHost.AddressText()}"
                : "Host an online lobby using Steam multiplayer.";
        }

        private async Task Create(bool native = false)
        {
            if (busy) return;
            busy = true;
            feedback.Text = "Creating lobby…";
            foreach (var button in new[] { create, nativeDuel, steam, lan, health, preparation }) button.SetEnabled(false);
            back.SetEnabled(false);
            try
            {
                var host = options.ForHost();
                if (native) host = host with { NativeDuel = true, HpMultiplier = 1 };
                await VersusMenu.CreateLobby(host, loading, stack);
            }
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
                    foreach (var button in new[] { create, nativeDuel, steam, lan, health, preparation }) button.SetEnabled(true);
                    if (Visible) VersusUi.RevealBack(back);
                }
            }
        }
    }
}
