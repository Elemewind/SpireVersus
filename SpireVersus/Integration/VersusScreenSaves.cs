#if STS2_115
using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    internal sealed partial class VersusScreen
    {
        private Control savePanel;
        private OptionButton slots;
        private Button restore, remove;
        private Guid? confirm;
        private readonly List<Guid> slotIds = new();

        private void BuildSavePicker(Control body)
        {
            VersusSettingControls.Secondary(Row(body), "Load a Match from Save", () =>
            {
                if (savePanel.Visible) savePanel.Hide();
                else TryStorage(() => { ReadSlots(); savePanel.Show(); });
            });
            savePanel = VersusUi.Column(6);
            body.AddChild(savePanel);
            slots = new OptionButton { ClipText = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            savePanel.AddChild(slots);
            slots.ItemSelected += _ => { confirm = null; remove.Text = "Delete"; };
            var actions = Row(savePanel);
            restore = VersusSettingControls.Secondary(actions, "Host saved match", () => TryStorage(() =>
            {
                if (busy || slots.Selected < 0) return;
                var id = slotIds[slots.Selected];
                var entry = MatchRecovery.Open().Latest(id);
                if (entry == null || entry.Identity.GameBuild != MatchRecovery.Build ||
                    entry.Identity.Protocol != ProgressMessage.CurrentProtocol || entry.Seat != entry.Identity.Host)
                    throw new InvalidDataException("Only the original host can load a compatible match.");
                var saved = new VersusLobbyOptions();
                MatchRecovery.Setup(entry).Settings.Apply(saved);
                if (saved.Transport == VersusTransport.Lan && !OperatingSystem.IsWindows())
                    throw new InvalidDataException("LAN hosting requires Windows.");
                _ = Create(false, saved.ForHost() with { RestoreSlot = id });
            }));
            remove = VersusSettingControls.Secondary(actions, "Delete", () => TryStorage(() =>
            {
                if (slots.Selected < 0 || busy) return;
                var id = slotIds[slots.Selected];
                if (confirm != id) { confirm = id; remove.Text = "Confirm delete"; return; }
                MatchRecovery.Open().Delete(id);
                ReadSlots();
            }));
            savePanel.Hide();
        }

        private void ReadSlots()
        {
            confirm = null;
            remove.Text = "Delete";
            slots.Clear(); slotIds.Clear();
            var journal = MatchRecovery.Open();
            foreach (var id in journal.Slots())
            {
                try
                {
                    var entry = journal.Latest(id);
                    if (entry == null || entry.Seal().Complete) continue;
                    var data = MatchRecovery.Setup(entry);
                    string role = entry.Seat == entry.Identity.Host ? "Host" : "Guest";
                    slots.AddItem($"{role} · {entry.Progress.Mode} · {data.HostCharacter} / {data.GuestCharacter} · {entry.Progress.Seed} · #{entry.Generation} · {id.ToString("N")[..6]}");
                    slotIds.Add(id);
                }
                catch (Exception e) { GD.PushWarning($"[Spire Versus] Unreadable slot {id}: {e.Message}"); }
            }
            restore.Disabled = remove.Disabled = slots.Disabled = slotIds.Count == 0;
            if (slotIds.Count == 0) slots.Text = "No unfinished matches";
            else slots.Select(0);
        }
    }
}
#endif
