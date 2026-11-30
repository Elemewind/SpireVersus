using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using SpireVersus.Network;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Odds;
using SpireVersus.Integration;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.TestSupport;
using SpireVersus.Combat;
using System;
using System.Linq;
using HarmonyLib;
public class LocalWire : DispatchProxy
{
    public ulong Id;
    public LocalWire Peer;
    public readonly Queue<Action> Mail=new();
    private readonly Dictionary<Type,Delegate> handlers=new();
    protected override object Invoke(MethodInfo method, object[] args)
    {
        switch(method.Name)
        {
            case "get_Type": return Id==11?NetGameType.Host:NetGameType.Client;
            case "get_NetId": return Id;
            case "get_IsConnected": return true;
            case "RegisterMessageHandler": handlers.Add(method.GetGenericArguments()[0],(Delegate)args[0]); return null;
            case "UnregisterMessageHandler": handlers.Remove(method.GetGenericArguments()[0]); return null;
            case "SendMessage":
                var msg=(INetMessage)args[0];
                var writer=new PacketWriter();
                msg.Serialize(writer);
                var reader=new PacketReader();reader.Reset(writer.Buffer);
                var copy=(INetMessage)Activator.CreateInstance(msg.GetType());copy.Deserialize(reader);
                Peer.Mail.Enqueue(()=>{if(Peer.handlers.TryGetValue(copy.GetType(),out var handler))handler.DynamicInvoke(copy,Id);});
                return null;
            default: throw new NotSupportedException(method.Name);
        }
    }
    public void Pump(){while(Mail.TryDequeue(out var job))job();}
}
class Harness {
 public static bool SkipLog() => false;
 public static int Main() {
  try {
   SpireVersus.Integration.RaceController.Initialize();
   var hooks=Harmony.GetAllPatchedMethods().Where(m=>Harmony.GetPatchInfo(m).Owners.Contains("SpireVersus.Race")).ToArray();
   Console.WriteLine($"{hooks.Length} runtime hooks installed.");
   TestMode.IsOn = true;
   ModelDb.Init(typeof(ModelDb).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(AbstractModel).IsAssignableFrom(t) && !t.ContainsGenericParameters).ToArray());
   var unlock = new UnlockState(Array.Empty<string>(), Array.Empty<ModelId>(), 1);
      Player Create(CharacterModel character, ulong id) {
      var ctor=AccessTools.GetDeclaredConstructors(typeof(Player)).Single(c=>c.GetParameters().Length==15);
      var args=ctor.GetParameters().Select(p=>p.ParameterType==typeof(CharacterModel)?(object)character:
       p.ParameterType==typeof(ulong)?id:p.ParameterType==typeof(UnlockState)?unlock:
       p.ParameterType==typeof(int)?(p.Name.Contains("Hp")?40:3):Activator.CreateInstance(p.ParameterType)).ToArray();
      return (Player)ctor.Invoke(args);
   }
   var host=Create(ModelDb.Character<Regent>(),11);
   var client=Create(ModelDb.Character<Ironclad>(),22);
   var type = typeof(QuickDuel).Assembly.GetType("SpireVersus.Integration.NativeDuelEffects");
   var fx = (IDuelEffects)Activator.CreateInstance(type,new object[]{host,client,40});
   fx.BeginTurn(0);
   Console.WriteLine($"strength={fx.Strength(0)}, stars={fx.Stars(0)}");
   var energy = (IDuelEnergy)fx;
   int startingEnergy = energy.EnergyFor(0);
   if (startingEnergy <= 0) throw new Exception("Empty native energy budget");
   energy.SpendEnergy(0,1);
   if (energy.EnergyFor(0) != startingEnergy-1) throw new Exception("Native cost was not paid");
   int hits=0;
   fx.PlayCard(0,DuelCard.TwinStrike,1,hit=>{Console.WriteLine("hit="+hit);hits++;});
   fx.PlayCard(0,DuelCard.Defend,0,hit=>throw new Exception());
   fx.PlayCard(0,DuelCard.Venerate,0,hit=>throw new Exception());
   fx.PlayCard(0,DuelCard.CloakOfStars,0,hit=>throw new Exception());
   fx.UsePotion(0);
   if(hits!=2||fx.Block(0)<=5||fx.HasPotion(0)||fx.Strength(0)<=0) return 1;
   var testHooks=new Harmony("SpireVersus.Tests");
   testHooks.Patch(AccessTools.Method(typeof(MegaCrit.Sts2.Core.Logging.Logger),"GetIsRunningFromGodotEditor"), prefix:new HarmonyMethod(typeof(Harness),"SkipLog"));
   foreach(var name in new[]{"Info","Warn","Debug"}) testHooks.Patch(AccessTools.Method(typeof(MegaCrit.Sts2.Core.Logging.Log),name),prefix:new HarmonyMethod(typeof(Harness),"SkipLog"));
   MegaCrit.Sts2.Core.Modding.AssemblyInfo.Init();
   AccessTools.Property(typeof(MegaCrit.Sts2.Core.Modding.ModManager),"State").SetValue(null,MegaCrit.Sts2.Core.Modding.ModManagerState.Initialized);
   MegaCrit.Sts2.Core.Multiplayer.Serialization.ModelIdSerializationCache.Init();
   var original=Create(ModelDb.Character<Ironclad>(),0);
   var rng=new PlayerRngSet(77);
   AccessTools.Property(typeof(Player),"PlayerRng").SetValue(original,rng);
   AccessTools.Property(typeof(Player),"PlayerOdds").SetValue(original,new PlayerOddsSet(rng));
   var strike=ModelDb.Card<StrikeIronclad>().ToMutable();
   AccessTools.Method(typeof(Player),"PopulateDeck").Invoke(original,new object[]{new[]{strike},true});
   strike.UpgradeInternal(true);
   strike.FinalizeUpgradeInternal();
   original.AddPotionInternal(ModelDb.Potion<BlockPotion>().ToMutable(),1,true);
   original.AddRelicInternal(ModelDb.Relic<Vajra>().ToMutable(),0,true);
   original.Creature.SetCurrentHpInternal(17);
   var saved=CheckpointPlayer.Capture(original);
   var clone=saved.Restore(22);
   if(clone.NetId!=22||clone.Creature.CurrentHp!=40||original.Creature.CurrentHp!=17||
      clone.Deck.Cards[0].CurrentUpgradeLevel!=1||clone.GetPotionAtSlotIndex(1) is not BlockPotion||
      clone.Relics[0] is not Vajra||clone.Deck.Cards[0]==original.Deck.Cards[0]) return 1;
   var cp=(IDuelEffects)type.GetMethod("FromCheckpoint").Invoke(null,new object[]{saved,11ul,saved,22ul});
   var liveManager=MegaCrit.Sts2.Core.Combat.CombatManager.Instance;
   var liveState=liveManager.DebugOnlyGetState();
   var duelManager=(MegaCrit.Sts2.Core.Combat.CombatManager)AccessTools.Field(type,"checkpointManager").GetValue(cp);
   var withManager=AccessTools.Method(type,"WithManager");
   var originalSnapshot=(byte[])AccessTools.Method(typeof(CheckpointPlayer),"Export").Invoke(saved,null);
   try
   {
       withManager.Invoke(cp,new object[]{(Action)(() => {
           if (!ReferenceEquals(MegaCrit.Sts2.Core.Combat.CombatManager.Instance,duelManager) ||
               ReferenceEquals(liveManager.History,duelManager.History) ||
               ReferenceEquals(liveManager.StateTracker,duelManager.StateTracker))
               throw new Exception("Checkpoint manager isolation failed");
           throw new OperationCanceledException();
       })});
       throw new Exception("Cancellation swallowed");
   }
   catch (TargetInvocationException e) when (e.InnerException is OperationCanceledException) {}
   if (!ReferenceEquals(liveManager,MegaCrit.Sts2.Core.Combat.CombatManager.Instance) ||
       !ReferenceEquals(liveState,liveManager.DebugOnlyGetState())) throw new Exception("Live manager leaked");
   cp.BeginTurn(0);
   int upgradedDamage=0;
   type.GetMethod("PlayCheckpointCard").Invoke(cp,new object[]{0,0,1,(Action<int>)(n=>upgradedDamage+=n)});
   cp.UsePotion(0);
   if(upgradedDamage!=10||cp.HasPotion(0)||original.GetPotionAtSlotIndex(1)==null) return 1;
   Console.WriteLine("Restored upgraded Strike, Vajra and potion; queued 10 damage and preserved original HP and potion.");
   var engine=new QuickDuel(new Random(39),0,40,6,5,1,1,fx);
   if(!engine.Apply(0,0,DuelMove.EndTurn,0,0) || engine.Active!=1 || !engine.HasPotion(1)) return 1;
   if(!engine.Apply(1,1,DuelMove.Potion,0,1) || engine.HasPotion(1) ||
      engine.Apply(1,2,DuelMove.Potion,0,1)) return 1;
   var shortDeck=new QuickDuel(new Random(9),0,1,1,0,1,1,cp,(ICheckpointDeck)cp);
   if(shortDeck.Hp(0)!=40 || shortDeck.Card(0,1)!=DuelCard.Empty || shortDeck.Upgrade(0,0)!=1 ||
      !shortDeck.Apply(0,0,DuelMove.Play,0,1) || shortDeck.Incoming(1)!=10) return 1;
   if (shortDeck.Hp(1)!=40 || !shortDeck.Apply(0,1,DuelMove.EndTurn,0,0) ||
       !shortDeck.Apply(1,2,DuelMove.EndTurn,0,0) || shortDeck.Hp(1)!=30 || shortDeck.Incoming(1)!=0)
       throw new Exception("Checkpoint native attack settlement");
   int before=client.Creature.CurrentHp, direct=0;
   fx.PlayCard(0,DuelCard.PoisonedStab,1,n=>direct+=n);
   int stacks=fx.Poison(1);
   if(direct<=0||stacks<=0||client.Creature.CurrentHp!=before) return 1;
   int after=fx.StartTurnHp(1);
   if(after!=before-stacks || fx.Poison(1)!=stacks-1) return 1;
   Console.WriteLine("Poison applied on play; native turn-start damage and duration decrement resolved immediately.");
   var prep=Create(ModelDb.Character<Ironclad>(),44);
   MegaCrit.Sts2.Core.Runs.RunState.CreateForNewRun(new[]{prep},Array.Empty<ActModel>(),Array.Empty<ModifierModel>(),
      MegaCrit.Sts2.Core.Runs.GameMode.Standard,false,0,"progressive-check");
   var chosen=ModelDb.Card<PoisonedStab>().ToMutable(); chosen.Owner=prep;
   prep.Deck.AddInternal(chosen,0,true);
   prep.AddRelicInternal(ModelDb.Relic<Anchor>().ToMutable(),0,true);
   // Run a second checkpoint against Block acquired after the attack was queued.
   var blockedFx=(IDuelEffects)type.GetMethod("FromCheckpoint").Invoke(null,new object[]{saved,11ul,saved,22ul});
   var blockedDuel=new QuickDuel(new Random(9),0,1,1,0,1,1,blockedFx,(ICheckpointDeck)blockedFx);
   var combatCopies=(CardModel[][])AccessTools.Field(type,"instances").GetValue(blockedFx);
   var combatCopy=combatCopies[0][0];
   if (combatCopy.Pile?.Type!=MegaCrit.Sts2.Core.Entities.Cards.PileType.Hand ||
       combatCopy.DeckVersion==null || combatCopy==combatCopy.DeckVersion ||
       combatCopy.DeckVersion.Pile?.Type!=MegaCrit.Sts2.Core.Entities.Cards.PileType.Deck)
       throw new Exception("Checkpoint hand must contain a distinct native combat instance");
   if (!blockedDuel.Apply(0,0,DuelMove.Play,0,1) || !blockedDuel.Apply(0,1,DuelMove.EndTurn,0,0))
       throw new Exception("Failed to queue checkpoint attack");
   if (combatCopy.Pile?.Type!=MegaCrit.Sts2.Core.Entities.Cards.PileType.Discard)
       throw new Exception("Resolved card did not reach native discard");
   blockedFx.GainBlock(1,4);
   if (!blockedDuel.Apply(1,2,DuelMove.EndTurn,0,0) || blockedDuel.Hp(1)!=34 ||
       blockedDuel.Block(1)!=0 || blockedDuel.Incoming(1)!=0)
       throw new Exception("Defender Block or attacker Strength applied at the wrong boundary");
   var beforeReward=CheckpointPlayer.Capture(prep);
   chosen.UpgradeInternal(true);chosen.FinalizeUpgradeInternal();
   var afterReward=CheckpointPlayer.Capture(prep);
   if(beforeReward.Restore(44).Deck.Cards[0].CurrentUpgradeLevel!=0 ||
      afterReward.Restore(44).Deck.Cards[0].CurrentUpgradeLevel!=1) return 1;
   Console.WriteLine("Progressive build and reward snapshots preserve chosen cards, upgrades and relics.");
   var netA=DispatchProxy.Create<INetGameService,LocalWire>();
   var netB=DispatchProxy.Create<INetGameService,LocalWire>();
   var a=(LocalWire)(object)netA; var b=(LocalWire)(object)netB;
   a.Peer=b;b.Peer=a;a.Id=11;b.Id=22;
   var sessionType=typeof(QuickDuel).Assembly.GetType("SpireVersus.Integration.CheckpointSession");
   using var left=(IDisposable)Activator.CreateInstance(sessionType,new object[]{netA,22ul,88ul,null,null,false});
   using var right=(IDisposable)Activator.CreateInstance(sessionType,new object[]{netB,11ul,88ul,null,null,false});
   var arrive=sessionType.GetMethod("Arrive",new[]{typeof(Player),typeof(int),typeof(bool)});
   var tick=sessionType.GetMethod("Tick");var field=AccessTools.Field(sessionType,"fight");
   for(int act=0;act<2;act++){
       bool final=act==1;
       var waitA=(Task<bool>)arrive.Invoke(left,new object[]{original,act,final});
       b.Pump();
       if(waitA.IsCompleted)throw new Exception("Advanced before opponent");
       var waitB=(Task<bool>)arrive.Invoke(right,new object[]{original,act,final});
       for(int turn=0;turn<400 && (!waitA.IsCompleted||!waitB.IsCompleted);turn++){
           a.Pump();b.Pump();
           var one=(DuelLink)field.GetValue(left); var two=(DuelLink)field.GetValue(right);
           if(one?.Started==true && two?.Started==true && one.View.Winner<0){
               var active=one.View.Active==0?one:two;
               if(active.Seat==0 && active.View.Card(0)!=DuelCard.Empty)active.Submit(DuelMove.Play,0,1);
               a.Pump();b.Pump();
               active.Submit(DuelMove.EndTurn,0,0);
           }
           a.Pump();b.Pump();tick.Invoke(left,new object[]{1.1});tick.Invoke(right,new object[]{1.1});
       }
       if(!waitA.IsCompletedSuccessfully||!waitB.IsCompletedSuccessfully||waitA.Result==final||waitB.Result==final)
           throw new Exception("Checkpoint did not settle on both peers");
   }
   if (!originalSnapshot.SequenceEqual((byte[])AccessTools.Method(typeof(CheckpointPlayer),"Export").Invoke(CheckpointPlayer.Capture(original),null))) throw new Exception("Original serialized player changed");
   if(original.Creature.CurrentHp!=17)throw new Exception("Run HP changed");
   Console.WriteLine("Two checkpoint sessions resumed after a regular duel and ended after the final rematches.");
   int priorBlock = fx.Block(0);
   var batchHits = new List<int>();
   fx.PlayCard(0, DuelCard.Footwork, 0, batchHits.Add);
   fx.PlayCard(0, DuelCard.Inflame, 0, batchHits.Add);
   fx.PlayCard(0, DuelCard.IronWave, 1, batchHits.Add);
   if (fx.Block(0) - priorBlock != 7 || !batchHits.SequenceEqual(new[]{8}))
       throw new Exception($"Iron Wave block={fx.Block(0)-priorBlock}, hits={string.Join(",",batchHits)}");
   batchHits.Clear();
   fx.PlayCard(0, DuelCard.SwordBoomerang, 1, batchHits.Add);
   if (!fx.TargetsEnemy(DuelCard.SwordBoomerang) || !batchHits.SequenceEqual(new[]{6,6,6}))
       throw new Exception($"Random attack hits={string.Join(",",batchHits)}");
   Console.WriteLine("Native Strength and Dexterity modifiers verified on mixed block/attack and random multihit effects.");
   var registered = Enum.GetValues<DuelCard>().Where(id => id != DuelCard.Empty).ToArray();
   var getModel = type.GetMethod("Model");
   var catalogPlayer = Create(ModelDb.Character<Regent>(), 33);
   AccessTools.Property(typeof(Player),"PlayerRng").SetValue(catalogPlayer,rng);
   AccessTools.Property(typeof(Player),"PlayerOdds").SetValue(catalogPlayer,new PlayerOddsSet(rng));
   var matrix = registered.SelectMany(id => Enumerable.Range(0,2).Select(_ =>
       ((CardModel)getModel.Invoke(null, new object[]{id})).ToMutable())).ToArray();
   AccessTools.Method(typeof(Player),"PopulateDeck").Invoke(catalogPlayer,new object[]{matrix,true});
   for (int i = 1; i < matrix.Length; i += 2)
   {
       matrix[i].UpgradeInternal(true);
       matrix[i].FinalizeUpgradeInternal();
   }
   catalogPlayer.AddRelicInternal(ModelDb.Relic<OddlySmoothStone>().ToMutable(),0,true);
   var catalog = CheckpointPlayer.Capture(catalogPlayer);
   var matrixFx = (IDuelEffects)type.GetMethod("FromCheckpoint").Invoke(null,new object[]{catalog,11ul,saved,22ul});
   matrixFx.BeginTurn(0);
   var deck = (ICheckpointDeck)matrixFx;
   int cases = 0;
   for (int i = 0; i < matrix.Length; i++)
   {
       var id = registered[i / 2];
       if (deck.Kind(0,i) != id || deck.Upgrade(0,i) != i % 2) throw new Exception($"Restore failed for {id}");
       if (matrixFx.Stars(0) < deck.StarCost(0,i)) matrixFx.PlayCard(0,DuelCard.Venerate,0,_=>{});
       bool hostile = matrixFx.TargetsEnemy(id);
       var queued = new List<int>();
       int blockBefore = matrixFx.Block(0);
       deck.PlayCheckpointCard(0,i,hostile ? 1 : 0,queued.Add);
       if (((IDuelPileResult)matrixFx).PlayedToDiscard == (matrix[i].Type == MegaCrit.Sts2.Core.Entities.Cards.CardType.Power))
           throw new Exception($"Unexpected result pile for {id}");
       if (hostile != (queued.Count > 0) || queued.Any(hit => hit <= 0))
           throw new Exception($"Unexpected hit sequence for {id} upgrade {i%2}");
       if (id == DuelCard.Defend && matrixFx.Block(0)-blockBefore != matrix[i].DynamicVars.Block.BaseValue+1)
           throw new Exception("Oddly Smooth Stone modifier missing");
       cases++;
   }
   Console.WriteLine($"{cases} base/upgraded checkpoint card cases passed.");
   // Exercise the settlement handlers directly without admitting their models to public decks.
   foreach (var canonical in new CardModel[]{ModelDb.Card<BlightStrike>(),ModelDb.Card<Feed>(),ModelDb.Card<HandOfGreed>()})
   foreach (bool lethal in new[]{false,true})
   {
       var subject=(IDuelEffects)type.GetMethod("FromCheckpoint").Invoke(null,new object[]{saved,11ul,saved,22ul});
       var actors=(Player[])AccessTools.Field(type,"players").GetValue(subject);
       var owner=actors[0];
       var victim=actors[1].Creature;
       victim.SetCurrentHpInternal(lethal ? 2 : 20);
       subject.GainBlock(1,3);
       var card=canonical.ToMutable();
       card.Owner=owner;
       var play=(MegaCrit.Sts2.Core.Entities.Cards.CardPlay)AccessTools.Method(type,"CreatePlay")
           .Invoke(subject,new object[]{owner,card,1});
       var command=MegaCrit.Sts2.Core.Commands.DamageCmd.Attack(7).FromCard(card,play).Targeting(victim);
       int max=owner.Creature.MaxHp, gold=owner.Gold;
       AccessTools.Method(type,"SettleAttack").Invoke(subject,new object[]{0,command,victim,card,7,true});
       if(victim.CurrentHp!=(lethal ? 0 : 16) || victim.Block!=0 ||
           owner.Creature.MaxHp!=max+(lethal && card is Feed ? card.DynamicVars.MaxHp.IntValue : 0) ||
           owner.Gold!=gold+(lethal && card is HandOfGreed ? card.DynamicVars["Gold"].IntValue : 0) ||
           victim.GetPowerAmount<MegaCrit.Sts2.Core.Models.Powers.DoomPower>()!=(card is BlightStrike && !lethal ? 7 : 0))
           throw new Exception($"Unexpected settlement for {card.Id}, lethal={lethal}");
   }
   if (!originalSnapshot.SequenceEqual((byte[])AccessTools.Method(typeof(CheckpointPlayer),"Export")
       .Invoke(CheckpointPlayer.Capture(original),null))) throw new Exception("Settlement reward escaped checkpoint");
   var handFx=(IDuelEffects)type.GetMethod("FromCheckpoint").Invoke(null,new object[]{saved,11ul,saved,22ul});
   var handGame=new QuickDuel(new Random(9),0,1,1,0,1,1,handFx,(ICheckpointDeck)handFx);
   var held=((CardModel[][])AccessTools.Field(type,"instances").GetValue(handFx))[0][0];
   held.GiveSingleTurnRetain();
   if (!handGame.Apply(0,0,DuelMove.EndTurn,0,0) || held.ShouldRetainThisTurn ||
       held.Pile?.Type!=MegaCrit.Sts2.Core.Entities.Cards.PileType.Hand)
       throw new Exception("Single-turn Retain failed to preserve the instance or expire");
   if (!handGame.Apply(1,1,DuelMove.EndTurn,0,0) || !handGame.Apply(0,2,DuelMove.EndTurn,0,0) ||
       held.Pile?.Type!=MegaCrit.Sts2.Core.Entities.Cards.PileType.Discard)
       throw new Exception("Expired Retain did not discard");
   foreach (var potion in new PotionModel[]{ ModelDb.Potion<DexterityPotion>(),ModelDb.Potion<StarPotion>() })
   {
       var potionFx=(IDuelEffects)type.GetMethod("FromCheckpoint").Invoke(null,new object[]{saved,11ul,saved,22ul});
       var actor=((Player[])AccessTools.Field(type,"players").GetValue(potionFx))[0];
       foreach(var existing in actor.Potions.Where(item=>item!=null).ToArray()) actor.DiscardPotionInternal(existing,true);
       actor.AddPotionInternal(potion.ToMutable(),0,true);
       AccessTools.Method(type,"EnablePotionRegression").Invoke(potionFx,null);
       int stars=potionFx.Stars(0);
       potionFx.UsePotion(0);
       if(potionFx.HasPotion(0) || (potion is StarPotion && potionFx.Stars(0)<=stars) ||
           (potion is DexterityPotion && actor.Creature.GetPowerAmount<MegaCrit.Sts2.Core.Models.Powers.DexterityPower>()<=0))
           throw new Exception($"Checkpoint potion failed: {potion.Id}");
   }
   var repeated=(IDuelEffects)type.GetMethod("FromCheckpoint").Invoke(null,new object[]{saved,11ul,saved,22ul});
   var repeatGame=new QuickDuel(new Random(9),0,1,1,0,1,1,repeated,(ICheckpointDeck)repeated);
   var repeatCard=((CardModel[][])AccessTools.Field(type,"instances").GetValue(repeated))[0][0];
   AccessTools.Property(typeof(CardModel),"ExtraReplayThisTurn").SetValue(repeatCard,1);
   int energyBefore=repeatGame.Energy;
   if (!repeatGame.Apply(0,0,DuelMove.Play,0,1) || repeatGame.Incoming(1)!=20 ||
       repeatGame.Energy!=energyBefore-1 || repeatGame.Hp(1)!=40)
       throw new Exception("Replay must queue two attacks, spend once and preserve immediate HP");
   // Authorized-runtime probe only. Production does not call the wrapper on an idle manager.
   var probe=(IDuelEffects)type.GetMethod("FromCheckpoint").Invoke(null,new object[]{saved,11ul,saved,22ul});
   var probeGame=new QuickDuel(new Random(5),0,1,1,0,1,1,probe,(ICheckpointDeck)probe);
   var probeCard=((CardModel[][])AccessTools.Field(type,"instances").GetValue(probe))[0][0];
   var defender=((Player[])AccessTools.Field(type,"players").GetValue(probe))[1].Creature;
   var wrapper=AccessTools.Method(typeof(CardModel),"OnPlayWrapper");
   var context=AccessTools.Field(type,"choices").GetValue(probe);
   bool attempted=false;
   try
   {
       var localContext=AccessTools.Field(type,"playContext");
       localContext.SetValue(probe,Activator.CreateInstance(localContext.FieldType,true));
       AccessTools.Method(type,"RunPlay").Invoke(probe,new object[]{(Action)(() => {
           if (ReferenceEquals(MegaCrit.Sts2.Core.Combat.CombatManager.Instance,liveManager))
               throw new Exception("Wrapper would use live manager");
           attempted=true;
           var task=(Task)wrapper.Invoke(probeCard,new object[]{context,defender,false,
               default(MegaCrit.Sts2.Core.Entities.Cards.ResourceInfo),true});
           if (!task.IsCompleted) throw new InvalidOperationException("Wrapper requires a live turn context");
           task.GetAwaiter().GetResult();
       })});
   }
   finally
   {
       AccessTools.Method(type,"CancelPlay").Invoke(probe,null);
       if (!ReferenceEquals(liveManager,MegaCrit.Sts2.Core.Combat.CombatManager.Instance) ||
           !ReferenceEquals(liveState,liveManager.DebugOnlyGetState()) ||
           !originalSnapshot.SequenceEqual((byte[])AccessTools.Method(typeof(CheckpointPlayer),"Export")
               .Invoke(CheckpointPlayer.Capture(original),null)))
           throw new Exception("Wrapper probe modified independent state");
   }
   if (!attempted || probeCard.Pile?.Type==MegaCrit.Sts2.Core.Entities.Cards.PileType.Hand)
       throw new Exception("Detached wrapper did not complete a card play");
   return hooks.Length==38 ? 0 : 1;
  } catch(Exception e){Console.WriteLine(e); return 1;}
 }
}














