using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace SpireVersus.Integration
{
    internal static class VersusUi
    {
        private const string ActionScene = "res://scenes/ui/abandon_run_yes_button.tscn";

        internal static Label Text(string text, int size = 24, bool heading = false) => new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        }.ApplyFont(size, heading);

        private static Label ApplyFont(this Label label, int size, bool heading)
        {
            var path = heading ? "res://themes/spectral_glphy_space_two.tres" : "res://themes/kreon_regular_shared.tres";
            label.AddThemeFontOverride("font", GD.Load<Font>(path));
            label.AddThemeFontSizeOverride("font_size", size);
            return label;
        }

        internal static NPopupYesNoButton Action(Control parent, string label, Action action)
        {
            var button = GD.Load<PackedScene>(ActionScene).Instantiate<NPopupYesNoButton>();
            parent.AddChild(button);
            button.DisconnectHotkeys();
            button.SetText(label);
            button.Released += _ => action();
            return button;
        }

        internal static VBoxContainer Column(int gap)
        {
            var column = new VBoxContainer();
            column.AddThemeConstantOverride("separation", gap);
            return column;
        }

        internal static MarginContainer Margin(int horizontal, int vertical)
        {
            var margin = new MarginContainer();
            margin.AddThemeConstantOverride("margin_left", horizontal);
            margin.AddThemeConstantOverride("margin_right", horizontal);
            margin.AddThemeConstantOverride("margin_top", vertical);
            margin.AddThemeConstantOverride("margin_bottom", vertical);
            return margin;
        }

        internal static PanelContainer Parchment()
        {
            var background = new StyleBoxTexture { Texture = GD.Load<Texture2D>("res://images/ui/fuzzy_nine_patch_char_select.png") };
            foreach (var side in new[] { Side.Left, Side.Top, Side.Right, Side.Bottom })
            {
                background.SetTextureMargin(side, 26);
                background.SetContentMargin(side, 18);
            }
            var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            panel.AddThemeStyleboxOverride("panel", background);
            return panel;
        }
    }
}
