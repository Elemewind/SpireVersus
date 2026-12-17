using System;
using System.IO;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using SpireVersus.Combat;

namespace SpireVersus.Integration
{
    internal sealed partial class VersusScreen
    {
        private MatchSettingsStore store;
        private Control checkpointGroup, progressiveGroup, presetPanel, modifierPanel;
        private Label checkpointHint, storageStatus;
        private VersusStepper lives, energy, timer, startingDeckSize, betweenRounds, firstPlayer, roundLimit;
        private CheckBox potions;
        private Button modifiers, presets;
        private readonly CheckBox[] acts = new CheckBox[3];
        private OptionButton presetList;
        private LineEdit presetName;
        private Button loadPreset, renamePreset, deletePreset;

        private void BuildRuleControls(Control parent)
        {
            lives = VersusSettingControls.Stepper(parent, "Lives per player", 1, 10, value => value.ToString(), value =>
            {
                options.Rules = options.Rules with { StartingLives = (byte)value };
                SettingsChanged();
            });
            checkpointGroup = VersusUi.Column(4);
            parent.AddChild(checkpointGroup);
            checkpointGroup.AddChild(VersusUi.Text("Duel after", 22));
            var row = Row(checkpointGroup);
            for (int i = 0; i < acts.Length; i++)
            {
                int bit = 1 << i;
                acts[i] = VersusSettingControls.Toggle(row, $"Act {i + 1}", selected =>
                {
                    byte old = options.Rules.CheckpointMask;
                    byte mask = (byte)(selected ? old | bit : old & ~bit);
                    if (mask == 0) { RefreshRuleControls(); return; }
                    options.Rules = options.Rules with { CheckpointMask = mask };
                    SettingsChanged();
                });
            }
            checkpointHint = VersusUi.Text("", 20);
            checkpointGroup.AddChild(checkpointHint);
            firstPlayer = VersusSettingControls.Stepper(checkpointGroup, "First player", 0, 1,
                value => value == 0 ? "Alternating" : "Randomized", value =>
                {
                    options.Rules = options.Rules with {
                        Arena = options.Rules.Arena with { StartingPlayer = (DuelStartingPlayer)value }
                    };
                    SettingsChanged();
                });
            roundLimit = VersusSettingControls.Stepper(checkpointGroup, "Duel round limit", 0, 50,
                value => value == 0 ? "Off" : value.ToString(), value =>
                {
                    options.Rules = options.Rules with {
                        Arena = options.Rules.Arena with { RoundLimit = (byte)value }
                    };
                    SettingsChanged();
                });
            progressiveGroup = VersusUi.Column(4);
            parent.AddChild(progressiveGroup);
            startingDeckSize = VersusSettingControls.Stepper(progressiveGroup, "Starting deck size",
                ProgressiveRules.MinimumDeckSize, ProgressiveRules.MaximumDeckSize, value => value.ToString(), value =>
                {
                    options.Rules = options.Rules with
                    {
                        Progressive = options.Rules.Progressive with { StartingDeckSize = (byte)value }
                    };
                    SettingsChanged();
                });
            betweenRounds = VersusSettingControls.Stepper(progressiveGroup, "Between rounds",
                (int)ProgressiveReward.AddOrUpgrade, (int)ProgressiveReward.UpgradeOnly,
                value => RewardLabel((ProgressiveReward)value), value =>
                {
                    options.Rules = options.Rules with
                    {
                        Progressive = options.Rules.Progressive with { Reward = (ProgressiveReward)value }
                    };
                    SettingsChanged();
                });
            modifiers = VersusSettingControls.Secondary(Row(parent), "Modifiers", () =>
            {
                modifierPanel.Visible = !modifierPanel.Visible;
                RefreshRuleControls();
            });
            modifierPanel = VersusUi.Column(4);
            parent.AddChild(modifierPanel);
            modifierPanel.Hide();
            potions = VersusSettingControls.Toggle(Row(modifierPanel), "No potions", selected =>
            {
                options.Rules = options.Rules with { NoPotions = selected };
                SettingsChanged();
            });
            potions.TooltipText = "Prevent potion use in PvP duels.";
            timer = VersusSettingControls.Stepper(modifierPanel, "Turn timer", 0, 4,
                value => value == 0 ? "Off" : $"{value * 30}s", value =>
            {
                options.Rules = options.Rules with { TurnSeconds = (byte)(value * 30) };
                SettingsChanged();
            });
            energy = VersusSettingControls.Stepper(modifierPanel, "Extra energy", 0, 3,
                value => value == 0 ? "Off" : $"+{value}", value =>
            {
                options.Rules = options.Rules with { ExtraEnergy = (byte)value };
                SettingsChanged();
            });
        }

        private void RefreshRuleControls()
        {
            var rules = options.Rules;
            lives.ShowValue(rules.StartingLives);
            progressiveGroup.Visible = options.Mode.Progressive;
            startingDeckSize.ShowValue(rules.Progressive.StartingDeckSize);
            betweenRounds.ShowValue((int)rules.Progressive.Reward);
            firstPlayer.ShowValue((int)rules.Arena.StartingPlayer);
            roundLimit.ShowValue(rules.Arena.RoundLimit);
            checkpointGroup.Visible = options.Mode.Checkpoints;
            int last = 0;
            for (int i = 0; i < acts.Length; i++)
            {
                int bit = 1 << i;
                bool selected = (rules.CheckpointMask & bit) != 0;
                if (selected) last = i + 1;
                acts[i].SetPressedNoSignal(selected);
                acts[i].Disabled = rules.CheckpointMask == bit;
                acts[i].TooltipText = acts[i].Disabled ? "Keep at least one act selected." : "";
            }
            checkpointHint.Text = $"After Act {last}, duel until one player runs out of lives.";
            int count = (rules.NoPotions ? 1 : 0) + (rules.TurnSeconds > 0 ? 1 : 0) + (rules.ExtraEnergy > 0 ? 1 : 0);
            modifiers.Text = $"{(modifierPanel.Visible ? "Hide modifiers" : "Modifiers")} · {count} enabled";
            timer.ShowValue(rules.TurnSeconds / 30);
            potions.SetPressedNoSignal(rules.NoPotions);
            energy.ShowValue(rules.ExtraEnergy);
        }

        internal static string RewardLabel(ProgressiveReward reward) => reward switch
        {
            ProgressiveReward.AddOnly => "Add card",
            ProgressiveReward.UpgradeOnly => "Upgrade card",
            _ => "Add or upgrade"
        };

        private void BuildPresetControls(Control footer, Control body)
        {
#if STS2_115
            store = MatchSettingsStore.ForMod();
#else
            store = new MatchSettingsStore(ProjectSettings.GlobalizePath("user://SpireVersus/match-settings.json"));
#endif
            presets = VersusSettingControls.Secondary(footer, "Presets", () =>
            {
                presetPanel.Visible = !presetPanel.Visible;
                presets.Text = presetPanel.Visible ? "Close presets" : "Presets";
                SetStorageStatus("");
                if (!presetPanel.Visible) return;
                TryStorage(() => ListPresets());
                Callable.From(() =>
                {
                    if (!GodotObject.IsInstanceValid(presetPanel) || !presetPanel.IsVisibleInTree()) return;
                    Control first = presetList.Disabled ? presetName : presetList;
                    scroll.EnsureControlVisible(first);
                    if (NControllerManager.Instance?.ShouldShowInputGlyphs == true) first.GrabFocus();
                }).CallDeferred();
            });
            VersusSettingControls.Secondary(footer, "Reset to defaults", () =>
            {
                new SavedSettings(options.Mode.Art.ToString()).Apply(options);
                RefreshSeed();
                SettingsChanged();
            });
            presetPanel = VersusUi.Column(6);
            body.AddChild(presetPanel);
            presetPanel.Hide();
            presetPanel.AddChild(VersusUi.Text("Match presets", 24, true));
            var font = GD.Load<Font>("res://themes/kreon_regular_shared.tres");
            presetList = new OptionButton
            {
                CustomMinimumSize = new Vector2(0, 46), ClipText = true,
                Text = "No saved presets", Disabled = true
            };
            presetList.AddThemeFontOverride("font", font);
            presetList.AddThemeFontSizeOverride("font_size", 23);
            presetList.GetPopup().AddThemeFontOverride("font", font);
            presetList.GetPopup().AddThemeFontSizeOverride("font_size", 23);
            presetPanel.AddChild(presetList);
            presetList.ItemSelected += _ => presetName.Text = SelectedName;
            presetName = new LineEdit { PlaceholderText = "Preset name", MaxLength = 40,
                SelectAllOnFocus = true, CustomMinimumSize = new Vector2(0, 50) };
            presetName.AddThemeFontOverride("font", font);
            presetName.AddThemeFontSizeOverride("font_size", 23);
            presetPanel.AddChild(presetName);
            var actions = Row(presetPanel);
            VersusSettingControls.Secondary(actions, "Save / overwrite", () => TryStorage(() =>
            {
                if (!validSeed) throw new InvalidDataException("Correct the shared seed before saving this preset.");
                string name = presetName.Text.Trim();
                store.Save(name, options);
                ListPresets(name);
                SetStorageStatus("Preset saved.");
            }));
            loadPreset = VersusSettingControls.Secondary(actions, "Load", () => TryStorage(() =>
            {
                store.Load(SelectedName, options);
                presetPanel.Hide();
                presets.Text = "Presets";
                RefreshMode();
                if (presets.IsVisibleInTree()) presets.GrabFocus();
                store.Remember(options);
                SetStorageStatus("Preset loaded.");
            }));
            renamePreset = VersusSettingControls.Secondary(actions, "Rename", () => TryStorage(() =>
            {
                string name = presetName.Text.Trim();
                store.Rename(SelectedName, name);
                ListPresets(name);
                SetStorageStatus("Preset renamed.");
            }));
            deletePreset = VersusSettingControls.Secondary(actions, "Delete", () => TryStorage(() =>
            {
                store.Delete(SelectedName);
                ListPresets();
                SetStorageStatus("Preset deleted.");
            }));
            storageStatus = VersusUi.Text("", 20);
            body.AddChild(storageStatus);
            SetStorageStatus("");
            foreach (var action in new[] { loadPreset, renamePreset, deletePreset }) action.Disabled = true;
        }

        private string SelectedName => presetList.Selected >= 0 ? presetList.GetItemText(presetList.Selected) : "";

        private void ListPresets(string selected = null)
        {
            string[] names = store.Names();
            presetList.Clear();
            int index = 0;
            for (int i = 0; i < names.Length; i++)
            {
                presetList.AddItem(names[i]);
                if (names[i] == selected) index = i;
            }
            bool any = names.Length > 0;
            presetList.Disabled = !any;
            foreach (var action in new[] { loadPreset, renamePreset, deletePreset }) action.Disabled = !any;
            if (any) presetList.Select(index);
            else presetList.Text = "No saved presets";
            presetName.Text = any ? names[index] : "";
        }

        private void TryStorage(Action action)
        {
            try { action(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or JsonException or InvalidDataException)
            {
                SetStorageStatus(e is ArgumentException or InvalidDataException ? e.Message :
                    "Settings file unavailable. You can still configure and host this match.");
                GD.PushWarning($"[Spire Versus] Match settings: {e.Message}");
            }
        }

        private void SetStorageStatus(string message)
        {
            storageStatus.Text = message;
            storageStatus.Visible = message.Length > 0;
        }

        internal void OpenSettings(VersusMode mode)
        {
            SetStorageStatus("");
            TryStorage(() => store.Restore(options, mode));
            presetPanel.Hide();
            modifierPanel.Hide();
            presets.Text = "Presets";
            RefreshMode();
        }

        private void SettingsChanged()
        {
            SetStorageStatus("");
            RefreshSettings();
            TryStorage(() => store.Remember(options));
        }
    }
}
