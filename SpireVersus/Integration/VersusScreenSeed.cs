using Godot;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;

namespace SpireVersus.Integration
{
    internal sealed partial class VersusScreen
    {
        private Control seedSection;
        private NMegaLineEdit seedInput;
        private CheckBox reuseSeed;
        private Label seedError;
        private bool validSeed = true;

        private void BuildSeed(Control parent)
        {
            seedSection = VersusUi.Column(4);
            parent.AddChild(seedSection);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            seedSection.AddChild(row);
            var name = VersusUi.Text("Shared seed", 24, true);
            name.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            name.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(name);
            seedInput = new NMegaLineEdit
            {
                PlaceholderText = "Random",
                TooltipText = "Enter a seed for both players. Leave it blank for a random seed.",
                CustomMinimumSize = new Vector2(0, 42),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            seedInput.AddThemeFontOverride("font", GD.Load<Font>("res://themes/kreon_regular_shared.tres"));
            seedInput.AddThemeFontSizeOverride("font_size", 24);
            row.AddChild(seedInput);
            seedInput.TextChanged += _ => EditSeed();
            seedInput.TextSubmitted += _ => CommitSeed();
            seedInput.FocusExited += CommitSeed;
            seedError = VersusUi.Text($"Enter a seed up to {VersusSeed.MaxLength} characters without control characters.", 19);
            seedError.Hide();
            seedSection.AddChild(seedError);
            reuseSeed = VersusSettingControls.Toggle(Row(seedSection), "Reuse seed for rematches", enabled =>
            {
                options.ReuseSeedOnRematch = enabled;
                SettingsChanged();
            });
            reuseSeed.TooltipText = "Use this match's actual seed in the next run. The default is a fresh random seed.";
        }

        private void EditSeed()
        {
            validSeed = VersusSeed.TryNormalize(seedInput.Text, out var seed);
            seedError.Visible = !validSeed;
            if (validSeed) options.CustomSeed = seed;
            RefreshHostingActions();
        }

        private void CommitSeed()
        {
            if (!validSeed || !seedSection.IsVisibleInTree()) return;
            seedInput.Text = options.CustomSeed ?? "";
            SettingsChanged();
        }

        private void RefreshSeed()
        {
            seedSection.Visible = !options.Mode.Progressive;
            seedInput.Text = options.CustomSeed ?? "";
            validSeed = true;
            seedError.Hide();
            reuseSeed.SetPressedNoSignal(options.ReuseSeedOnRematch);
        }
    }
}
