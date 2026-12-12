using System;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;

namespace SpireVersus.Integration
{
    internal sealed class MatchFeedback : IDisposable
    {
        private readonly CanvasLayer layer;
        private NCommonBanner banner;
        private NGenericPopup popup;
        private MatchResult terminal;
        private bool disposed, leaving;

        private readonly MatchRematch rematch;
        private string voteCaption;
        internal MatchFeedback(CanvasLayer layer, MatchRematch rematch = null)
        {
            this.layer = layer;
            this.rematch = rematch;
        }
        internal bool HasResult => terminal != null;

        internal void Notice(string text)
        {
            if (disposed || terminal != null || !GodotObject.IsInstanceValid(layer) || !layer.IsInsideTree()) return;
            if (GodotObject.IsInstanceValid(banner))
            {
                banner.Hide();
                banner.QueueFree();
            }
            var item = GD.Load<PackedScene>("res://scenes/ui/common_banner.tscn").Instantiate<NCommonBanner>();
            banner = item;
            layer.AddChild(item);
            item.ChangeText(text);
            item.AnimateIn();
            var tween = item.CreateTween();
            tween.TweenInterval(1.6);
            tween.TweenCallback(Callable.From(item.AnimateOut));
            tween.TweenInterval(.6);
            tween.TweenCallback(Callable.From(item.QueueFree));
        }

        internal void End(MatchResult result) => terminal ??= result;

        internal void Tick()
        {
            if (!disposed && !leaving && terminal != null && terminal.Outcome != MatchOutcome.Interrupted) rematch?.Tick();
            var modals = NModalContainer.Instance;
            if (GodotObject.IsInstanceValid(popup) && rematch != null && terminal?.Outcome != MatchOutcome.Interrupted &&
                voteCaption != rematch.Caption && popup.IsNodeReady())
            {
                voteCaption = rematch.Caption;
                var button = popup.GetNode<NVerticalPopup>("VerticalPopup").NoButton;
                button.SetText(voteCaption);
                button.SetEnabled(rematch.CanVote);
            }
            if (terminal == null || disposed || leaving || GodotObject.IsInstanceValid(popup) ||
                modals == null || modals.OpenModal != null) return;
            layer.Hide();
            popup = terminal.CreatePopup(() => { _ = Leave(); },
                terminal.Outcome != MatchOutcome.Interrupted && rematch?.Available == true ? rematch : null);
            modals.Add(popup);
        }

        private async Task Leave()
        {
            if (disposed || leaving) return;
            leaving = true;
            rematch?.Decline();
            try { await NGame.Instance.ReturnToMainMenuAfterRun(); }
            catch (Exception error)
            {
                GD.PushError($"[Spire Versus] Menu return failed: {error}");
                terminal = terminal with { Note = "Could not return to the menu. Please try again." };
                if (GodotObject.IsInstanceValid(popup)) NModalContainer.Instance?.ClearIfOpen(popup);
                popup = null;
                leaving = false;
            }
        }

        public void Dispose()
        {
            disposed = true;
            rematch?.Dispose();
            if (GodotObject.IsInstanceValid(popup)) NModalContainer.Instance?.ClearIfOpen(popup);
        }
    }
}
