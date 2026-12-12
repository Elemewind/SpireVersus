using System;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace SpireVersus.Integration
{
    internal static class VersusSettingControls
    {
        private const string SettingsArrow = "res://images/packed/common_ui/settings_tiny_left_arrow.png";
        private const string TickboxSprites = "res://images/atlases/ui_atlas.sprites/";
        private const string Reticle = "res://scenes/ui/selection_reticle.tscn";
        private static readonly Color Selected = new(.937255f, .784314f, .317647f);

        internal static int StepValue(int value, int direction, int minimum, int maximum) =>
            Math.Clamp(value + direction, minimum, maximum);

        internal static VersusStepper Stepper(Control parent, string label, int minimum, int maximum,
            Func<int, string> display, Action<int> changed) =>
            new(parent, label, minimum, maximum, display, changed);

        internal static CheckBox Toggle(Control parent, string label, Action<bool> changed)
        {
            var button = new CheckBox { Text = label, CustomMinimumSize = new Vector2(0, 44) };
            var ticked = GD.Load<Texture2D>(TickboxSprites + "checkbox_ticked.tres");
            var unticked = GD.Load<Texture2D>(TickboxSprites + "checkbox_unticked.tres");
            foreach (var state in new[] { "checked", "radio_checked", "checked_disabled", "radio_checked_disabled" })
                button.AddThemeIconOverride(state, ticked);
            foreach (var state in new[] { "unchecked", "radio_unchecked", "unchecked_disabled", "radio_unchecked_disabled" })
                button.AddThemeIconOverride(state, unticked);
            button.AddThemeConstantOverride("check_v_offset", 0);
            button.AddThemeConstantOverride("h_separation", 7);
            Style(parent, button);
            button.Toggled += changed.Invoke;
            return button;
        }

        internal static Button Secondary(Control parent, string label, Action released)
        {
            var button = new Button { Text = label, CustomMinimumSize = new Vector2(0, 44) };
            Style(parent, button);
            button.Pressed += released.Invoke;
            return button;
        }

        internal static Button Arrow(Control parent, bool right, string label, Action pressed)
        {
            var button = new Button { CustomMinimumSize = new Vector2(48, 48), TooltipText = label };
            var arrow = new TextureRect
            {
                Texture = GD.Load<Texture2D>(SettingsArrow),
                FlipH = right,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
            };
            button.AddChild(arrow);
            arrow.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            arrow.OffsetLeft = arrow.OffsetTop = 10;
            arrow.OffsetRight = arrow.OffsetBottom = -10;
            button.MouseEntered += () => arrow.SelfModulate = button.Disabled ? new Color(.5f, .5f, .5f) : Selected;
            button.MouseExited += () => arrow.SelfModulate = Colors.White;
            button.FocusEntered += () => arrow.SelfModulate = Selected;
            button.FocusExited += () => arrow.SelfModulate = Colors.White;
            button.Pressed += pressed.Invoke;
            Style(parent, button);
            return button;
        }

        private static void Style(Control parent, Button button)
        {
            var font = GD.Load<Font>("res://themes/kreon_bold_glyph_space_one.tres");
            button.AddThemeFontOverride("font", font);
            button.AddThemeFontSizeOverride("font_size", 23);
            button.AddThemeColorOverride("font_color", VersusUi.Cream);
            foreach (var state in new[] { "font_pressed_color", "font_hover_color", "font_hover_pressed_color", "font_focus_color" })
                button.AddThemeColorOverride(state, Selected);
            var flat = new StyleBoxEmpty();
            flat.SetContentMargin(Side.Left, 10);
            flat.SetContentMargin(Side.Right, 10);
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
                button.AddThemeStyleboxOverride(state, flat);
            var reticle = GD.Load<PackedScene>(Reticle).Instantiate<NSelectionReticle>();
            button.AddChild(reticle);
            reticle.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            button.FocusEntered += reticle.OnSelect;
            button.FocusExited += reticle.OnDeselect;
            button.MouseEntered += () =>
            {
                if (!button.Disabled && !button.HasFocus()) SfxCmd.Play("event:/sfx/ui/clicks/ui_hover", 1f);
            };
            button.FocusEntered += () =>
            {
                if (!button.Disabled && !button.IsHovered()) SfxCmd.Play("event:/sfx/ui/clicks/ui_hover", 1f);
            };
            button.ButtonDown += () => SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 1f);
            parent.AddChild(button);
        }
    }

    internal sealed class VersusStepper
    {
        private readonly int minimum, maximum;
        private readonly Func<int, string> display;
        private readonly Label shown;
        private readonly Button minus, plus;
        private int value;
        internal Control Control { get; }
        internal Control FirstControl => minus.Disabled ? plus : minus;

        internal VersusStepper(Control parent, string label, int minimum, int maximum,
            Func<int, string> display, Action<int> changed)
        {
            this.minimum = minimum;
            this.maximum = maximum;
            this.display = display;
            // The native focus corners extend past the button. Keep them inside the scroll viewport.
            var inset = new MarginContainer { MouseFilter = Godot.Control.MouseFilterEnum.Ignore };
            inset.AddThemeConstantOverride("margin_right", 18);
            parent.AddChild(inset);
            var row = new HBoxContainer { SizeFlagsHorizontal = Godot.Control.SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 8);
            Control = row;
            inset.AddChild(row);
            var name = VersusUi.Text(label, 24);
            name.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(name);

            minus = VersusSettingControls.Arrow(row, false, $"Previous {label.ToLowerInvariant()}",
                () => changed(VersusSettingControls.StepValue(value, -1, minimum, maximum)));
            shown = VersusUi.Text("", 23, true);
            shown.AutowrapMode = TextServer.AutowrapMode.Off;
            shown.SizeFlagsHorizontal = Godot.Control.SizeFlags.Fill;
            shown.CustomMinimumSize = new Vector2(142, 0);
            shown.HorizontalAlignment = HorizontalAlignment.Center;
            shown.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(shown);
            plus = VersusSettingControls.Arrow(row, true, $"Next {label.ToLowerInvariant()}",
                () => changed(VersusSettingControls.StepValue(value, 1, minimum, maximum)));
            minus.FocusNeighborRight = minus.GetPathTo(plus);
            plus.FocusNeighborLeft = plus.GetPathTo(minus);
        }

        internal void ShowValue(int current)
        {
            value = current;
            shown.Text = display(current);
            bool moveRight = minus.HasFocus() && current <= minimum;
            bool moveLeft = plus.HasFocus() && current >= maximum;
            minus.Disabled = current <= minimum;
            plus.Disabled = current >= maximum;
            minus.GetChild<TextureRect>(0).SelfModulate = minus.Disabled ? new Color(.5f, .5f, .5f) : Colors.White;
            plus.GetChild<TextureRect>(0).SelfModulate = plus.Disabled ? new Color(.5f, .5f, .5f) : Colors.White;
            if (moveRight) plus.GrabFocus();
            if (moveLeft) minus.GrabFocus();
        }
    }
}
