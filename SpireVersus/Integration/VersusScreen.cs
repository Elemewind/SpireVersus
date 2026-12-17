using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using SpireVersus.Combat;

namespace SpireVersus.Integration
{
    internal sealed partial class VersusScreen : NSubmenu
    {
        private readonly NSubmenuStack stack;
        private readonly VersusLobbyOptions options;
        private NBackButton back;
        private NPopupYesNoButton create;
        private Button nativeDuel;
        private CheckBox steam, lan;
        private VersusStepper health, preparation;
        private Label title, description, connection, preparationHint;
        private ScrollContainer scroll;
        private BoxContainer split, identity;
        private Control layout, modeSettings, preparationGroup, loading;
        private HFlowContainer footer;
        private string lanAddress;
        private NSubmenuPortrait portrait;
        private bool busy;

        internal VersusScreen(NSubmenuStack stack, VersusLobbyOptions options)
        {
            this.stack = stack;
            this.options = options;
        }

        protected override Control InitialFocusedControl => options.Mode.HasDuel ? health.FirstControl :
            options.Transport == VersusTransport.Lan && OperatingSystem.IsWindows() ? lan : steam;
        public override Control DefaultFocusedControl => InitialFocusedControl;
        public override void _Ready() => EnsureBuilt();
        protected override void OnSubmenuShown() => VersusUi.RevealBack(back);

        internal void EnsureBuilt()
        {
            if (back != null) return;
            back = VersusUi.AddBack(this);
            ConnectSignals();

            layout = new Control { MouseFilter = MouseFilterEnum.Ignore };
            AddChild(layout);
            layout.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

            scroll = new ScrollContainer
            {
                FollowFocus = true,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
            };
            layout.AddChild(scroll);
            scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            split = new BoxContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                Alignment = BoxContainer.AlignmentMode.Center
            };
            scroll.AddChild(split);
            BuildIdentity();

            var body = VersusUi.Column(11);
            body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            body.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            split.AddChild(body);
#if STS2_115
            BuildSavePicker(body);
#endif
            BuildRaceRules(body);
            BuildMatchRules(body);
            BuildSeed(body);
            BuildConnection(body);

            footer = Row(layout);
            footer.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
            footer.Alignment = FlowContainer.AlignmentMode.End;
            footer.GrowVertical = GrowDirection.Begin;
            footer.MouseFilter = MouseFilterEnum.Ignore;
            BuildPresetControls(footer, body);
            nativeDuel = VersusSettingControls.Secondary(footer, "Starter fight", () => _ = Create(true));
            nativeDuel.TooltipText = "A single duel with starter decks and normal HP.";
            create = VersusUi.Action(footer, "New Match", () => _ = Create());
            create.FocusMode = FocusModeEnum.All;

            Resized += FitLayout;
            scroll.Resized += FitSections;
            footer.MinimumSizeChanged += PositionScroll;
            FitLayout();

            loading = GD.Load<PackedScene>("res://scenes/screens/main_menu/loading_overlay.tscn").Instantiate<Control>();
            AddChild(loading);
            loading.Hide();
        }

        private void BuildIdentity()
        {
            identity = VersusUi.Column(10);
            identity.Alignment = BoxContainer.AlignmentMode.Center;
            identity.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            split.AddChild(identity);
            title = VersusUi.Text("", 38, true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            identity.AddChild(title);

            var frame = new CenterContainer();
            identity.AddChild(frame);
            portrait = GD.Load<PackedScene>("res://scenes/screens/main_menu/submenu_portrait.tscn").Instantiate<NSubmenuPortrait>();
            portrait.CustomMinimumSize = new Vector2(252, 192);
            frame.AddChild(portrait);
            description = VersusUi.Text("", 23);
            description.HorizontalAlignment = HorizontalAlignment.Center;
            identity.AddChild(description);
        }

        private void BuildMatchRules(Control body)
        {
            modeSettings = VersusUi.Column(6);
            body.AddChild(modeSettings);
            modeSettings.AddChild(VersusUi.Text("Duel settings", 27, true));
            health = VersusSettingControls.Stepper(modeSettings, "Duel HP", 1, 4, value => $"×{value}",
                value =>
                {
                    options.HpMultiplier = (byte)value;
                    SettingsChanged();
                });
            health.Control.TooltipText = "Scales each character’s HP for duels.";
            var prep = VersusUi.Column(3);
            preparationGroup = prep;
            modeSettings.AddChild(prep);
            preparation = VersusSettingControls.Stepper(prep, "Deck preparation", (int)DuelPreparation.Drafted,
                (int)DuelPreparation.Randomized, value => ((DuelPreparation)value).ToString(),
                value =>
                {
                    options.Preparation = (DuelPreparation)value;
                    SettingsChanged();
                });
            preparationHint = VersusUi.Text("", 20);
            prep.AddChild(preparationHint);
            BuildRuleControls(modeSettings);
        }

        private void BuildConnection(Control body)
        {
            var section = VersusUi.Column(4);
            body.AddChild(section);
            section.AddChild(VersusUi.Text("Connection", 27, true));
            var choices = Row(section);
            steam = VersusSettingControls.Toggle(choices, "Steam", _ => ChangeTransport(VersusTransport.Steam));
            lan = VersusSettingControls.Toggle(choices, "LAN / Direct IP", _ => ChangeTransport(VersusTransport.Lan));
            lan.Visible = OperatingSystem.IsWindows();
            connection = VersusUi.Text("", 21);
            section.AddChild(connection);
        }

        private static HFlowContainer Row(Control parent)
        {
            var row = new HFlowContainer();
            row.AddThemeConstantOverride("h_separation", 12);
            row.AddThemeConstantOverride("v_separation", 4);
            parent.AddChild(row);
            return row;
        }

        internal static bool UseStackedLayout(float availableWidth) => availableWidth < 840;

        private void FitLayout()
        {
            float gutter = Math.Max(Math.Clamp(Size.X * .06f, 20f, 78f), (Size.X - 1200f) * .5f);
            layout.OffsetLeft = gutter;
            layout.OffsetRight = -gutter;
            // The Back arrow has its own absolute corner and animation. Leave its native hit area clear.
            footer.OffsetLeft = Math.Max(0, 164 - gutter);
            footer.OffsetBottom = -32;
            PositionScroll();
        }

        private void PositionScroll()
        {
            float height = footer.GetCombinedMinimumSize().Y;
            footer.OffsetTop = footer.OffsetBottom - height;
            scroll.OffsetTop = 36;
            scroll.OffsetBottom = -Math.Max(126, height + 46);
            FitSections();
        }

        private void FitSections()
        {
            bool stacked = UseStackedLayout(scroll.Size.X);
            split.Vertical = stacked;
            split.AddThemeConstantOverride("separation", stacked ? 26 : 56);
            identity.CustomMinimumSize = new Vector2(stacked ? 0 : 340, 0);
            identity.SizeFlagsHorizontal = stacked ? SizeFlags.ExpandFill : SizeFlags.Fill;
        }

        internal void RefreshMode()
        {
            title.Text = options.Mode.Title;
            description.Text = options.Mode.Description;
            VersusArtwork.Apply(portrait, options.Mode.Art);
            modeSettings.Visible = options.Mode.HasDuel;
            preparationGroup.Visible = options.Mode.Progressive;
            nativeDuel.Visible = options.Mode.Progressive;
            scroll.ScrollVertical = 0;
#if STS2_115
            savePanel.Hide();
#endif
            RefreshSeed();
            RefreshSettings();
        }

        private bool CanHost => options.Transport != VersusTransport.Lan || OperatingSystem.IsWindows();

        private void ChangeTransport(VersusTransport transport)
        {
            if (busy || options.Transport == transport)
            {
                RefreshSettings();
                return;
            }
            options.Transport = transport;
            SettingsChanged();
        }

        private void RefreshSettings()
        {
            RefreshRaceRules();
            RefreshRuleControls();
            health.ShowValue(options.HpMultiplier);
            if (options.Mode.Progressive) preparation.ShowValue((int)options.Preparation);
            int deckSize = options.Rules.Progressive.StartingDeckSize;
            preparationHint.Text = options.Preparation switch
            {
                DuelPreparation.Drafted => $"Both players draft {deckSize} cards and choose a starting relic.",
                DuelPreparation.Constructed => $"Both players choose {deckSize} character cards and a starting relic.",
                DuelPreparation.Randomized => $"Both players roll {deckSize} cards and a starting relic.",
                _ => ""
            };
            bool direct = options.Transport == VersusTransport.Lan;
            steam.SetPressedNoSignal(!direct);
            lan.SetPressedNoSignal(direct);
            connection.Text = !CanHost ? "LAN hosting requires Windows. Choose Steam to host here." :
                direct ? $"Guests enter {lanAddress ??= VersusLanHost.AddressText(1)}" :
                "Friends join through Steam.";
            RefreshHostingActions();
        }

        private void RefreshHostingActions()
        {
            create.SetEnabled(!busy && CanHost && validSeed);
            nativeDuel.Disabled = busy || !CanHost;
        }

        private async Task Create(bool native = false, VersusHostOptions restored = null)
        {
            if (busy || restored == null && (!CanHost || (!native && !validSeed))) return;
            busy = true;
            if (native) nativeDuel.Text = "Opening…";
            else create.SetText("Opening…");
            create.SetEnabled(false);
            nativeDuel.Disabled = true;
            back.SetEnabled(false);
            try
            {
                var host = restored ?? options.ForHost();
                if (native) host = host with { NativeDuel = true, HpMultiplier = 1, Preparation = DuelPreparation.None,
                    Rules = host.Rules with { StartingLives = 3, CheckpointMask = 7, Progressive = ProgressiveRules.Default } };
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
                    create.SetText("New Match");
                    nativeDuel.Text = "Starter fight";
                    RefreshSettings();
                    if (IsVisibleInTree())
                    {
                        VersusUi.RevealBack(back);
                        if (CanHost && NModalContainer.Instance?.OpenModal == null)
                            create.GrabFocus();
                    }
                }
            }
        }
    }
}
