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
   return hooks.Length==16 ? 0 : 1;
  } catch(Exception e){Console.WriteLine(e); return 1;}
 }
}









