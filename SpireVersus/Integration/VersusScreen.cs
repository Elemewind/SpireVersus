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
        private Label title, description, connection, preparationHint, starterHint;
        private ScrollContainer scroll;
        private BoxContainer split, identity;
        private string lanAddress;
        private NSubmenuPortrait portrait;
        private Control modeSettings, preparationGroup, loading;
        private bool busy;

        internal VersusScreen(NSubmenuStack stack, VersusLobbyOptions options)
        {
            this.stack = stack;
            this.options = options;
        }

        protected override Control InitialFocusedControl => options.Transport == VersusTransport.Lan && OperatingSystem.IsWindows() ? lan : steam;
        public override Control DefaultFocusedControl => InitialFocusedControl;
        public override void _Ready() => EnsureBuilt();
        protected override void OnSubmenuShown() => VersusUi.RevealBack(back);

        internal void EnsureBuilt()
        {
            if (back != null) return;
            back = VersusUi.AddBack(this);
            ConnectSignals();

            var margin = VersusUi.Margin(12, 12);
            AddChild(margin);
            margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            margin.AnchorLeft = .065f;
            margin.AnchorRight = .935f;
            margin.OffsetTop = 38;
            margin.OffsetBottom = -138;
            scroll = new ScrollContainer
            {
                FollowFocus = true,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
            };
            margin.AddChild(scroll);
            split = new BoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                Alignment = BoxContainer.AlignmentMode.Center
            };
            scroll.AddChild(split);
            identity = new BoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            identity.AddThemeConstantOverride("separation", 14);
            split.AddChild(identity);
            title = VersusUi.Text("", 38, true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            identity.AddChild(title);

            var frame = new CenterContainer();
            identity.AddChild(frame);
            portrait = GD.Load<PackedScene>("res://scenes/screens/main_menu/submenu_portrait.tscn").Instantiate<NSubmenuPortrait>();
            portrait.CustomMinimumSize = new Vector2(252, 192);
            frame.AddChild(portrait);

            var panel = VersusUi.InfoPanel(22);
            panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            panel.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            split.AddChild(panel);
            var body = VersusUi.Column(12);
            panel.AddChild(body);
            description = VersusUi.Text("");
            body.AddChild(description);

            modeSettings = VersusUi.Column(8);
            body.AddChild(modeSettings);
            modeSettings.AddChild(VersusUi.Text("Duel settings", 26, true));
            var hpRow = Row(modeSettings);
            health = VersusUi.Action(hpRow, "", () =>
            {
                options.HpMultiplier = (byte)(options.HpMultiplier % 4 + 1);
                SettingsChanged();
            });
            hpRow.AddChild(VersusUi.Text("Only during duels", 20));
            var prep = VersusUi.Column(4);
            preparationGroup = prep;
            modeSettings.AddChild(prep);
            preparation = VersusUi.Action(Row(prep), "", () =>
            {
                options.Preparation = (DuelPreparation)(((int)options.Preparation + 1) % 4);
                SettingsChanged();
            });

            preparationHint = VersusUi.Text("", 20);
            prep.AddChild(preparationHint);
            BuildRuleControls(modeSettings);
            body.AddChild(VersusUi.Text("Connection", 26, true));
            var transports = Row(body);
            steam = VersusUi.Action(transports, "Steam", () => ChangeTransport(VersusTransport.Steam));
            lan = VersusUi.Action(transports, "LAN / Direct IP", () => ChangeTransport(VersusTransport.Lan));
            lan.Visible = OperatingSystem.IsWindows();
            connection = VersusUi.Text("");
            body.AddChild(connection);

            BuildPresetControls(body);
            var footer = Row(body);
            create = VersusUi.Action(footer, "Create Lobby", () => _ = Create());
            nativeDuel = VersusUi.Action(footer, "Starter fight", () => _ = Create(true));
            starterHint = VersusUi.Text("Starter fight uses your starting deck and normal HP for a single duel.", 20);
            body.AddChild(starterHint);
            scroll.Resized += FitLayout;
            FitLayout();

            loading = GD.Load<PackedScene>("res://scenes/screens/main_menu/loading_overlay.tscn").Instantiate<Control>();
            AddChild(loading);
            loading.Hide();
            MoveChild(back, GetChildCount() - 1);
        }

        private static HFlowContainer Row(Control parent)
        {
            var row = new HFlowContainer();
            row.AddThemeConstantOverride("h_separation", 14);
            row.AddThemeConstantOverride("v_separation", 6);
            parent.AddChild(row);
            return row;
        }

        private void FitLayout()
        {
            // The native portrait occupies 252 × 192 logical pixels. Stack the two sections
            // when the remaining detail column cannot comfortably hold the lobby actions.
            bool narrow = scroll.Size.X < 820;
            split.Vertical = narrow;
            split.AddThemeConstantOverride("separation", narrow ? 14 : 32);
            identity.Vertical = !narrow || scroll.Size.X < 500;
            identity.CustomMinimumSize = new Vector2(narrow ? 0 : 280, 0);
        }

        internal void RefreshMode()
        {
            title.Text = options.Mode.Title;
            description.Text = options.Mode.Description;
            VersusArtwork.Apply(portrait, options.Mode.Art);
            modeSettings.Visible = options.Mode.HasDuel;
            preparationGroup.Visible = options.Mode.Progressive;
            nativeDuel.Visible = starterHint.Visible = options.Mode.Progressive;
            scroll.ScrollVertical = 0;
            RefreshSettings();
        }

        private void ChangeTransport(VersusTransport transport)
        {
            options.Transport = transport;
            SettingsChanged();
        }

        private void RefreshSettings()
        {
            RefreshRuleControls();
            health.SetText($"Duel HP ×{options.HpMultiplier}");
            preparation.SetText(options.Preparation == DuelPreparation.ChooseInLobby ? "Choose after ready" : options.Preparation.ToString());
            preparationHint.Text = options.Preparation switch
            {
                DuelPreparation.Drafted => "Pick one of three cards eight times.",
                DuelPreparation.Constructed => "Choose eight cards from your character’s pool.",
                DuelPreparation.Randomized => "Roll an eight-card deck and a starting relic.",
                _ => "Choose your deck preparation after character selection."
            };
            preparationHint.Text += " Your opponent chooses their own preparation.";
            bool direct = options.Transport == VersusTransport.Lan;
            steam.SetText(direct ? "Steam" : "Steam ✓");
            lan.SetText(direct ? "LAN / Direct IP ✓" : "LAN / Direct IP");
            connection.Text = direct
                ? $"Join via direct IP · {lanAddress ??= VersusLanHost.AddressText(1)}"
                : "Friends can join through Steam.";
        }

        private async Task Create(bool native = false)
        {
            if (busy) return;
            busy = true;
            (native ? nativeDuel : create).SetText("Opening…");
            foreach (var button in new[] { create, nativeDuel, steam, lan, health, preparation }) button.SetEnabled(false);
            back.SetEnabled(false);
            try
            {
                var host = options.ForHost();
                if (native) host = host with { NativeDuel = true, HpMultiplier = 1, Preparation = DuelPreparation.ChooseInLobby,
                    Rules = host.Rules with { StartingLives = 3, CheckpointMask = 7 } };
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
                    create.SetText("Create Lobby");
                    nativeDuel.SetText("Starter fight");
                    foreach (var button in new[] { create, nativeDuel, steam, lan, health, preparation }) button.SetEnabled(true);
                    if (Visible)
                    {
                        VersusUi.RevealBack(back);
                        create.GrabFocus();
                    }
                }
            }
        }
    }
}
