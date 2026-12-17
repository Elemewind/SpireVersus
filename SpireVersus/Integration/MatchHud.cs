using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    internal sealed record MatchDetails(VersusMode Mode, bool Lan, string HostAddress, int PlayerCount,
        int Multiplier, CharacterModel LocalCharacter, CharacterModel Opponent, bool Starter, MatchRules Rules,
        DuelPreparation Preparation, string Seed)
    {
        internal static string Copyable(string address) =>
            !string.IsNullOrWhiteSpace(address) && IPEndPoint.TryParse(address, out var endpoint) && endpoint.Port == VersusLanHost.Port
                ? address : null;

        internal string Describe(string connection)
        {
            var lines = new List<string> { Starter ? "Progressive Duel · Starter fight" : Mode.Title,
                $"{(Lan ? "LAN" : "Steam")} · {connection}", $"{PlayerCount} players at embark" };
            if (Lan && HostAddress != null) lines.Add(HostAddress);
            if (!Mode.HasDuel) lines.Add($"Objective · {Rules.Race.Caption}");
            if (Seed != null) lines.Add($"Seed · {Seed}");
            if (Mode.HasDuel)
            {
                lines.Add(Starter ? "One fight · 1× HP" : $"{Rules.StartingLives} starting lives · {Multiplier}× duel HP");
                if (Mode.Checkpoints)
                {
                    lines.Add($"First player · {Rules.Arena.StartingPlayer}");
                    if (Rules.Arena.RoundLimit > 0) lines.Add($"Draw after {Rules.Arena.RoundLimit} rounds");
                }
                if (Mode.Checkpoints && Rules.CheckpointMask != 0)
                    lines.Add("Duel after act " + string.Join(", ", Enumerable.Range(1, 3).Where(i => (Rules.CheckpointMask & (1 << (i-1))) != 0)));
                if (Rules.NoPotions) lines.Add("No potions during PvP");
                if (Rules.ExtraEnergy > 0) lines.Add($"+{Rules.ExtraEnergy} energy each PvP turn");
                if (Rules.TurnSeconds > 0) lines.Add($"{Rules.TurnSeconds}s PvP turns");
                if (!Starter && Mode.Progressive)
                {
                    lines.Add($"Deck preparation · {Preparation}, {Rules.Progressive.StartingDeckSize} cards");
                    lines.Add($"Between rounds · {VersusScreen.RewardLabel(Rules.Progressive.Reward)}");
                }
            }
            return string.Join("\n", lines);
        }
    }

    internal sealed record HudState(string Heading, string Status, string Location = null, int Hp = 0,
        int MaxHp = 0, int? LocalLives = null, int? OpponentLives = null, string Connection = "Connected")
    {
        internal static string Activity(RunStatus status) => status switch {
            RunStatus.AtCheckpoint => "At checkpoint", RunStatus.Finished => "Finished",
            RunStatus.Defeated => "Defeated", _ => "Exploring"
        };
    }

    internal sealed class MatchHud
    {
        private const string NameFont = "res://themes/kreon_bold_glyph_space_one.tres";
        private const string RightArrow = "res://images/atlases/ui_atlas.sprites/settings_tiny_right_arrow.tres";
        private readonly VBoxContainer root, body;
        private readonly Button toggle;
        private readonly Label status, location, localLives, opponentLives, hp, detailsText;
        private readonly HBoxContainer counters, rival;
        private readonly Control bar, fill, details;
        private readonly MatchDetails match;
        private HudState previous;

        internal MatchHud(CanvasLayer layer, MatchDetails match)
        {
            this.match = match;
            root = VersusUi.Column(1);
            root.Name = "SpireVersusMatchHud";
            root.MouseFilter = Control.MouseFilterEnum.Ignore;
            layer.AddChild(root);
            root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
            root.GrowHorizontal = Control.GrowDirection.Begin;
            root.OffsetTop = 76;
            root.OffsetBottom = 76;
            var viewport = root.GetViewport();
            void Fit()
            {
                float width = viewport.GetVisibleRect().Size.X;
                float margin = Mathf.Clamp(width * .008f, 6, 16);
                root.OffsetRight = -margin;
                root.OffsetLeft = -margin - Mathf.Min(width - 2 * margin, Mathf.Clamp(width * .14f, 206, 310));
            }
            Fit();
            viewport.SizeChanged += Fit;
            root.TreeExiting += () => viewport.SizeChanged -= Fit;

            toggle = new Button { Flat = true, ToggleMode = true, FocusMode = Control.FocusModeEnum.All,
                Alignment = HorizontalAlignment.Right, IconAlignment = HorizontalAlignment.Right,
                ExpandIcon = true, Icon = GD.Load<Texture2D>(RightArrow), TooltipText = "Match details",
                CustomMinimumSize = new Vector2(0, 42) };
            toggle.AddThemeConstantOverride("icon_max_width", 18);
            toggle.AddThemeConstantOverride("h_separation", 6);
            Style(toggle, 20, true);
            root.AddChild(toggle);
            body = VersusUi.Column(1);
            body.MouseFilter = Control.MouseFilterEnum.Ignore;
            root.AddChild(body);

            rival = Row(body);
            Portrait(rival, match.Opponent, 32);
            var stats = VersusUi.Column(0);
            stats.MouseFilter = Control.MouseFilterEnum.Ignore;
            stats.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            rival.AddChild(stats);
            AddText(stats, match.Opponent?.ShortTitle.GetFormattedText() ?? "Opponent", 19, false);
            // Detach the authored paint nodes before entering the tree. A remote independent
            // run supplies HP snapshots, so no NHealthBar or creature model should receive them.
            var scene = GD.Load<PackedScene>("res://scenes/combat/health_bar.tscn").Instantiate<Control>();
            bar = scene.GetNode<Control>("HpBarContainer");
            scene.RemoveChild(bar);
            scene.Free();
            bar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
            bar.CustomMinimumSize = new Vector2(0, 16);
            stats.AddChild(bar);
            IgnorePointer(bar);
            foreach (string path in new[] { "BlockOutline", "InfinityTex", "HpForegroundContainer/Mask/HpMiddleground" })
                bar.GetNode<Control>(path).Hide();
            fill = bar.GetNode<Control>("HpForegroundContainer/Mask/HpForeground");
            hp = bar.GetNode<Label>("HpLabel");
            hp.AddThemeFontSizeOverride("font_size", 17);
            hp.AddThemeConstantOverride("outline_size", 7);
            hp.AddThemeConstantOverride("shadow_offset_x", 2);
            hp.AddThemeConstantOverride("shadow_offset_y", 1);
            location = AddText(body, "", 18, false);
            counters = Row(body);
            Portrait(counters, match.LocalCharacter, 22);
            localLives = AddText(counters, "", 18, false);
            Portrait(counters, match.Opponent, 22);
            opponentLives = AddText(counters, "", 18, false);
            status = AddText(body, "", 18, false);

            var panel = VersusUi.InfoPanel(12);
            details = panel;
            root.AddChild(panel);
            var extra = VersusUi.Column(3);
            extra.MouseFilter = Control.MouseFilterEnum.Ignore;
            panel.AddChild(extra);
            detailsText = AddText(extra, "", 18, false);
            detailsText.HorizontalAlignment = HorizontalAlignment.Left;
            if (match.Seed is string seed)
            {
                var copy = new Button { Text = "Copy seed", Flat = true, CustomMinimumSize = new Vector2(0, 42) };
                Style(copy, 18, true);
                extra.AddChild(copy);
                copy.Pressed += () => { DisplayServer.ClipboardSet(seed); copy.Text = "Seed copied"; };
            }
            if (match.Lan && MatchDetails.Copyable(match.HostAddress) is string address)
            {
                var copy = new Button { Text = "Copy address", Flat = true, CustomMinimumSize = new Vector2(0, 42) };
                Style(copy, 18, true);
                extra.AddChild(copy);
                copy.Pressed += () => { DisplayServer.ClipboardSet(address); copy.Text = "Address copied"; };
            }
            details.Hide();
            toggle.Toggled += expanded =>
            {
                details.Visible = expanded;
                toggle.TooltipText = expanded ? "Hide match details" : "Match details";
                toggle.Icon = GD.Load<Texture2D>(expanded ? "res://images/atlases/ui_atlas.sprites/settings_tiny_left_arrow.tres" : RightArrow);
            };
        }

        private static void IgnorePointer(Control node)
        {
            node.MouseFilter = Control.MouseFilterEnum.Ignore;
            foreach (var child in node.GetChildren().OfType<Control>()) IgnorePointer(child);
        }

        private static HBoxContainer Row(Control parent)
        {
            var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End, MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 4);
            parent.AddChild(row);
            return row;
        }

        private static void Portrait(Control row, CharacterModel model, int size)
        {
            if (model == null) return;
            var icon = new TextureRect { Texture = model.IconTexture, CustomMinimumSize = new Vector2(size, size),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddChild(icon);
        }

        private static void Style(Control text, int size, bool gold)
        {
            text.AddThemeFontOverride("font", GD.Load<Font>(NameFont));
            text.AddThemeFontSizeOverride("font_size", size);
            text.AddThemeColorOverride("font_color", gold ? new Color(.937255f,.784314f,.317647f) : VersusUi.Cream);
            text.AddThemeColorOverride("font_outline_color", new Color(.20f,.188f,.149f));
            text.AddThemeConstantOverride("outline_size", 6);
        }

        private static Label AddText(Control parent, string text, int size, bool gold)
        {
            var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                HorizontalAlignment = HorizontalAlignment.Right, MouseFilter = Control.MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            Style(label, size, gold);
            parent.AddChild(label);
            return label;
        }

        internal void Collapse() => toggle.ButtonPressed = false;
        internal void Hide() => root.Hide();

        internal void Display(HudState state)
        {
            if (previous == state) return;
            previous = state;
            toggle.Text = state.Heading;
            rival.Visible = state.MaxHp > 0;
            if (rival.Visible)
            {
                hp.Text = $"{state.Hp}/{state.MaxHp}";
                fill.AnchorRight = Mathf.Clamp((float)state.Hp / state.MaxHp, 0, 1);
                fill.Visible = state.Hp > 0;
            }
            location.Text = state.Location ?? "";
            location.Visible = state.Location != null;
            counters.Visible = state.LocalLives.HasValue;
            if (counters.Visible)
            {
                localLives.Text = $"You {state.LocalLives}/{match.Rules.StartingLives}";
                opponentLives.Text = $"Rival {state.OpponentLives}/{match.Rules.StartingLives}";
            }
            status.Text = state.Status ?? "";
            status.Visible = !string.IsNullOrEmpty(state.Status);
            status.AddThemeColorOverride("font_color", state.Status switch {
                string text when text.StartsWith("Your turn", StringComparison.Ordinal) => new Color(.66f,.95f,.70f),
                string text when text.StartsWith("Opponent’s turn", StringComparison.Ordinal) => new Color(1,.80f,.51f),
                _ => VersusUi.Cream
            });
            detailsText.Text = match.Describe(state.Connection);
        }
    }
}
