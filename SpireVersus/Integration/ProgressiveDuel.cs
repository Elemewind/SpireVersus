using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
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
        private HBoxContainer buttons;
        private TaskCompletionSource<int> pending;
        private bool closed;

        internal ProgressiveDuel(Player player, Control surface, Action<string> status)
        {
            this.player = player;
            this.surface = surface;
            this.status = status;
        }

        private async Task<int> Choose(string title, params string[] options)
        {
            status(title);
            buttons = new HBoxContainer();
            buttons.AddThemeConstantOverride("separation", 20);
            surface.AddChild(buttons);
            buttons.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
            buttons.GrowHorizontal = Control.GrowDirection.Both;
            var choice = pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                VersusUi.Action(buttons, options[i], () => choice.TrySetResult(index));
            }
            try { return await choice.Task; }
            finally
            {
                pending = null;
                if (GodotObject.IsInstanceValid(buttons)) buttons.QueueFree();
                buttons = null;
            }
        }

        private CardPoolModel Pool => player.Character.CardPool;

        private static CardCreationOptions RewardOptions(CardPoolModel pool, bool needTarget)
        {
            var options = CardCreationOptions.ForNonCombatWithUniformOdds(new[] { pool },
                card => !needTarget || card.TargetType == TargetType.AnyEnemy);
            return options.WithFlags(options.Flags | CardCreationFlags.NoCardPoolModifications |
                CardCreationFlags.NoCardModelModifications | CardCreationFlags.NoModifyHooks);
        }

        internal const int DraftOfferSize = 3;

        private async Task<CardModel> Grid(IReadOnlyList<CardModel> cards, bool upgrade)
        {
            var prompt = upgrade ? CardSelectorPrefs.UpgradeSelectionPrompt : new LocString("gameplay_ui", "CHOOSE_CARD_HEADER");
            var screen = NSimpleCardSelectScreen.Create(cards, new CardSelectorPrefs(prompt, 1) { Cancelable = false });
            NOverlayStack.Instance.Push(screen);
            var selected = await screen.CardsSelected();
            if (closed) throw new OperationCanceledException();
            return selected.Single();
        }

        private async Task<CardModel> Offer(int count, bool attackOnly = false)
        {
            var pool = Pool;
            var options = RewardOptions(pool, attackOnly);
            var cards = CardFactory.CreateForReward(player, count, options).Select(r => r.Card).ToArray();
            if (cards.Length != count || cards.Any(c => !pool.AllCards.Any(allowed => allowed.Id.Equals(c.Id))))
                throw new InvalidOperationException($"Expected {count} cards from {pool.Id} for {player.Character.Id}.");
            if (count == 1) return cards.Single();
            var selected = await NChooseACardSelectionScreen.ShowScreen(cards, false).CardsSelected();
            if (closed) throw new OperationCanceledException();
            return selected.Single();
        }

        private void Add(CardModel card)
        {
            if (card.Owner == null) card.Owner = player;
            player.Deck.AddInternal(card, player.Deck.Cards.Count, true);
        }

        internal async Task Prepare(DuelPreparation mode)
        {
            if (mode == DuelPreparation.ChooseInLobby)
                mode = (DuelPreparation)(1 + await Choose("Your character’s cards · Draft 1 of 3, build freely, or roll a deck", "Drafted", "Constructed", "Randomized"));
            if (closed) return;
            var starters = player.Deck.Cards.ToList();
            player.Deck.Clear(true);
            foreach (var relic in player.Relics.ToArray()) player.RemoveRelicInternal(relic, true);
            if (mode == DuelPreparation.Randomized)
            {
                foreach (var type in new[] { CardType.Attack, CardType.Skill })
                {
                    var basic = starters.FirstOrDefault(c => c.Type == type && c.Rarity == CardRarity.Basic && Pool.AllCards.Any(a => a.Id.Equals(c.Id)));
                    if (basic != null) Add(basic);
                }
            }
            while (player.Deck.Cards.Count < 8)
            {
                int index = player.Deck.Cards.Count;
                status($"Choose card {index + 1} of 8");
                bool needAttack = index == 7 && !player.Deck.Cards.Any(c => c.TargetType == TargetType.AnyEnemy);
                if (mode == DuelPreparation.Constructed)
                {
                    var choices = Pool.AllCards.DistinctBy(c => c.Id).Where(c => !needAttack || c.TargetType == TargetType.AnyEnemy)
                        .OrderBy(c => c.Pool.Id.Entry, StringComparer.Ordinal).ThenBy(c => c.Title)
                        .Select(c => c.ToMutable()).ToArray();
                    foreach (var card in choices) card.Owner = player;
                    var selected = await Grid(choices, false);
                    Add(((RunState)player.RunState).CreateCard(selected.CanonicalInstance, player));
                }
                else Add(await Offer(mode == DuelPreparation.Drafted ? DraftOfferSize : 1, needAttack));
            }
            int pick = mode == DuelPreparation.Randomized ? random.Next(2) : await Choose("Choose a relic", "Vajra", "Anchor");
            if (closed) return;
            RelicModel relicChoice = pick == 0 ? ModelDb.Relic<Vajra>() : ModelDb.Relic<Anchor>();
            player.AddRelicInternal(relicChoice.ToMutable(), 0, true);
        }

        internal async Task Reward()
        {
            var upgrades = player.Deck.Cards.Where(c => c.IsUpgradable).ToArray();
            if (upgrades.Length == 0 || await Choose("Round complete", "Add card", "Upgrade") == 0)
            {
                Add(await Offer(3));
                return;
            }
            var card = await Grid(upgrades, true);
            card.UpgradeInternal(true);
            card.FinalizeUpgradeInternal();
        }

        public void Dispose()
        {
            closed = true;
            pending?.TrySetCanceled();
        }
    }
}

