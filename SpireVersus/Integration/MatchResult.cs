using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    internal enum MatchOutcome { Victory, Defeat, Draw, Interrupted }

    internal sealed record ResultPlayer(string Name, string FirstStat, string SecondStat = null)
    {
        internal static ResultPlayer Duel(string name, int roundsWon, int lives, int startingLives) =>
            new(name, $"Rounds won  {roundsWon}", $"Lives  {lives}/{startingLives}");

        internal static ResultPlayer Race(string name, RunStatus status, int act, int floor, bool hasProgress) =>
            hasProgress ? new(name, HudState.Activity(status), $"Act {act + 1} · Floor {floor}") : new(name, "Progress unavailable");
    }

    internal sealed record MatchResult(MatchOutcome Outcome, string Mode, ResultPlayer Local,
        ResultPlayer Opponent, TimeSpan Elapsed, string Note = null)
    {
        internal string Title => Outcome == MatchOutcome.Interrupted ? "Match Interrupted" : Outcome.ToString();
        internal bool LocalWon => Outcome == MatchOutcome.Victory;
        internal bool OpponentWon => Outcome == MatchOutcome.Defeat;

        internal NGenericPopup CreatePopup(Action leave, MatchRematch rematch = null)
        {
            var popup = NGenericPopup.Create();
            popup.Ready += () =>
            {
                var panel = popup.GetNode<NVerticalPopup>("VerticalPopup");
                panel.SetText(Title, "");
                panel.GetNode<Control>("Description").Hide();
                if (rematch == null) panel.HideNoButton();
                else
                {
                    panel.NoButton.DisconnectHotkeys();
                    panel.NoButton.SetText(rematch.Caption);
                    panel.NoButton.Released += _ => rematch.Vote();
                }

                var content = VersusUi.Column(12);
                panel.AddChild(content);
                content.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
                content.OffsetLeft = 42;
                content.OffsetRight = -42;
                content.OffsetTop = 130;
                AddText(content, Mode, 24);
                var columns = new HBoxContainer();
                columns.AddThemeConstantOverride("separation", 16);
                content.AddChild(columns);
                AddPlayer(columns, Local, "Local player", LocalWon);
                AddPlayer(columns, Opponent, "Opponent", OpponentWon);
                var minutes = (int)Elapsed.TotalMinutes;
                AddText(content, $"Match time  {minutes}:{Elapsed.Seconds:00}", 20);
                if (!string.IsNullOrWhiteSpace(Note)) AddText(content, Note, 19);

                var button = panel.YesButton;
                if (rematch == null)
                {
                    button.AnchorLeft = button.AnchorRight = .5f;
                    button.OffsetLeft = -130;
                    button.OffsetRight = 130;
                }
                button.SetText("Return to Main Menu");
                button.IsYes = true;
                button.Released += sender => leave();
                Callable.From(() =>
                {
                    if (GodotObject.IsInstanceValid(button) && button.IsInsideTree()) button.GrabFocus();
                }).CallDeferred();
            };
            return popup;
        }

        private static void AddPlayer(Control parent, ResultPlayer player, string role, bool won)
        {
            var column = VersusUi.Column(4);
            column.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            parent.AddChild(column);
            AddText(column, player.Name, 23, won);
            AddText(column, role, 17);
            AddText(column, player.FirstStat, 21);
            if (player.SecondStat != null) AddText(column, player.SecondStat, 20);
        }

        private static void AddText(Control parent, string text, int size, bool highlight = false)
        {
            var label = VersusUi.Text(text, size, highlight);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            parent.AddChild(label);
        }
    }
}
