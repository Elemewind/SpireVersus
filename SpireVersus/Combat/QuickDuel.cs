using System;
using System.Collections.Generic;

namespace SpireVersus.Combat
{
    public enum DuelCard : byte { Empty, Strike, Defend, TwinStrike, Venerate, CloakOfStars }
    public enum DuelMove : byte { Join, Play, EndTurn, Leave, Potion }

    // Host-owned private deck for a predefined Quick Duel loadout.
    internal sealed class DuelDeck
    {
        private readonly List<DuelCard> draw = new List<DuelCard>();
        private readonly List<DuelCard> discard = new List<DuelCard>();
        private readonly Random random;
        public readonly DuelCard[] Hand = new DuelCard[5];

        public DuelDeck(Random random, IDuelEffects effects, int seat)
        {
            this.random = random;
            for (int i = 0; i < 5; i++) { discard.Add(DuelCard.Strike); discard.Add(DuelCard.Defend); }
            if (effects != null)
            {
                discard[0] = DuelCard.TwinStrike;
                if (effects.IsRegent(seat)) { discard[2] = DuelCard.Venerate; discard[3] = DuelCard.CloakOfStars; }
            }
        }

        public void DrawHand()
        {
            for (int i = 0; i < Hand.Length; i++)
            {
                if (draw.Count == 0)
                {
                    draw.AddRange(discard);
                    discard.Clear();
                    for (int j = draw.Count - 1; j > 0; j--)
                    {
                        int k = random.Next(j + 1);
                        (draw[j], draw[k]) = (draw[k], draw[j]);
                    }
                }
                int last = draw.Count - 1;
                Hand[i] = draw[last];
                draw.RemoveAt(last);
            }
        }

        public void Discard(int slot)
        {
            if (Hand[slot] != DuelCard.Empty) discard.Add(Hand[slot]);
            Hand[slot] = DuelCard.Empty;
        }
    }

    public interface IDuelCreatures
    {
        int Block(int seat);
        void BeginTurn(int seat);
        void GainBlock(int seat, int amount);
        int ResolveHit(int seat, IncomingHit hit);
    }

    public interface IDuelEffects : IDuelCreatures
    {
        bool IsRegent(int actor);
        bool HasPotion(int actor);
        int Stars(int actor);
        int Strength(int actor);
        int Cost(DuelCard card);
        int StarCost(DuelCard card);
        bool TargetsEnemy(DuelCard card);
        void PlayCard(int actor, DuelCard card, int target, Action<int> queue);
        void UsePotion(int actor);
    }

    public sealed class QuickDuel
    {
        private readonly DuelDeck[] decks;
        private readonly DuelMatch match;
        private readonly IDuelCreatures creatures;
        private readonly int[] blocks = new int[2], intentions = new int[2];
        private readonly int strike, defend, strikeCost, defendCost;
        private readonly IDuelEffects effects;
        public bool HasPotion(int seat) => effects?.HasPotion(seat) ?? false;
        public int Stars(int seat) => effects?.Stars(seat) ?? 0;
        public int Strength(int seat) => effects?.Strength(seat) ?? 0;
        public uint Sequence { get; private set; }
        public int Active => match.Active;
        public int Winner => match.Winner;
        public int Energy { get; private set; }
        public int Hp(int seat) => match.Health(seat);
        public int Block(int seat) => creatures?.Block(seat) ?? blocks[seat];
        public int Incoming(int seat) => intentions[seat];
        public DuelCard Card(int seat, int slot) => decks[seat].Hand[slot];

        public QuickDuel(Random random, int starter, int hp, int strike, int defend,
            int strikeCost, int defendCost, IDuelCreatures creatures = null)
        {
            if (strike <= 0 || defend < 0 || strikeCost < 0 || defendCost < 0)
                throw new ArgumentOutOfRangeException();
            this.creatures = creatures;
            effects = creatures as IDuelEffects;
            this.strike = strike;
            this.defend = defend;
            this.strikeCost = strikeCost;
            this.defendCost = defendCost;
            match = new DuelMatch(1, starter);
            match.BeginCheckpoint(hp, hp, hp, hp, true);
            decks = new[] { new DuelDeck(random, effects, 0), new DuelDeck(random, effects, 1) };
            BeginTurn();
        }

        private void BeginTurn()
        {
            decks[Active].DrawHand();
            creatures?.BeginTurn(Active);
            blocks[Active] = 0;
            Energy = 3;
        }

        public bool Apply(int seat, uint sequence, DuelMove move, int slot, int target)
        {
            if (Winner >= 0 || seat != Active || sequence != Sequence) return false;
            if (move == DuelMove.EndTurn)
            {
                for (int i = 0; i < 5; i++) decks[seat].Discard(i);
                if (creatures == null)
                {
                    match.EndTurn(seat, match.Revision, blocks[seat]);
                    blocks[seat] = Math.Max(0, blocks[seat] - intentions[seat]);
                }
                else match.EndTurn(seat, match.Revision, hit => creatures.ResolveHit(seat, hit));
                intentions[seat] = 0;
                if (Winner < 0) BeginTurn();
            }
            else if (move == DuelMove.Potion)
            {
                if (!HasPotion(seat) || target != seat || slot != 0) return false;
                effects.UsePotion(seat);
            }
            else if (move == DuelMove.Play && (uint)slot < 5)
            {
                DuelCard card = Card(seat, slot);
                if (card == DuelCard.Empty) return false;
                bool attacks = effects?.TargetsEnemy(card) ?? (card == DuelCard.Strike);
                int cost = effects?.Cost(card) ?? (attacks ? strikeCost : defendCost);
                if (effects != null && effects.StarCost(card) > Stars(seat)) return false;
                if (target != (attacks ? 1 - seat : seat) || cost > Energy) return false;
                if (effects != null)
                    effects.PlayCard(seat, card, target, amount =>
                    {
                        match.QueueHit(seat, match.Revision, amount);
                        intentions[target] += amount;
                    });
                else if (attacks)
                {
                    match.QueueHit(seat, match.Revision, strike);
                    intentions[target] += strike;
                }
                else if (creatures != null) creatures.GainBlock(seat, defend);
                else blocks[seat] += defend;
                decks[seat].Discard(slot);
                Energy -= cost;
            }
            else return false;
            Sequence++;
            return true;
        }
    }
}



