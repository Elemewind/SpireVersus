using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using System.Threading;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using SpireVersus.Combat;

namespace SpireVersus.Integration
{
    // Only audited effects whose primitives finish synchronously may enter this scope.
    // The model's virtual effect builds its own attack, hit count, target and resource changes.
    internal sealed class NativeDuelEffects : IDuelEffects, ICheckpointDeck, IDuelPileResult, IDuelDrawEffects, IDuelChoiceEffects, IDuelEnergy, IDuelDiscardEffects, IDuelAttackSettlement, IDuelPileOwner, IDuelGeneration, IDuelHandLifecycle
    {
        [ThreadStatic] private static NativeDuelEffects current;
        private readonly CombatManager checkpointManager;
        private static bool ResolveManager(ref CombatManager __result)
        {
            var isolated = DuelThreadScope<CombatManager>.Active;
            if (isolated == null) return true;
            __result = isolated;
            return false;
        }
        private void WithManager(Action action)
        {
            if (checkpointManager == null) action();
            else DuelThreadScope<CombatManager>.Run(checkpointManager,action);
        }

        private readonly Player[] players;
        private readonly CardModel[][] instances = new CardModel[2][];
        public void FlushHand(int actor,int[] indices,Action<int> discardSlot)
        {
            var player = players[actor];
            Within(actor,async () =>
            {
                if (candidateTypes!=null)
                {
                    foreach (var pet in player.PlayerCombatState.Pets.ToArray())
                    {
                        if (!pet.IsAlive || pet.PetOwner!=player) continue;
                        await pet.TakeTurn();
                        if (pet.IsAlive) pet.PrepareForNextTurn(new[]{players[1-actor].Creature},true);
                    }
                }
                bool flush = Hook.ShouldFlush(combat,player);
                var discarded = new List<CardModel>();
                var retained = new List<CardModel>();
                for (int slot=0;slot<indices.Length;slot++)
                {
                    if (indices[slot]<0) continue;
                    var card = instances[actor][indices[slot]];
                    if (!flush || card.ShouldRetainThisTurn) retained.Add(card);
                    else { discardSlot(slot); discarded.Add(card); }
                }
                await Hook.AfterFlush(combat,player,choices,discarded,retained);
                foreach (var card in instances[actor]) card?.EndOfTurnCleanup();
            });
        }

        private static readonly FieldInfo TurnStateField=AccessTools.Field(typeof(CombatManager),"_turnState");
        private static readonly MethodInfo Wrapper=AccessTools.Method(typeof(CardModel),"OnPlayWrapper");
        private object wrapperTurn;

        internal void EnableWrapperRegression()
        {
            if (checkpointManager==null || wrapperTurn!=null) throw new InvalidOperationException();
            WithManager(() =>
            {
                var turn=Activator.CreateInstance(TurnStateField.FieldType,
                    BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{combat},null);
                AccessTools.Property(turn.GetType(),"IsInProgress").SetValue(turn,true);
                TurnStateField.SetValue(checkpointManager,turn);
                wrapperTurn=turn;
                checkpointManager.StateTracker.SetState(combat);
            });
        }
        public void MoveCard(int actor,int index,DuelPile pile)
        {
            if (wrapperTurn!=null && pile==DuelPile.Play) return; // Native wrapper moves the reserved hand card.
            var destination = pile switch { DuelPile.Hand => PileType.Hand, DuelPile.Draw => PileType.Draw,
                DuelPile.Discard => PileType.Discard, DuelPile.Play => PileType.Play,
                _ => throw new ArgumentOutOfRangeException(nameof(pile)) };
            WithManager(() => MoveInstance(instances[actor][index],destination));
        }

        private static void MoveInstance(CardModel card,PileType destination)
        {
            var old = card.Pile;
            if (old?.Type == destination) return;
            old?.RemoveInternal(card,true);
            if (destination == PileType.None) return;
            var pile = CardPile.Get(destination,card.Owner);
            pile.AddInternal(card,pile.Cards.Count,true);
        }
        private Func<int,DuelCard,int,DuelPile,bool,DuelPile> addGenerated;
        public void BindGeneration(Func<int,DuelCard,int,DuelPile,bool,DuelPile> add) => addGenerated = add;

        private static bool Generate(IEnumerable<CardModel> cards, PileType newPileType, Player creator,
            CardPilePosition position, ref Task<IReadOnlyList<CardPileAddResult>> __result)
        {
            var d = current;
            if (d == null) return true;
            int actor = d.seat;
            if (!d.checkpoint || creator != d.players[actor] || d.addGenerated == null ||
                position == CardPilePosition.Random)
                throw new NotSupportedException("Unsupported duel generation context or position.");
            var destination = newPileType switch { PileType.Hand => DuelPile.Hand, PileType.Draw => DuelPile.Draw,
                PileType.Discard => DuelPile.Discard, _ => throw new NotSupportedException(newPileType.ToString()) };
            var batch = cards.ToArray();
            var known = new HashSet<CardModel>(d.instances[actor],ReferenceEqualityComparer.Instance);
            foreach (var card in batch)
                if (card == null || card.Owner != creator || card.Pile != null || !known.Add(card) ||
                    !d.Eligible(card))
                    throw new NotSupportedException($"Unsupported generated instance: {card?.Id}");
            async Task<IReadOnlyList<CardPileAddResult>> Insert()
            {
                var results = new List<CardPileAddResult>();
                foreach (var card in batch)
                {
                    if (!d.combat.ContainsCard(card)) d.combat.AddCard(card,creator);
                    int index = d.instances[actor].Length;
                    Array.Resize(ref d.instances[actor],index+1);
                    d.instances[actor][index] = card;
                    d.addGenerated(actor,ModelTypes[card.GetType()],index,destination,position!=CardPilePosition.Bottom);
                    results.Add(new CardPileAddResult { success=true,cardAdded=card,targetPile=card.Pile.Type });
                    await Hook.AfterCardGeneratedForCombat(d.combat,card,creator);
                }
                return results;
            }
            __result = Insert();
            return false;
        }

        private readonly PotionModel[] potions = new PotionModel[2];
        private bool Candidate(AbstractModel model) => model != null && candidateTypes?.Contains(model.GetType()) == true;
        private bool EligiblePotion(PotionModel item) =>
            item is BlockPotion ||
            (Candidate(item) && item.TargetType is TargetType.Self or TargetType.AnyEnemy);
        private PotionModel NextPotion(Player player) => player.Potions.FirstOrDefault(EligiblePotion);

        private readonly bool checkpoint;
        private readonly bool regressionAttachments;
        private readonly HashSet<Type> candidateTypes;
        internal static NativeDuelEffects ForCatalogRegression(CheckpointPlayer a,CheckpointPlayer b,IEnumerable<Type> candidates) =>
            new NativeDuelEffects(a.Restore(11),b.Restore(22),0,true,false,new HashSet<Type>(candidates));
        internal static NativeDuelEffects ForAttachmentRegression(CheckpointPlayer a,CheckpointPlayer b) =>
            new NativeDuelEffects(a.Restore(11),b.Restore(22),0,true,true);

        private bool Eligible(CardModel card) => ModelTypes.TryGetValue(card.GetType(),out var id) &&
            (Enum.IsDefined(id) || (candidateTypes?.Contains(card.GetType()) ?? false)) &&
            (regressionAttachments || ((card.Enchantment == null || Candidate(card.Enchantment)) &&
             (card.Affliction == null || Candidate(card.Affliction))));
        private readonly bool[] opened = new bool[2];
        private readonly CombatState combat = new CombatState();
        private int seat;
        private Action<int> damage;
        private readonly PlayerChoiceContext choices = new BlockingPlayerChoiceContext();
        private readonly CombatRoom room;
        private static readonly MethodInfo NativePlayCount = AccessTools.Method(typeof(CardModel),"GeneratePlayCount");
        private static readonly MethodInfo Play = AccessTools.Method(typeof(CardModel), "OnPlay");
        private static readonly MethodInfo Use = AccessTools.Method(typeof(PotionModel), "OnUse");

        public NativeDuelEffects(Player host, Player client, int hp)
            : this(host, client, hp, false) { }

        public static NativeDuelEffects FromCheckpoint(CheckpointPlayer a, ulong hostId, CheckpointPlayer b, ulong clientId)
        {
            if (hostId == clientId) throw new ArgumentException("Duplicate checkpoint peer.");
            return FromScaledCheckpoint(a,hostId,b,clientId,1);
        }

        public static NativeDuelEffects FromScaledCheckpoint(CheckpointPlayer a,ulong hostId,CheckpointPlayer b,ulong clientId,int multiplier)
        {
            if (hostId == clientId) throw new ArgumentException("Duplicate checkpoint peer.");
            Player Restore(CheckpointPlayer snapshot,ulong id)
            {
                var player = snapshot.Restore(id);
                var body = player.Creature;
                int hp = PvpHealth.Scale(body.CurrentHp,multiplier);
                body.SetMaxHpInternal(PvpHealth.Scale(body.MaxHp,multiplier));
                body.SetCurrentHpInternal(hp);
                return player;
            }
            return new NativeDuelEffects(Restore(a,hostId),Restore(b,clientId),0,true);
        }

        private NativeDuelEffects(Player host, Player client, int hp, bool checkpoint, bool regressionAttachments=false, HashSet<Type> candidateTypes=null)
        {
            this.checkpoint = checkpoint;
            this.candidateTypes = candidateTypes;
            this.regressionAttachments = regressionAttachments;
            players = new[] { host, client };
            checkpointManager = checkpoint ? (CombatManager)Activator.CreateInstance(typeof(CombatManager),true) : null;
            room = new CombatRoom(combat);
            WithManager(() => InitializePlayers(hp));
        }

        private void InitializePlayers(int hp)
        {
            for (int actor = 0; actor < 2; actor++)
            {
                Player p = players[actor];
                if (!checkpoint)
                {
                    p.Creature.SetMaxHpInternal(hp);
                    p.Creature.SetCurrentHpInternal(hp);
                }
                potions[actor] = checkpoint ? NextPotion(p) :
                    (BlockPotion)ModelDb.Potion<BlockPotion>().ToMutable();
                if (!checkpoint) potions[actor].Owner = p;
                p.ResetCombatState();
                combat.AddPlayer(p);
                if (checkpoint)
                {
                    instances[actor] = p.Deck.Cards.Select(source =>
                    {
                        if (!Eligible(source)) return null;
                        var instance = combat.CloneCard(source);
                        instance.DeckVersion = source;
                        return instance;
                    }).ToArray();
                    var skipped = p.Deck.Cards.Where(c => !Eligible(c)).Select(c => c.Id.ToString())
                        .Concat(p.Relics.Where(r => r is not Vajra and not DivineRight and not Anchor and not OddlySmoothStone && !Candidate(r))
                            .Select(r => r.Id.ToString()))
                        .Concat(p.Potions.Where(item => item != null && !EligiblePotion(item)).Select(item => item.Id.ToString()))
                        .Distinct().ToArray();
                    if (skipped.Length > 0)
                        MegaCrit.Sts2.Core.Logging.Log.Warn($"Spire Versus seat {actor}: limited duel compatibility for {string.Join(", ", skipped)}");
                }
            }
        }

        // Compact legacy IDs remain the verified roster. Other native IDs are local
        // catalog handles and are transmitted by ModelId.Entry to avoid mod-order drift.
        private sealed class CardCatalog
        {
            internal readonly Dictionary<DuelCard,CardModel> Models = new();
            internal readonly Dictionary<string,DuelCard> Entries = new(StringComparer.Ordinal);
            internal readonly Dictionary<Type,DuelCard> Types = new();
            internal CardCatalog()
            {
                var cards = ModelDb.AllCards.OrderBy(card => card.Id.Entry,StringComparer.Ordinal).ToArray();
                var named = Enum.GetValues<DuelCard>().Where(id=>id!=DuelCard.Empty).ToDictionary(
                    id=>id==DuelCard.Strike ? nameof(StrikeIronclad) : id==DuelCard.Defend ? nameof(DefendIronclad) : id.ToString());
                int next=256;
                foreach (var card in cards)
                {
                    var id = card.GetType().Namespace==typeof(StrikeIronclad).Namespace &&
                        named.TryGetValue(card.GetType().Name,out var legacy) ? legacy : (DuelCard)checked(next++);
                    Models.Add(id,card);
                    Entries.Add(card.Id.Entry,id);
                    Types.Add(card.GetType(),id);
                }
            }
        }
        private static readonly Lazy<CardCatalog> catalog = new(() => new CardCatalog());
        public static CardModel Model(DuelCard id) => catalog.Value.Models[id];
        internal static DuelCard ResolveEntry(string entry) => catalog.Value.Entries.TryGetValue(entry,out var id)
            ? id : throw new NotSupportedException($"Unknown peer card {entry}");
        private static Dictionary<Type,DuelCard> ModelTypes => catalog.Value.Types;

        internal static void RegisterHooks(StartupHooks hooks)
        {
            void Patch(Type type, string name, Func<MethodInfo,bool> filter, string callback)
            {
                hooks.Add(StartupHooks.RequireDeclared(type, name, filter), typeof(NativeDuelEffects), callback, true);
            }
            Patch(typeof(Hook), "IterateCombatHookListeners", m => true, nameof(CombatListeners));
            Patch(typeof(CombatManager),"get_Instance",m => true,nameof(ResolveManager));
            Patch(typeof(CardPileCmd),"AddGeneratedCardsToCombat",m => true,nameof(Generate));
            Patch(typeof(CreatureCmd),"Add",m=>m.GetParameters().Length==1 && m.GetParameters()[0].ParameterType==typeof(Creature),nameof(AddOwnedCreature));
            Patch(typeof(CardCmd), "DiscardAndDraw", m => m.GetParameters().Length == 3, nameof(DiscardAndDraw));
            Patch(typeof(CardSelectCmd), "FromHand", m => m.GetParameters().Length == 5, nameof(FromHand));
            Patch(typeof(CardPileCmd), "Draw", m => m.GetParameters().Length == 4, nameof(Draw));
            Patch(typeof(CombatState),"GetOpponentsOf",m=>true,nameof(Opponents));
            Patch(typeof(CombatState),"GetTeammatesOf",m=>true,nameof(Teammates));
            Patch(typeof(CardModel), "IsValidTarget", m => m.GetParameters().Length == 1, nameof(ValidDuelTarget));
            Patch(typeof(AttackCommand), "Execute", m => true, nameof(Attack));
            Patch(typeof(CreatureCmd), "GainBlock", m => m.GetParameters().Length == 5, nameof(GrantBlock));
            Patch(typeof(PowerCmd), "Apply", m => !m.IsGenericMethod, nameof(ApplyPower));
            Patch(typeof(CreatureCmd),"Damage",m => {
                var p=m.GetParameters();
                return p.Length==6 && p[1].ParameterType==typeof(Creature) && p[2].ParameterType==typeof(decimal)
                    && p[4].ParameterType==typeof(CardModel);
            },nameof(PoisonDamage));
            Patch(typeof(PowerCmd),"Decrement",m=>true,nameof(Decrease));
            Patch(typeof(Cmd),"CustomScaledWait",m=>true,nameof(WaitDuringTick));
            Patch(typeof(PlayerCmd), "GainEnergy", m => true, nameof(GainEnergy));
            Patch(typeof(PlayerCmd), "LoseEnergy", m => true, nameof(LoseEnergy));
            Patch(typeof(PlayerCmd), "LoseStars", m => true, nameof(LoseStars));
            Patch(typeof(PlayerCmd), "GainStars", m => true, nameof(GrantStars));
            Patch(typeof(CreatureCmd), "TriggerAnim", m => true, nameof(Animate));
        }

        private sealed class PlayContext : SynchronizationContext
        {
            private readonly Queue<Action> pending = new();
            private readonly int owner = Environment.CurrentManagedThreadId;
            private bool cancelled;
            public override void Post(SendOrPostCallback callback, object state)
            {
                lock (pending) if (!cancelled) pending.Enqueue(() => callback(state));
            }
            public void Cancel() { lock (pending) { cancelled = true; pending.Clear(); } }
            public void Drain()
            {
                if (owner != Environment.CurrentManagedThreadId) throw new InvalidOperationException("Wrong duel thread.");
                while (true)
                {
                    Action next;
                    lock (pending) if (!pending.TryDequeue(out next)) return;
                    next();
                }
            }
        }

        private PlayContext playContext;
        private Func<int,int,DuelCard> cardAt;
        private Func<int,int,int> indexAt;
        private Func<int,int,Task<int>> select;
        private Action<int> playQueue;
        private int playSeat;

        public void BindChoices(Func<int,int,DuelCard> cards, Func<int,int,int> indices, Func<int,int,Task<int>> choose)
        { cardAt = cards; indexAt = indices; select = choose; }

        private Action<int,int[]> discard;
        public void BindDiscard(Action<int,int[]> handler) => discard = handler;

        private static bool DiscardAndDraw(PlayerChoiceContext choiceContext, IEnumerable<CardModel> cardsToDiscard, int cardsToDraw, ref Task __result)
        {
            var d = current;
            if (d == null) return true;
            if (!d.checkpoint || d.discard == null || d.draw == null)
                throw new NotSupportedException("Discard requires checkpoint instance identities.");
            var deck = d.instances[d.seat];
            int actor = d.seat;
            var cards = cardsToDiscard.ToArray();
            var indices = cards.Select(card =>
            {
                for (int i = 0; i < deck.Length; i++)
                    if (ReferenceEquals(deck[i],card)) return i;
                return -1;
            }).ToArray();
            async Task Resolve()
            {
                d.discard(actor,indices);
                foreach (var card in cards) await Hook.AfterCardDiscarded(d.combat,choiceContext,card);
                d.draw(actor,cardsToDraw,null);
            }
            __result = Resolve();
            return false;
        }

        private static bool FromHand(Player player, CardSelectorPrefs prefs, Func<CardModel,bool> filter,
            ref Task<IEnumerable<CardModel>> __result)
        {
            var d = current;
            if (d == null) return true;
            if (player != d.players[d.seat] || d.select == null || !d.checkpoint)
                throw new NotSupportedException("Unsupported duel hand selection.");
            int mask = 0;
            var options = new CardModel[5];
            for (int slot = 0; slot < options.Length; slot++)
            {
                if (d.cardAt(d.seat,slot) == DuelCard.Empty) continue;
                var candidate = d.instances[d.seat][d.indexAt(d.seat,slot)];
                if (filter != null && !filter(candidate)) continue;
                options[slot] = candidate;
                mask |= 1 << slot;
            }
            int actor = d.seat;
            async Task<IEnumerable<CardModel>> Choose()
            {
                var slots = await HandSelection.Select(mask,prefs.MinSelect,prefs.MaxSelect,prefs.Cancelable,
                    allowed => d.select(actor,allowed));
                return slots.Select(slot => options[slot]).ToArray();
            }
            __result = mask == 0 ? Task.FromResult<IEnumerable<CardModel>>(Array.Empty<CardModel>()) : Choose();
            return false;
        }

        private void RunPlay(Action action)
        {
            var previous = SynchronizationContext.Current;
            if (current != null) throw new InvalidOperationException("Nested duel play.");
            current = this;
            seat = playSeat;
            damage = playQueue;
            SynchronizationContext.SetSynchronizationContext(playContext);
            try { WithManager(action); }
            finally { SynchronizationContext.SetSynchronizationContext(previous); current = null; damage = null; }
        }
        public void PumpPlay() => RunPlay(playContext.Drain);
        public void CancelPlay()
        {
            playContext?.Cancel();
            playQueue=null;
            if (wrapperTurn==null) return;
            try { WithManager(() => AccessTools.Method(wrapperTurn.GetType(),"Cancel").Invoke(wrapperTurn,null)); }
            finally { TurnStateField.SetValue(checkpointManager,null); wrapperTurn=null; }
        }

        public Task<bool> StartCard(int actor, DuelCard kind, int index, int target, Action<int> queue)
        {
            var p = players[actor];
            var card = index >= 0 ? instances[actor][index] : Model(kind).ToMutable();
            if (index < 0) card.Owner = p;
            var play = wrapperTurn==null ? CreatePlay(p,card,target) : null;
            playContext?.Cancel();
            playContext = new PlayContext();
            playQueue = queue;
            playSeat = actor;
            async Task<bool> Execute()
            {
                p.PlayerCombatState.LoseStars(Math.Max(0,card.CanonicalStarCost));
                if (wrapperTurn!=null)
                {
                    var resources=new ResourceInfo { EnergySpent=card.EnergyCost.Canonical,EnergyValue=card.EnergyCost.Canonical,
                        StarsSpent=Math.Max(0,card.CanonicalStarCost),StarValue=Math.Max(0,card.CanonicalStarCost) };
                    await (Task)Wrapper.Invoke(card,new object[]{choices,players[target].Creature,false,resources,true});
                    return card.Pile?.Type==PileType.Discard;
                }
                int count=await (Task<int>)NativePlayCount.Invoke(card,new object[]{combat,play.Target});
                for (int ordinal=0;ordinal<count;ordinal++)
                {
                    var step = new CardPlay { Card=card, Player=p, Target=play.Target, ResultPile=play.ResultPile,
                        Resources=play.Resources, IsAutoPlay=false, PlayIndex=ordinal, PlayCount=count };
                    await Hook.BeforeCardPlayed(combat,step);
                    await (Task)Play.Invoke(card,new object[]{choices,step});
                    if (card.Enchantment != null) await card.Enchantment.OnPlay(choices,step);
                    if (card.Affliction != null) await card.Affliction.OnPlay(choices,step.Target);
                    await Hook.AfterCardPlayed(combat,choices,step);
                }
                if (index >= 0 && play.ResultPile != PileType.Discard) MoveInstance(card,play.ResultPile);
                return play.ResultPile == PileType.Discard;
            }
            Task<bool> result = null;
            RunPlay(() => result = Execute());
            return result;
        }

        private void Within(int actor, Func<Task> effect, Action<int> queue = null)
        {
            if (current != null) throw new InvalidOperationException("Nested duel effect.");
            current = this;
            seat = actor;
            damage = queue;
            try
            {
                Task task = null;
                WithManager(() => task = effect());
                if (!task.IsCompleted) throw new InvalidOperationException("Unexpected asynchronous duel effect.");
                task.GetAwaiter().GetResult();
            }
            finally { damage = null; current = null; }
        }

        // The global CombatManager may be idle while a checkpoint duel is active.
        private static bool CombatListeners(ICombatState combatState, ref IEnumerable<AbstractModel> __result)
        {
            if (current == null || !ReferenceEquals(combatState, current.combat)) return true;
            __result = combatState.IterateHookListeners();
            return false;
        }

        private Action<int,int,Action<DuelCard,int>> draw;
        public void BindDraw(Action<int,int,Action<DuelCard,int>> handler) => draw = handler;

        private static bool Draw(Player player, decimal count, PlayerChoiceContext choiceContext, bool fromHandDraw,
            ref Task<IEnumerable<CardModel>> __result)
        {
            var d = current;
            if (d == null) return true;
            int actor = d.seat;
            if (d.draw == null || d.players[actor] != player)
                throw new InvalidOperationException("Draw outside the active duel hand.");
            async Task<IEnumerable<CardModel>> Resolve()
            {
                var cards = new List<CardModel>();
                if (!Hook.ShouldDraw(d.combat,player,fromHandDraw,out var modifier))
                {
                    await Hook.AfterPreventingDraw(d.combat,modifier);
                    return cards;
                }
                for (int n=0;n<(int)Math.Clamp(count,0m,int.MaxValue);n++)
                {
                    CardModel drawn=null;
                    d.draw(actor,1,(id,index) =>
                    {
                        drawn=index>=0 ? d.instances[actor][index] : Model(id).ToMutable();
                        if (index<0) drawn.Owner=player;
                    });
                    if (drawn==null) break;
                    cards.Add(drawn);
                    await Hook.AfterCardDrawn(d.combat,choiceContext,drawn,fromHandDraw);
                }
                return cards;
            }
            __result=Resolve();
            return false;
        }

        private Creature Body => players[seat].Creature;
        private Action<int,int,Func<int>> enqueueAttack;
        public void BindSettlement(Action<int,int,Func<int>> enqueue) => enqueueAttack = enqueue;
        private static readonly MethodInfo AddResults = AccessTools.Method(typeof(AttackCommand),"AddResultsInternal");

        private static readonly MethodInfo ComputeResults = AccessTools.Method(typeof(CreatureCmd),"GetDamageResults");
        private static readonly MethodInfo ApplyResults = AccessTools.Method(typeof(CreatureCmd),"ApplyDamageResults");

        private int SettleAttack(int actor, AttackCommand command, Creature target, CardModel card, int amount, bool fatalAllowed)
        {
            Within(actor, async () =>
            {
                // v0.114 computes redirects and HP-loss modifiers using dry runs, then commits once.
                var results = (DamageResults)ComputeResults.Invoke(null,new object[] {
                    combat.RunState,combat,target,(decimal)amount,command.DamageProps,
                    command.Attacker,card,command.CardPlay });
                await (Task)ApplyResults.Invoke(null,new object[]{combat.RunState,combat,results});
                var settled = results.AllResults().ToArray();
                AddResults.Invoke(command,new object[]{settled});
                // These v0.114 models issue one attack. Their native play sees no
                // settled hits; apply the dependent portion only at this boundary.
                if (checkpoint && card is BlightStrike)
                {
                    int doom = settled.Sum(result => result.TotalDamage);
                    if (doom > 0 && target.IsAlive)
                        await PowerCmd.Apply<DoomPower>(choices,target,doom,players[actor].Creature,card);
                }
                if (checkpoint && fatalAllowed && settled.Any(result => result.WasTargetKilled))
                {
                    if (card is Feed)
                        await CreatureCmd.GainMaxHp(players[actor].Creature,card.DynamicVars.MaxHp.IntValue);
                    if (card is HandOfGreed)
                        await PlayerCmd.GainGold(card.DynamicVars["Gold"].IntValue,players[actor]);
                }
            });
            return target.CurrentHp;
        }

        // PlayerCmd.AddPet already sets ownership. Replace the scene/history part of
        // CreatureCmd.Add only for a pet belonging to this detached candidate duel.
        private static bool AddOwnedCreature(Creature creature,ref Task __result)
        {
            var d=current;
            if (d==null || d.candidateTypes==null || creature.PetOwner==null) return true;
            if (creature.PetOwner!=d.players[d.seat] || !ReferenceEquals(creature.CombatState,d.combat))
                throw new InvalidOperationException("Pet does not belong to the active checkpoint player.");
            d.combat.AddCreature(creature);
            creature.PrepareForNextTurn(new[]{d.players[1-d.seat].Creature},true);
            __result=Hook.AfterCreatureAddedToCombat(d.combat,creature);
            return false;
        }

        private static bool Attack(AttackCommand __instance, decimal ____damagePerHit, int ____hitCount,
#if STS2_114
            Creature ____singleTarget,
#endif
            ref Task<AttackCommand> __result)
        {
#if STS2_115
            var ____singleTarget = __instance.SingleTarget;
#endif
            var d = current;
            if (d == null) return true;
            bool pet=d.candidateTypes!=null && __instance.Attacker?.PetOwner==d.players[d.seat];
            if (__instance.Attacker!=d.Body && !pet)
                throw new InvalidOperationException("Attack outside the active checkpoint team.");
            var opponent = d.players[1 - d.seat].Creature;
            bool opposingGroup = ____singleTarget == null && (__instance.IsMultiTargeted || __instance.IsRandomlyTargeted)
                && __instance.TargetSide != d.Body.Side;
            bool callbackAttack = d.candidateTypes != null && d.damage == null && d.enqueueAttack != null;
            if ((____singleTarget != opponent && !opposingGroup) || (d.damage == null && !callbackAttack))
                throw new InvalidOperationException("Unexpected duel attack target.");
            var card = __instance.ModelSource as CardModel;
            var modified = Hook.ModifyDamage(d.combat.RunState, d.combat, opponent, __instance.Attacker, ____damagePerHit,
                __instance.DamageProps, card, __instance.CardPlay, ModifyDamageHookType.All, CardPreviewMode.None, out _);
            int amount = Math.Max(0, (int)modified);
            int actor = d.seat;
            bool fatalAllowed = (card is Feed or HandOfGreed) &&
                opponent.Powers.All(power => power.ShouldOwnerDeathTriggerFatal());
            if (card is BlightStrike or Feed or HandOfGreed && ____hitCount != 1)
                throw new NotSupportedException("Result-dependent attack requires a single hit.");
            for (int i = 0; i < ____hitCount; i++)
            {
                if (d.enqueueAttack == null || !callbackAttack && !pet && (d.playContext == null ||
                    !ReferenceEquals(SynchronizationContext.Current,d.playContext))) d.damage(amount);
                else d.enqueueAttack(actor,amount,() => d.SettleAttack(actor,__instance,opponent,card,amount,fatalAllowed));
            }
            __result = Task.FromResult(__instance);
            return false;
        }

        private static bool GrantBlock(Creature creature, decimal amount, ValueProp props, CardPlay cardPlay, ref Task<decimal> __result)
        {
            if (current == null || current.Body != creature) return true;
            int before = creature.Block;
            creature.GainBlockInternal(Hook.ModifyBlock(current.combat, creature, amount, props, cardPlay?.Card, cardPlay, out _));
            __result = Task.FromResult((decimal)(creature.Block - before));
            return false;
        }

        private bool tickingPoison;
        public int Poison(int actor) => players[actor].Creature.GetPowerAmount<PoisonPower>();
        public int StartTurnHp(int actor)
        {
            var body=players[actor].Creature;
            var power=body.GetPower<PoisonPower>();
            if(power!=null)
            {
                tickingPoison=true;
                try { Within(actor,()=>power.AfterSideTurnStart(body.Side,new[]{body},combat)); }
                finally { tickingPoison=false; }
            }
            return body.CurrentHp;
        }
        private static bool PoisonDamage(Creature target, decimal amount, ValueProp props,
            ref Task<IEnumerable<DamageResult>> __result)
        {
            if(current?.tickingPoison!=true || current.Body!=target) return true;
            decimal blocked=target.DamageBlockInternal(amount,props,false);
            target.LoseHpInternal(amount-blocked,false);
            __result=Task.FromResult<IEnumerable<DamageResult>>(Array.Empty<DamageResult>());
            return false;
        }
        private static bool Decrease(PowerModel power,ref Task __result)
        {
            if(current?.tickingPoison!=true || power.Owner!=current.Body || power is not PoisonPower) return true;
            power.SetAmount(power.Amount-1,true);
            if(power.Amount==0) current.Body.RemovePowerInternal(power);
            __result=Task.CompletedTask;
            return false;
        }
        private static bool WaitDuringTick(ref Task __result)
        {
            if(current?.tickingPoison!=true) return true;
            __result=Task.CompletedTask;
            return false;
        }

        private static bool ApplyPower(PowerModel power, Creature target, decimal amount, ref Task __result)
        {
            if (current == null || (current.Body != target && current.players[1-current.seat].Creature != target)) return true;
            if (current.Candidate(power) && power is not DoomPower and not DexterityPower and not StrengthPower and not PoisonPower)
                return true; // Exercise native stacking and callbacks inside the isolated candidate fixture.
            if (power is DoomPower && amount == 0) { __result = Task.CompletedTask; return false; }
            if (power is not DoomPower && power is not DexterityPower && power is not StrengthPower && power is not PoisonPower) throw new InvalidOperationException("Unsupported duel power.");
            var existing = target.Powers.FirstOrDefault(p=>p.GetType()==power.GetType());
            if (existing == null) power.ApplyInternal(target, amount, true);
            else existing.SetAmount(existing.Amount + (int)amount, true);
            __result = Task.CompletedTask;
            return false;
        }

        private static bool LoseStars(Player player,decimal amount,ref Task __result)
        {
            if (current == null) return true;
            if (player != current.players[current.seat]) throw new InvalidOperationException("Wrong star payer.");
            player.PlayerCombatState.LoseStars(amount);
            __result = Task.CompletedTask;
            return false;
        }

        private static bool GrantStars(Player player, decimal amount, ref Task __result)
        {
            if (current == null) return true;
            if (player != current.players[current.seat]) throw new InvalidOperationException("Wrong star recipient.");
            player.PlayerCombatState.GainStars(amount);
            __result = Task.CompletedTask;
            return false;
        }

        private static bool Animate(Creature creature, ref Task __result)
        {
            if (current == null || creature != current.Body) return true;
            __result = Task.CompletedTask;
            return false;
        }

        public bool IsRegent(int actor) => players[actor].Character is Regent;
        public int Stars(int actor) => players[actor].PlayerCombatState.Stars;
        public int Strength(int actor) => players[actor].Creature.GetPowerAmount<StrengthPower>();
        public int Block(int actor) => players[actor].Creature.Block;
        public bool HasPotion(int actor) => potions[actor] != null;
        public int Cost(DuelCard card) => Model(card).EnergyCost.Canonical;
        private static bool Opponents(CombatState __instance,Creature creature,ref IReadOnlyList<Creature> __result) =>
            DuelTeam(__instance,creature,false,ref __result);
        private static bool Teammates(CombatState __instance,Creature creature,ref IReadOnlyList<Creature> __result) =>
            DuelTeam(__instance,creature,true,ref __result);

        private static bool DuelTeam(CombatState state,Creature source,bool allied,ref IReadOnlyList<Creature> result)
        {
            var d=current;
            if (d==null || !ReferenceEquals(state,d.combat)) return true;
            var owner=source.Player ?? source.PetOwner;
            if (owner!=d.players[0] && owner!=d.players[1]) return true;
            var team=allied ? owner : d.players[owner==d.players[0] ? 1 : 0];
            result=state.Creatures.Where(c=>(c.Player ?? c.PetOwner)==team &&
                (allied || c==team.Creature)).ToArray();
            return false;
        }

        private static bool ValidDuelTarget(CardModel __instance, Creature target, ref bool __result)
        {
            var d = current;
            if (d == null || __instance.Owner != d.players[d.seat] || target == null ||
                !ReferenceEquals(target.CombatState,d.combat)) return true;
            var owner = target.Player ?? target.PetOwner;
            if (__instance.TargetType == TargetType.AnyEnemy)
                __result = target.IsAlive && owner == d.players[1-d.seat] && target == owner.Creature;
            else if (__instance.TargetType == TargetType.AnyAlly)
                __result = target.IsAlive && owner == d.players[d.seat];
            else return true;
            return false;
        }

        public static bool TargetsOpponent(TargetType type) =>
            type is TargetType.AnyEnemy or TargetType.AllEnemies or TargetType.RandomEnemy;
        public bool TargetsEnemy(DuelCard card) => TargetsOpponent(Model(card).TargetType);
        public int StarCost(DuelCard card) => Math.Max(0, Model(card).CanonicalStarCost);
        public int EnergyFor(int actor) => players[actor].PlayerCombatState.Energy;
        public void SpendEnergy(int actor,int amount) => players[actor].PlayerCombatState.LoseEnergy(amount);
        private static bool GainEnergy(Player player, decimal amount, ref Task __result)
        {
            if (current == null) return true;
            if (player != current.players[current.seat]) throw new InvalidOperationException("Wrong energy recipient.");
            player.PlayerCombatState.GainEnergy(amount);
            __result = Task.CompletedTask;
            return false;
        }
        private static bool LoseEnergy(Player player, decimal amount, ref Task __result)
        {
            if (current == null) return true;
            if (player != current.players[current.seat]) throw new InvalidOperationException("Wrong energy payer.");
            player.PlayerCombatState.LoseEnergy(amount);
            __result = Task.CompletedTask;
            return false;
        }
        public void BeginTurn(int actor)
        {
            var p = players[actor];
            Within(actor, () => { p.PlayerCombatState.ResetEnergy(); return Task.CompletedTask; });
            p.Creature.LoseBlockInternal(p.Creature.Block);
            if (opened[actor]) return;
            opened[actor] = true;
            if (checkpoint)
            {
                foreach (var owned in p.Relics)
                {
                    if (owned is OddlySmoothStone || owned is Vajra || owned is DivineRight || Candidate(owned)) Within(actor, () => owned.AfterRoomEntered(room));
                    if (owned is Anchor || Candidate(owned)) Within(actor, () => owned.BeforeCombatStart());
                }
                return;
            }
            var relic = ModelDb.Relic<Vajra>().ToMutable();
            relic.Owner = p;
            Within(actor, () => relic.AfterRoomEntered(room));
            if (IsRegent(actor))
            {
                var starter = ModelDb.Relic<DivineRight>().ToMutable();
                starter.Owner = p;
                Within(actor, () => starter.AfterRoomEntered(room));
            }
        }

        public void UsePotion(int actor)
        {
            var p = players[actor];
            var item = potions[actor] ?? throw new InvalidOperationException("Potion already used.");
            var target = item.TargetType == TargetType.AnyEnemy ? players[1-actor].Creature : p.Creature;
            Within(actor, async () =>
            {
                bool callbacks = Candidate(item);
                if (callbacks) await Hook.BeforePotionUsed(combat.RunState,combat,item,target);
                await (Task)Use.Invoke(item, new object[] { choices, target });
                if (callbacks) await Hook.AfterPotionUsed(combat.RunState,combat,item,target);
            });
            if (checkpoint) p.DiscardPotionInternal(item, true);
            potions[actor] = checkpoint ? NextPotion(p) : null;
        }

        public void PlayCard(int actor, DuelCard id, int target, Action<int> queue)
        {
            var card = Model(id).ToMutable();
            card.Owner = players[actor];
            InvokeCard(actor, card, target, queue);
        }

        public int Upgrade(int actor,int index) => instances[actor][index].CurrentUpgradeLevel;
        public int Count(int actor) => players[actor].Deck.Cards.Count;
        public int MaxHp(int actor) => players[actor].Creature.MaxHp;
        public int EnergyCost(int actor, int index) => instances[actor][index].EnergyCost.Canonical;
        public int StarCost(int actor, int index) => Math.Max(0, instances[actor][index].CanonicalStarCost);
        public DuelCard Kind(int actor, int index)
        {
            var card = players[actor].Deck.Cards[index];
            if (!Eligible(card)) return DuelCard.Empty;
            return ModelTypes.TryGetValue(card.GetType(), out var kind) ? kind : DuelCard.Empty;
        }

        public void PlayCheckpointCard(int actor, int deckIndex, int target, Action<int> queue)
        {
            if (!checkpoint) throw new InvalidOperationException();
            var card = players[actor].Deck.Cards[deckIndex];
            if (Kind(actor,deckIndex) == DuelCard.Empty) throw new NotSupportedException(card.Id.ToString());
            if (target != (TargetsOpponent(card.TargetType) ? 1-actor : actor) ||
                Math.Max(0, card.CanonicalStarCost) > Stars(actor)) throw new InvalidOperationException();
            InvokeCard(actor, card, target, queue);
        }

        public bool PlayedToDiscard { get; private set; }
        private static readonly MethodInfo ResultLocation = AccessTools.Method(typeof(CardModel), "GetResultLocationForCardPlay");

        private CardPlay CreatePlay(Player p, CardModel card, int target) => new CardPlay { Card = card, Player = p, Target = players[target].Creature,
                ResultPile = ((CardLocation)ResultLocation.Invoke(card, null)).pileType, Resources = new ResourceInfo { EnergySpent = card.EnergyCost.Canonical, EnergyValue = card.EnergyCost.Canonical,
                      StarsSpent = Math.Max(0,card.CanonicalStarCost), StarValue = Math.Max(0,card.CanonicalStarCost) }, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
        private void InvokeCard(int actor, CardModel card, int target, Action<int> queue)
        {
            var p = players[actor];
            var play = CreatePlay(p,card,target);
            Within(actor, () => (Task)Play.Invoke(card, new object[] { choices, play }), queue);
            PlayedToDiscard = play.ResultPile == PileType.Discard;
            p.PlayerCombatState.LoseStars(Math.Max(0, card.CanonicalStarCost));
        }

        public void GainBlock(int actor, int amount) => players[actor].Creature.GainBlockInternal(amount);
        public int ResolveHit(int actor, IncomingHit hit)
        {
            var c = players[actor].Creature;
            decimal absorbed = c.DamageBlockInternal(hit.Amount, ValueProp.Move, false);
            c.LoseHpInternal(hit.Amount - absorbed, false);
            return c.CurrentHp;
        }
    }
}




