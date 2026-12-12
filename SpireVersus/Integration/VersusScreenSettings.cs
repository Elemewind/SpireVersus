using System;
using System.IO;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace SpireVersus.Integration
{
    internal sealed partial class VersusScreen
    {
        private MatchSettingsStore store;
        private Control checkpointGroup, presetPanel, modifierPanel;
        private Label checkpointHint, storageStatus;
        private NPopupYesNoButton lives, potions, energy, timer, modifiers, presets;
        private readonly NPopupYesNoButton[] acts = new NPopupYesNoButton[3];
        private OptionButton presetList;
        private LineEdit presetName;
        private NPopupYesNoButton loadPreset, renamePreset, deletePreset;

        private void BuildRuleControls(Control parent)
        {
            lives = VersusUi.Action(Row(parent), "", () =>
            {
                options.Rules = options.Rules with { StartingLives = (byte)(options.Rules.StartingLives % 10 + 1) };
                SettingsChanged();
            });
            checkpointGroup = VersusUi.Column(4);
            parent.AddChild(checkpointGroup);
            checkpointGroup.AddChild(VersusUi.Text("Duel after", 22, true));
            var row = Row(checkpointGroup);
            for (int i = 0; i < acts.Length; i++)
            {
                int bit = 1 << i;
                acts[i] = VersusUi.Action(row, "", () =>
                {
                    byte mask = (byte)(options.Rules.CheckpointMask ^ bit);
                    if (mask == 0) return;
                    options.Rules = options.Rules with { CheckpointMask = mask };
                    SettingsChanged();
                });
            }
            checkpointHint = VersusUi.Text("", 20);
            checkpointGroup.AddChild(checkpointHint);
            modifiers = VersusUi.Action(Row(parent), "PvP modifiers", () =>
            {
                modifierPanel.Visible = !modifierPanel.Visible;
                RefreshRuleControls();
            });
            modifierPanel = Row(parent);
            modifierPanel.Hide();
            potions = VersusUi.Action(modifierPanel, "", () =>
            {
                options.Rules = options.Rules with { NoPotions = !options.Rules.NoPotions };
                SettingsChanged();
            });
            timer = VersusUi.Action(modifierPanel, "", () =>
            {
                options.Rules = options.Rules with { TurnSeconds = (byte)((options.Rules.TurnSeconds + 30) % 150) };
                SettingsChanged();
            });
            energy = VersusUi.Action(modifierPanel, "", () =>
            {
                options.Rules = options.Rules with { ExtraEnergy = (byte)((options.Rules.ExtraEnergy + 1) % 4) };
                SettingsChanged();
            });
        }

        private void RefreshRuleControls()
        {
            var rules = options.Rules;
            lives.SetText($"Lives per player · {rules.StartingLives}");
            checkpointGroup.Visible = options.Mode.Checkpoints;
            int last = 0;
            for (int i = 0; i < acts.Length; i++)
            {
                int bit = 1 << i;
                bool selected = (rules.CheckpointMask & bit) != 0;
                if (selected) last = i + 1;
                acts[i].SetText($"Act {i + 1}{(selected ? " ✓" : "")}");
                acts[i].SetEnabled(rules.CheckpointMask != bit);
            }
            checkpointHint.Text = $"After Act {last}, duel until one player runs out of lives. Keep at least one checkpoint selected.";
            modifiers.SetText(modifierPanel.Visible ? "Close modifiers" : "PvP modifiers");
            timer.SetText(rules.TurnSeconds == 0 ? "Turn timer · Off" : $"Turn timer · {rules.TurnSeconds}s");
            potions.SetText(rules.NoPotions ? "No potions ✓" : "No potions · Off");
            energy.SetText(rules.ExtraEnergy == 0 ? "Extra energy · Off" : $"Extra energy +{rules.ExtraEnergy}");
        }

        private void BuildPresetControls(Control parent)
        {
            store = new MatchSettingsStore(ProjectSettings.GlobalizePath("user://SpireVersus/match-settings.json"));
            var row = Row(parent);
            presets = VersusUi.Action(row, "Presets", () =>
            {
                presetPanel.Visible = !presetPanel.Visible;
                presets.SetText(presetPanel.Visible ? "Close presets" : "Presets");
                if (presetPanel.Visible) TryStorage(() => ListPresets());
            });
            VersusUi.Action(row, "Reset to defaults", () =>
            {
                new SavedSettings(options.Mode.Art.ToString()).Apply(options);
                SettingsChanged();
            });
            presetPanel = VersusUi.Column(6);
            parent.AddChild(presetPanel);
            presetPanel.Hide();
            var font = GD.Load<Font>("res://themes/kreon_regular_shared.tres");
            presetList = new OptionButton { CustomMinimumSize = new Vector2(0, 46), ClipText = true };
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
            VersusUi.Action(actions, "Save / overwrite", () => TryStorage(() =>
            {
                string name = presetName.Text.Trim();
                store.Save(name, options);
                ListPresets(name);
                storageStatus.Text = "Preset saved.";
            }));
            loadPreset = VersusUi.Action(actions, "Load", () => TryStorage(() =>
            {
                store.Load(SelectedName, options);
                NormalizeTransport();
                RefreshMode();
                store.Remember(options);
                storageStatus.Text = "Preset loaded.";
            }));
            renamePreset = VersusUi.Action(actions, "Rename", () => TryStorage(() =>
            {
                string name = presetName.Text.Trim();
                store.Rename(SelectedName, name);
                ListPresets(name);
                storageStatus.Text = "Preset renamed.";
            }));
            deletePreset = VersusUi.Action(actions, "Delete", () => TryStorage(() =>
            {
                store.Delete(SelectedName);
                ListPresets();
                storageStatus.Text = "Preset deleted.";
            }));
            storageStatus = VersusUi.Text("", 20);
            parent.AddChild(storageStatus);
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
            foreach (var action in new[] { loadPreset, renamePreset, deletePreset }) action.SetEnabled(any);
            if (any) presetList.Select(index);
            presetName.Text = any ? names[index] : "";
        }

        private void TryStorage(Action action)
        {
            try { action(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or JsonException or InvalidDataException)
            {
                storageStatus.Text = e is ArgumentException or InvalidDataException ? e.Message :
                    "Settings file unavailable. You can still configure and host this match.";
                GD.PushWarning($"[Spire Versus] Match settings: {e.Message}");
            }
        }

        private void NormalizeTransport()
        {
            if (!OperatingSystem.IsWindows()) options.Transport = VersusTransport.Steam;
        }

        internal void OpenSettings(VersusMode mode)
        {
            storageStatus.Text = "";
            TryStorage(() => store.Restore(options, mode));
            NormalizeTransport();
            presetPanel.Hide();
            modifierPanel.Hide();
            presets.SetText("Presets");
            RefreshMode();
        }

        private void SettingsChanged()
        {
            storageStatus.Text = "";
            RefreshSettings();
            TryStorage(() => store.Remember(options));
        }
    }
}
