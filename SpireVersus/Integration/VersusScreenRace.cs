using Godot;
using SpireVersus.Combat;

namespace SpireVersus.Integration
{
    internal sealed partial class VersusScreen
    {
        private Control racePanel, sprint, timed;
        private VersusStepper goal, act, minutes;
        private Label goalHint;
        private void BuildRaceRules(Control body)
        {
            racePanel = VersusUi.Column(5);
            body.AddChild(racePanel);
            goal = VersusSettingControls.Stepper(racePanel, "Objective", 0, 3, value => value switch
            {
                1 => "Act Sprint", 2 => "Survival", 3 => "Timed Progression", _ => "Classic"
            }, value =>
            {
                options.Rules = options.Rules with { Race = (RaceGoal)value switch
                {
                    RaceGoal.ActSprint => new RaceRules(RaceGoal.ActSprint, 1),
                    RaceGoal.TimedProgression => new RaceRules(RaceGoal.TimedProgression, 0, 900),
                    _ => new RaceRules((RaceGoal)value)
                }};
                SettingsChanged();
            });
            sprint = VersusUi.Column(4); timed = VersusUi.Column(4);
            racePanel.AddChild(sprint); racePanel.AddChild(timed);
            act = VersusSettingControls.Stepper(sprint, "Finish act", 1, 3, n => n.ToString(), n =>
            {
                options.Rules = options.Rules with { Race = new RaceRules(RaceGoal.ActSprint, (byte)n) };
                SettingsChanged();
            });
            minutes = VersusSettingControls.Stepper(timed, "Minutes", 1, 60, n => n.ToString(), n =>
            {
                options.Rules = options.Rules with { Race = new RaceRules(RaceGoal.TimedProgression, 0, (ushort)(60*n)) };
                SettingsChanged();
            });
            goalHint = VersusUi.Text("", 20);
            racePanel.AddChild(goalHint);
        }

        private void RefreshRaceRules()
        {
            racePanel.Visible = !options.Mode.HasDuel;
            var race = options.Rules.Race;
            goal.ShowValue((int)race.Goal);
            sprint.Visible = race.Goal == RaceGoal.ActSprint;
            timed.Visible = race.Goal == RaceGoal.TimedProgression;
            if (sprint.Visible) act.ShowValue(race.TargetAct);
            if (timed.Visible) minutes.ShowValue(race.TimeLimitSeconds / 60);
            goalHint.Text = race.Goal switch
            {
                RaceGoal.Survival => "Outlast your rival. Two finishers draw.",
                RaceGoal.ActSprint => "Finish the selected act first.",
                RaceGoal.TimedProgression => "Lead by completed acts, then floors. Equal progress draws.",
                _ => "Finish first or outlast your rival."
            };
        }
    }
}
