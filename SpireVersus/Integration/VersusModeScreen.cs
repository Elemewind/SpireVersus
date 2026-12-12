using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireVersus.Integration
{
    internal sealed partial class VersusModeScreen : NSubmenu
    {
        private readonly NSubmenuStack stack;
        private readonly VersusLobbyOptions options = new();
        private NBackButton back;
        private NSubmenuButton first;
        private VersusScreen configuration;

        internal VersusModeScreen(NSubmenuStack stack) => this.stack = stack;
        protected override Control InitialFocusedControl => first;
        public override void _Ready() => EnsureBuilt();
        protected override void OnSubmenuShown() => VersusUi.RevealBack(back);

        internal void EnsureBuilt()
        {
            if (back != null) return;
            back = VersusUi.AddBack(this);
            ConnectSignals();

            var scroll = new ScrollContainer
            {
                FollowFocus = true,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
            };
            AddChild(scroll);
            scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            scroll.OffsetLeft = 28; scroll.OffsetRight = -28;
            scroll.OffsetTop = 38; scroll.OffsetBottom = -140;

            var layout = VersusUi.Column(18);
            layout.Alignment = BoxContainer.AlignmentMode.Center;
            layout.SizeFlagsHorizontal = layout.SizeFlagsVertical = SizeFlags.ExpandFill;
            scroll.AddChild(layout);
            var title = VersusUi.Text("Spire Versus", 42, true);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            layout.AddChild(title);

            var cards = new HFlowContainer
            {
                Alignment = FlowContainer.AlignmentMode.Center,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            cards.AddThemeConstantOverride("h_separation", 0);
            cards.AddThemeConstantOverride("v_separation", 18);
            layout.AddChild(cards);
            foreach (var mode in VersusMode.All)
            {
                var card = VersusUi.SelectionPanel(cards, mode.Art.ToString(), mode.Title, mode.ShortDescription, mode.Art);
                first ??= card;
                card.Released += _ => OpenConfiguration(mode);
            }
            MoveChild(back, GetChildCount() - 1);
        }

        private void OpenConfiguration(VersusMode mode)
        {
            if (!Visible) return;
            options.Mode = mode;
            if (!GodotObject.IsInstanceValid(configuration))
            {
                configuration = new VersusScreen(stack, options) { Name = "SpireVersusConfiguration", Visible = false };
                configuration.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                stack.AddChild(configuration);
                configuration.EnsureBuilt();
            }

            configuration.OpenSettings(mode);
            stack.Push(configuration);
        }
    }
}
