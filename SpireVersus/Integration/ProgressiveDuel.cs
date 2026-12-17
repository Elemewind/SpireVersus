using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SpireVersus.Combat;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;

namespace SpireVersus.Integration
{
    // The local, persistent build lives on the preparation run. Every duel takes a fresh copy.
    internal sealed class ProgressiveDuel : IDisposable
    {
        private readonly Player player;
        private readonly Control surface;
        private readonly Action<string> status;
        private readonly Random random = new();
        private readonly CancellationTokenSource lifetime = new();
        private Control choicePanel;
        private IOverlayScreen activeOverlay;
        private readonly DuelPreparation mode;
        private readonly ProgressiveRules rules;
        private bool closed;

        internal ProgressiveDuel(Player player, Control surface, Action<string> status, DuelPreparation mode, ProgressiveRules rules)
        {
            if (mode is not (DuelPreparation.Drafted or DuelPreparation.Constructed or DuelPreparation.Randomized))
                throw new ArgumentOutOfRangeException(nameof(mode), "Progressive Duel needs a negotiated preparation method.");
            if (!rules.IsValid) throw new ArgumentException("Invalid Progressive Duel rules.", nameof(rules));
            this.player = player;
            this.surface = surface;
            this.status = status;
            this.mode = mode;
            this.rules = rules;
        }

        private async Task<int> Choose(string title, string hint, params string[] options)
        {
            status(title);
            // A native styled prompt sized from the viewport, with wrapping touch targets.
            var panel = VersusUi.InfoPanel(18);
            choicePanel = panel;
            surface.AddChild(panel);
            panel.AnchorLeft = panel.AnchorRight = .5f;
            panel.AnchorTop = panel.AnchorBottom = .5f;
            panel.GrowVertical = Control.GrowDirection.Both;
            void FitPrompt()
            {
                float halfWidth = Mathf.Min(368, surface.Size.X * .44f);
                panel.OffsetLeft = -halfWidth;
                panel.OffsetRight = halfWidth;
            }
            FitPrompt();
            surface.Resized += FitPrompt;
            var column = VersusUi.Column(8);
            panel.AddChild(column);
            var heading = VersusUi.Text(title, 28, true);
            heading.HorizontalAlignment = HorizontalAlignment.Center;
            column.AddChild(heading);
            if (!string.IsNullOrEmpty(hint))
            {
                var detail = VersusUi.Text(hint, 22);
                detail.HorizontalAlignment = HorizontalAlignment.Center;
                column.AddChild(detail);
            }
            var buttons = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Center };
            buttons.AddThemeConstantOverride("h_separation", 16);
            buttons.AddThemeConstantOverride("v_separation", 8);
            column.AddChild(buttons);
            var choice = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var button = VersusUi.Action(buttons, options[i], () => choice.TrySetResult(index));
                button.FocusMode = Control.FocusModeEnum.All;
                if (i == 0) Callable.From(() =>
                {
                    if (!closed && choicePanel == panel && GodotObject.IsInstanceValid(button) &&
                        button.IsInsideTree() && button.IsVisibleInTree() &&
                        button.GetFocusModeWithOverride() != Control.FocusModeEnum.None)
                        button.GrabFocus();
                }).CallDeferred();
            }
            try { return await choice.Task.WaitAsync(lifetime.Token); }
            finally
            {
                if (GodotObject.IsInstanceValid(surface)) surface.Resized -= FitPrompt;
                if (GodotObject.IsInstanceValid(panel))
                {
                    panel.Hide();
                    panel.QueueFree();
                }
                choicePanel = null;
            }
        }

        private async Task<T> Selected<T>(IOverlayScreen screen, Task<IEnumerable<T>> selection)
        {
            activeOverlay = screen;
            try
            {
                var result = await selection.WaitAsync(lifetime.Token);
                lifetime.Token.ThrowIfCancellationRequested();
                return result.Single();
            }
            finally { activeOverlay = null; }
        }

        private CardPoolModel Pool => player.Character.CardPool;

        private static bool Eligible(CardModel card, bool needTarget) =>
            card.MultiplayerConstraint != CardMultiplayerConstraint.MultiplayerOnly &&
            (!needTarget || card.TargetType == TargetType.AnyEnemy);

        private static CardCreationOptions RewardOptions(CardPoolModel pool, bool needTarget)
        {
            var options = CardCreationOptions.ForNonCombatWithUniformOdds(new[] { pool },
                card => Eligible(card, needTarget));
            return options.WithFlags(options.Flags | CardCreationFlags.NoCardPoolModifications |
                CardCreationFlags.NoCardModelModifications | CardCreationFlags.NoModifyHooks);
        }

        internal const int DraftOfferSize = 3;

        private async Task<CardModel> Grid(IReadOnlyList<CardModel> cards, bool upgrade)
        {
            var prompt = upgrade ? CardSelectorPrefs.UpgradeSelectionPrompt : new LocString("gameplay_ui", "CHOOSE_CARD_HEADER");
            var prefs = new CardSelectorPrefs(prompt, 1) { Cancelable = false };
            if (upgrade)
            {
                var preview = NDeckUpgradeSelectScreen.ShowScreen(cards, prefs, player.RunState);
                return await Selected(preview, preview.CardsSelected());
            }
            var screen = NSimpleCardSelectScreen.Create(cards, prefs);
            NOverlayStack.Instance.Push(screen);
            return await Selected(screen, screen.CardsSelected());
        }

        private async Task<CardModel> Offer(int count, bool attackOnly = false)
        {
            var pool = Pool;
            var options = RewardOptions(pool, attackOnly);
            var cards = CardFactory.CreateForReward(player, count, options).Select(r => r.Card).ToArray();
            if (cards.Length != count || cards.Any(c => !Eligible(c, attackOnly) ||
                !pool.AllCards.Any(allowed => allowed.Id.Equals(c.Id))))
                throw new InvalidOperationException($"Expected {count} cards from {pool.Id} for {player.Character.Id}.");
            if (count == 1) return cards.Single();
            var screen = NChooseACardSelectionScreen.ShowScreen(cards, false);
            return await Selected(screen, screen.CardsSelected());
        }

        private void Add(CardModel card)
        {
            if (card.Owner == null) card.Owner = player;
            player.Deck.AddInternal(card, player.Deck.Cards.Count, true);
        }

        internal async Task Prepare()
        {
            if (closed) return;
            var starters = player.Deck.Cards.ToList();
            player.Deck.Clear(true);
            foreach (var relic in player.Relics.ToArray()) player.RemoveRelicInternal(relic, true);
            if (mode == DuelPreparation.Randomized)
            {
                foreach (var type in new[] { CardType.Attack, CardType.Skill })
                {
                    var basic = starters.FirstOrDefault(c => c.Type == type && c.Rarity == CardRarity.Basic &&
                        Eligible(c, false) && Pool.AllCards.Any(a => a.Id.Equals(c.Id)));
                    if (basic != null) Add(basic);
                }
            }
            while (player.Deck.Cards.Count < rules.StartingDeckSize)
            {
                int index = player.Deck.Cards.Count;
                status(mode == DuelPreparation.Randomized ? "Rolling your deck" : $"Pick card {index + 1} of {rules.StartingDeckSize}");
                bool needAttack = index == rules.StartingDeckSize - 1 &&
                    !player.Deck.Cards.Any(c => c.TargetType == TargetType.AnyEnemy);
                if (mode == DuelPreparation.Constructed)
                {
                    var choices = Pool.AllCards.DistinctBy(c => c.Id).Where(c => Eligible(c, needAttack))
                        .OrderBy(c => c.Pool.Id.Entry, StringComparer.Ordinal).ThenBy(c => c.Title)
                        .Select(c => c.ToMutable()).ToArray();
                    foreach (var card in choices) card.Owner = player;
                    var selected = await Grid(choices, false);
                    Add(((RunState)player.RunState).CreateCard(selected.CanonicalInstance, player));
                }
                else Add(await Offer(mode == DuelPreparation.Drafted ? DraftOfferSize : 1, needAttack));
            }
            var relics = new RelicModel[] { ModelDb.Relic<Vajra>().ToMutable(), ModelDb.Relic<Anchor>().ToMutable() };
            RelicModel chosen;
            if (mode == DuelPreparation.Randomized) chosen = relics[random.Next(relics.Length)];
            else
            {
                status("Choose a starting relic");
                var screen = NChooseARelicSelection.ShowScreen(relics);
                // The base scene offers Skip; this match requires one starting relic.
                void RequirePick()
                {
                    var skip = screen.GetNode<NButton>("SkipButton");
                    skip.Disable();
                    skip.Hide();
                }
                if (screen.IsNodeReady()) RequirePick(); else screen.Ready += RequirePick;
                chosen = await Selected(screen, screen.RelicsSelected());
            }
            if (!closed) player.AddRelicInternal(chosen, 0, true);
        }

        internal async Task Reward()
        {
            var upgrades = player.Deck.Cards.Where(c => c.IsUpgradable).ToArray();
            var reward = rules.AvailableReward(upgrades.Length > 0);
            if (reward == null) return;
            if (reward == ProgressiveReward.AddOnly || reward == ProgressiveReward.AddOrUpgrade &&
                await Choose("Round reward", "Choose one card to add or upgrade a card in your deck.", "Add card", "Upgrade") == 0)
            {
                status("Choose a reward card");
                Add(await Offer(3));
                return;
            }
            status("Choose an upgrade");
            var card = await Grid(upgrades, true);
            card.UpgradeInternal(true);
            card.FinalizeUpgradeInternal();
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            var screen = activeOverlay;
            lifetime.Cancel();
            if (GodotObject.IsInstanceValid(choicePanel)) choicePanel.Hide();
            if (screen is Control node && GodotObject.IsInstanceValid(node) && node.IsInsideTree() &&
                !node.IsQueuedForDeletion() && GodotObject.IsInstanceValid(NOverlayStack.Instance))
                NOverlayStack.Instance.Remove(screen);
            lifetime.Dispose();
        }
    }
}

