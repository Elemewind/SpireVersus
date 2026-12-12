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
                var bodySlot = panel.GetNode<Control>("Description");
                bodySlot.Hide();
                if (rematch == null) panel.HideNoButton();
                else
                {
                    panel.NoButton.DisconnectHotkeys();
                    panel.NoButton.SetText(rematch.Caption);
                    panel.NoButton.Released += _ => rematch.Vote();
                }

                // Use the native description bounds, above the two authored popup actions.
                var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
                panel.AddChild(scroll);
                scroll.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                scroll.OffsetLeft = bodySlot.OffsetLeft;
                scroll.OffsetRight = bodySlot.OffsetRight;
                scroll.OffsetTop = bodySlot.OffsetTop + 14;
                scroll.OffsetBottom = bodySlot.OffsetBottom - 8;
                var content = VersusUi.Column(12);
                content.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                content.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
                content.Alignment = BoxContainer.AlignmentMode.Center;
                scroll.AddChild(content);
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
                if (rematch != null)
                {
                    panel.NoButton.FocusNeighborRight = panel.NoButton.GetPathTo(button);
                    button.FocusNeighborLeft = button.GetPathTo(panel.NoButton);
                }
                Callable.From(() =>
                {
                    if (GodotObject.IsInstanceValid(button) && button.IsVisibleInTree() &&
                        button.GetFocusModeWithOverride() != Control.FocusModeEnum.None)
                        button.GrabFocus();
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
