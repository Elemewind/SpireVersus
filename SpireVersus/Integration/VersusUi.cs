using System;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace SpireVersus.Integration
{
    internal static class VersusUi
    {
        private const string ActionScene = "res://scenes/ui/abandon_run_yes_button.tscn";
        private const string CardScene = "res://scenes/ui/submenu_button.tscn";
        internal static readonly Color Cream = new(1f, .964706f, .886275f, 1f);
        private static readonly Color Gold = new(.937255f, .784314f, .317647f, 1f);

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
            label.AddThemeColorOverride("font_color", heading ? Gold : Cream);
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

        internal static NSubmenuButton SelectionPanel(Container parent, string name, string title, string description, VersusArt art)
        {
            var card = GD.Load<PackedScene>(CardScene).Instantiate<NSubmenuButton>();
            card.Name = name;
            parent.AddChild(card);
            card.GetNode<MegaLabel>("Title").SetTextAutoSize(title);
            card.GetNode<MegaRichTextLabel>("Description").Text = description;
            VersusArtwork.Apply(card.GetNode<NSubmenuPortrait>("SubmenuPortrait"), art);
            return card;
        }

        internal static NBackButton AddBack(Control parent)
        {
            var back = GD.Load<PackedScene>("res://scenes/ui/back_button.tscn").Instantiate<NBackButton>();
            back.Name = "BackButton";
            // Leave its native animation a reserved band below the mode cards and settings.
            back.OffsetTop = -132;
            back.OffsetBottom = -22;
            parent.AddChild(back);
            return back;
        }

        internal static void RevealBack(NBackButton back)
        {
            back.Show();
            if (!back.IsEnabled) back.Enable();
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

        internal static PanelContainer InfoPanel(int padding = 18)
        {
            // Match the native character info NinePatchRect. Tint the background only.
            var background = new StyleBoxTexture
            {
                Texture = GD.Load<Texture2D>("res://images/ui/fuzzy_nine_patch_char_select.png"),
                ModulateColor = new Color(0, 0, 0, .5f)
            };
            foreach (var side in new[] { Side.Left, Side.Top, Side.Right, Side.Bottom })
            {
                background.SetTextureMargin(side, 26);
                background.SetContentMargin(side, padding);
            }
            var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            panel.AddThemeStyleboxOverride("panel", background);
            return panel;
        }
    }
}
