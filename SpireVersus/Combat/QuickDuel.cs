using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SpireVersus.Combat
{
    public enum DuelCard : byte { Empty, Strike, Defend, TwinStrike, Venerate, CloakOfStars, StrikeSilent, DefendSilent, StrikeDefect, DefendDefect, StrikeRegent, DefendRegent, StrikeNecrobinder, DefendNecrobinder, StrikeFool, DefendFool, PoisonedStab, IronWave, SwordBoomerang, Footwork, Inflame }
    public enum DuelMove : byte { Join, Play, EndTurn, Leave, Potion, Choose }

    // Host-owned private deck for a predefined Quick Duel loadout.
    internal sealed class DuelDeck
    {
        private readonly List<(DuelCard card, int index)> draw = new List<(DuelCard card, int index)>();
        private readonly List<(DuelCard card, int index)> discard = new List<(DuelCard card, int index)>();
        private readonly Random random;
        private readonly Action<int,DuelPile> move;
        public readonly int[] Indices = new int[5];
        public readonly DuelCard[] Hand = new DuelCard[5];

        public DuelDeck(Random random, IDuelEffects effects, int seat, ICheckpointDeck roster)
        {
            this.random = random;
            if (roster != null)
            {
                if (effects is IDuelPileOwner owner) move = (index,pile) => owner.MoveCard(seat,index,pile);
                for (int i = 0; i < roster.Count(seat); i++)
                {
                    var id = roster.Kind(seat, i);
                    if (id != DuelCard.Empty) Recycle(id,i);
                }
                if (discard.Count == 0) throw new InvalidOperationException("No compatible checkpoint cards.");
                return;
            }
            for (int i = 0; i < 5; i++) { discard.Add((DuelCard.Strike,-1)); discard.Add((DuelCard.Defend,-1)); }
            if (effects != null)
            {
                discard[0] = (DuelCard.TwinStrike,-1);
                if (effects.IsRegent(seat)) { discard[2] = (DuelCard.Venerate,-1); discard[3] = (DuelCard.CloakOfStars,-1); }
            }
        }

        public void DrawHand() => DrawCards(Hand.Length);

        public int DrawCards(int count) => DrawCards(count, null);

        internal int DrawCards(int count, Action<DuelCard,int> received)
        {
            int drawn = 0;
            for (int i = 0; i < Hand.Length && drawn < count; i++)
            {
                if (Hand[i] != DuelCard.Empty) continue;
                if (draw.Count == 0)
                {
                    draw.AddRange(discard);
                    discard.Clear();
                    for (int j = draw.Count - 1; j > 0; j--)
                    {
                        int k = random.Next(j + 1);
                        (draw[j], draw[k]) = (draw[k], draw[j]);
                    }
                    foreach (var entry in draw) move?.Invoke(entry.index,DuelPile.Draw);
                }
                int last = draw.Count - 1;
                if (last < 0) break;
                (Hand[i], Indices[i]) = draw[last];
                draw.RemoveAt(last);
                move?.Invoke(Indices[i],DuelPile.Hand);
                received?.Invoke(Hand[i], Indices[i]);
                drawn++;
            }
            return drawn;
        }

        public void DiscardInstances(int[] indices)
        {
            int slots = 0;
            foreach (int index in indices)
            {
                int found = -1;
                for (int slot = 0; slot < Hand.Length; slot++)
                    if (Hand[slot] != DuelCard.Empty && Indices[slot] == index && index >= 0) found = slot;
                if (found < 0 || (slots & (1 << found)) != 0)
                    throw new InvalidOperationException("Discard requires distinct cards in the active hand.");
                slots |= 1 << found;
            }
            foreach (int index in indices)
                for (int slot = 0; slot < Hand.Length; slot++)
                    if (Hand[slot] != DuelCard.Empty && Indices[slot] == index) { Discard(slot); break; }
        }

        public DuelPile AddGenerated(DuelCard card,int index,DuelPile destination,bool top)
        {
            if (index < 0 || card == DuelCard.Empty) throw new ArgumentException("Invalid generated instance.");
            if (destination == DuelPile.Hand)
            {
                int slot = Array.IndexOf(Hand,DuelCard.Empty);
                if (slot >= 0)
                {
                    move?.Invoke(index,DuelPile.Hand);
                    Hand[slot] = card;
                    Indices[slot] = index;
                    return DuelPile.Hand;
                }
                destination = DuelPile.Discard;
            }
            var pile = destination == DuelPile.Draw ? draw : destination == DuelPile.Discard ? discard :
                throw new ArgumentOutOfRangeException(nameof(destination));
            move?.Invoke(index,destination);
            pile.Insert(top ? pile.Count : 0,(card,index));
            return destination;
        }

        public void Recycle(DuelCard card, int index)
        {
            move?.Invoke(index,DuelPile.Discard);
            discard.Add((card,index));
        }

        public void Discard(int slot, bool recycle = true)
        {
            if (Hand[slot] == DuelCard.Empty) return;
            if (recycle) Recycle(Hand[slot],Indices[slot]);
            else move?.Invoke(Indices[slot],DuelPile.Play);
            Hand[slot] = DuelCard.Empty;
        }
    }

    public enum DuelPile { Draw, Hand, Play, Discard }
    public interface IDuelGeneration { void BindGeneration(Func<int,DuelCard,int,DuelPile,bool,DuelPile> add); }
    public interface IDuelHandLifecycle { void FlushHand(int actor,int[] indices,Action<int> discardSlot); }
    public interface IDuelPileOwner { void MoveCard(int actor,int index,DuelPile pile); }

    public interface IDuelDrawEffects
    {
        void BindDraw(Action<int,int,Action<DuelCard,int>> draw);
    }

    public interface IDuelChoiceEffects
    {
        void BindChoices(Func<int,int,DuelCard> cardAt, Func<int,int,int> indexAt, Func<int,int,Task<int>> select);
        void PumpPlay();
        void CancelPlay();
        Task<bool> StartCard(int seat, DuelCard kind, int index, int target, Action<int> queue);
    }

    public interface IDuelAttackSettlement { void BindSettlement(Action<int,int,Func<int>> enqueue); }

    public interface IDuelEnergy
    {
        int EnergyFor(int seat);
        void SpendEnergy(int seat,int amount);
    }

    public interface IDuelDiscardEffects { void BindDiscard(Action<int,int[]> discard); }

    public interface IDuelPileResult { bool PlayedToDiscard { get; } }

    public interface IDuelCreatures
    {
        int Block(int seat);
        void BeginTurn(int seat);
        void GainBlock(int seat, int amount);
        int ResolveHit(int seat, IncomingHit hit);
    }

    public interface IDuelEffects : IDuelCreatures
    {
        int StartTurnHp(int actor);
        int Poison(int actor);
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

    public interface ICheckpointDeck
    {
        int Upgrade(int actor, int index);
        int Count(int actor);
        DuelCard Kind(int actor, int index);
        int EnergyCost(int actor, int index);
        int StarCost(int actor, int index);
        int MaxHp(int actor);
        void PlayCheckpointCard(int actor, int index, int target, Action<int> queue);
    }

    public sealed class QuickDuel
    {
        private readonly DuelDeck[] decks;
        private readonly DuelMatch match;
        private readonly IDuelCreatures creatures;
        private readonly int[] blocks = new int[2], intentions = new int[2];
        private readonly int strike, defend, strikeCost, defendCost;
        private readonly IDuelEffects effects;
        private readonly ICheckpointDeck roster;
        public bool HasPotion(int seat) => effects?.HasPotion(seat) ?? false;
        public int Stars(int seat) => effects?.Stars(seat) ?? 0;
        public int Poison(int seat) => effects?.Poison(seat) ?? 0;
        public int Strength(int seat) => effects?.Strength(seat) ?? 0;
        public uint Sequence { get; private set; }
        public int Active => match.Active;
        private TaskCompletionSource<int> choice;
        private int choiceSeat, choiceMask;
        private Task<bool> play;
        private int sourceSeat, sourceIndex;
        private DuelCard sourceCard;
        public int ChoiceMask(int seat) => choice != null && choiceSeat == seat ? choiceMask : 0;

        internal void Abort()
        {
            match.Abort();
            (effects as IDuelChoiceEffects)?.CancelPlay();
            choice?.TrySetCanceled();
            choice = null;
            play = null;
        }

        private Task<int> SelectSlot(int seat, int mask)
        {
            if (choice != null || seat != Active || mask <= 0 || (mask & ~63) != 0)
                throw new InvalidOperationException("Invalid duel choice.");
            choiceSeat = seat;
            choiceMask = mask;
            choice = new TaskCompletionSource<int>();
            return choice.Task;
        }

        private void FinishPlay()
        {
            if (play == null) return;
            ((IDuelChoiceEffects)effects).PumpPlay();
            if (!play.IsCompleted)
            {
                if (choice != null) return;
                Abort();
                throw new InvalidOperationException("Unrecognized duel suspension.");
            }
            bool recycle = play.GetAwaiter().GetResult();
            play = null;
            if (recycle) decks[sourceSeat].Recycle(sourceCard,sourceIndex);
        }
        public int Winner => match.Winner;
        private int basicEnergy;
        public int Energy => (effects as IDuelEnergy)?.EnergyFor(Active) ?? basicEnergy;
        public int Hp(int seat) => match.Health(seat);
        public int Block(int seat) => creatures?.Block(seat) ?? blocks[seat];
        public int Upgrade(int seat, int slot) => Card(seat,slot) == DuelCard.Empty ? 0 :
            roster?.Upgrade(seat,decks[seat].Indices[slot]) ?? 0;
        public string IntentFor(int seat) => match.IntentFor(seat);
        public int Incoming(int seat) => intentions[seat];
        public DuelCard Card(int seat, int slot) => decks[seat].Hand[slot];

        public QuickDuel(Random random, int starter, int hp, int strike, int defend,
            int strikeCost, int defendCost, IDuelCreatures creatures = null, ICheckpointDeck roster = null)
        {
            if (strike <= 0 || defend < 0 || strikeCost < 0 || defendCost < 0)
                throw new ArgumentOutOfRangeException();
            this.roster = roster;
            this.creatures = creatures;
            effects = creatures as IDuelEffects;
            this.strike = strike;
            this.defend = defend;
            this.strikeCost = strikeCost;
            this.defendCost = defendCost;
            match = new DuelMatch(1, starter);
            int a = roster?.MaxHp(0) ?? hp, b = roster?.MaxHp(1) ?? hp;
            match.BeginCheckpoint(a, a, b, b, true);
            decks = new[] { new DuelDeck(random, effects, 0, roster), new DuelDeck(random, effects, 1, roster) };
            if (effects is IDuelAttackSettlement attacks)
                attacks.BindSettlement((actor,amount,settle) =>
                {
                    match.QueueHit(actor,match.Revision,amount,null,settle);
                    intentions[1-actor] += amount;
                });
            if (effects is IDuelDrawEffects drawing)
                drawing.BindDraw((actor,count,received) => decks[actor].DrawCards(count,received));
            if (effects is IDuelGeneration generation)
                generation.BindGeneration((actor,card,index,pile,top) => decks[actor].AddGenerated(card,index,pile,top));
            if (effects is IDuelDiscardEffects discarding)
                discarding.BindDiscard((actor,indices) => decks[actor].DiscardInstances(indices));
            if (effects is IDuelChoiceEffects selecting)
                selecting.BindChoices(Card,(actor,slot) => decks[actor].Indices[slot],SelectSlot);
            BeginTurn();
        }

        private void BeginTurn()
        {
            decks[Active].DrawHand();
            creatures?.BeginTurn(Active);
            blocks[Active] = 0;
            basicEnergy = 3;
            if(effects!=null) match.SyncActiveHp(effects.StartTurnHp(Active));
        }

        public bool Apply(int seat, uint sequence, DuelMove move, int slot, int target)
        {
            try { return ApplyCore(seat,sequence,move,slot,target); }
            catch
            {
                Abort();
                throw;
            }
        }

        private bool ApplyCore(int seat, uint sequence, DuelMove move, int slot, int target)
        {
            if (!match.InDuel || Winner >= 0 || seat != Active || sequence != Sequence) return false;
            if (choice != null)
            {
                if (move != DuelMove.Choose || seat != choiceSeat || (uint)slot > HandSelection.Finish ||
                    (choiceMask & (1 << slot)) == 0 || target != seat) return false;
                var pending = choice;
                choice = null;
                pending.SetResult(slot);
                FinishPlay();
            }
            else if (move == DuelMove.EndTurn)
            {
                var deck = decks[seat];
                if (roster != null && effects is IDuelHandLifecycle lifecycle)
                {
                    var indices = new int[deck.Hand.Length];
                    for (int i=0;i<indices.Length;i++) indices[i]=deck.Hand[i]==DuelCard.Empty ? -1 : deck.Indices[i];
                    lifecycle.FlushHand(seat,indices,slot => deck.Discard(slot));
                }
                else for (int i=0;i<deck.Hand.Length;i++) deck.Discard(i);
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
                int index = decks[seat].Indices[slot];
                int cost = roster?.EnergyCost(seat,index) ?? effects?.Cost(card) ?? (attacks ? strikeCost : defendCost);
                if (effects != null && (roster?.StarCost(seat,index) ?? effects.StarCost(card)) > Stars(seat)) return false;
                if (target != (attacks ? 1 - seat : seat) || cost > Energy) return false;
                if (effects is IDuelEnergy resources) resources.SpendEnergy(seat,cost);
                else basicEnergy -= cost;
                decks[seat].Discard(slot, false);
                if (effects != null)
                {
                    void Queue(int amount)
                    {
                        match.QueueHit(seat, match.Revision, amount);
                        intentions[1 - seat] += amount;
                    }
                    if (effects is IDuelChoiceEffects selecting)
                    {
                        sourceSeat = seat;
                        sourceIndex = index;
                        sourceCard = card;
                        play = selecting.StartCard(seat,card,index,target,Queue);
                        FinishPlay();
                    }
                    else if (roster == null) effects.PlayCard(seat, card, target, Queue);
                    else roster.PlayCheckpointCard(seat, index, target, Queue);
                }
                else if (attacks)
                {
                    match.QueueHit(seat, match.Revision, strike);
                    intentions[target] += strike;
                }
                else if (creatures != null) creatures.GainBlock(seat, defend);
                else blocks[seat] += defend;
                if (effects is not IDuelChoiceEffects && ((effects as IDuelPileResult)?.PlayedToDiscard ?? true)) decks[seat].Recycle(card,index);

            }
            else return false;
            Sequence++;
            return true;
        }
    }
}






