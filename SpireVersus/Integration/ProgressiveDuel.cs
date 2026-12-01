using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;

namespace SpireVersus.Integration
{
    // Deck choices are private until submitted to the host at a round boundary.
    internal sealed class ProgressiveDuel : IDisposable
    {
        private readonly Player player;
        private readonly CheckpointSession session;
        private readonly Control root;
        private readonly Label prompt;
        private readonly Random rng = new Random();
        private readonly List<NPopupYesNoButton> buttons = new();
        private readonly List<CardModel> pool = new();
        private bool closed, drafted;

        public ProgressiveDuel(Control screen, Label template, StartRunLobby lobby, ulong peer, ulong id, byte hpMultiplier = 1,
            DuelPreparation preparation = DuelPreparation.ChooseInLobby)
        {
            string seed = id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            player = lobby.GeneratePlayers(seed).Single(p => p.NetId == lobby.NetService.NetId);
            // Own the build independently from any solo run or save slot.
            RunState.CreateForNewRun(new[]{player}, Array.Empty<ActModel>(), Array.Empty<ModifierModel>(),
                GameMode.Standard,false,0,seed);
            foreach (var c in player.Deck.Cards.ToArray()) player.Deck.RemoveInternal(c,true);
            foreach (var r in player.Relics.ToArray()) player.RemoveRelicInternal(r,true);
            pool.Add(ModelDb.Card<StrikeIronclad>()); pool.Add(ModelDb.Card<DefendIronclad>());
            pool.Add(ModelDb.Card<TwinStrike>());
            pool.Add(ModelDb.Card<PoisonedStab>());
            if (player.Character is Regent) { pool.Add(ModelDb.Card<Venerate>()); pool.Add(ModelDb.Card<CloakOfStars>()); }
            root = new ColorRect { Color = new Color(0.08f,0.07f,0.06f,0.98f) };
            screen.AddChild(root);
            root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            prompt = (Label)template.Duplicate(0);
            root.AddChild(prompt);
            prompt.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
            prompt.OffsetLeft=-470; prompt.OffsetRight=470; prompt.OffsetTop=100; prompt.OffsetBottom=200;
            prompt.HorizontalAlignment=HorizontalAlignment.Center;
            session = new CheckpointSession(lobby.NetService,peer,id,root,prompt,true) { HpMultiplier=hpMultiplier };
            if (preparation == DuelPreparation.ChooseInLobby)
                Choices("Prepare your deck", new[] { "Drafted", "Constructed", "Randomized" }, Prepare);
            else
                Prepare((int)preparation - 1);
        }

        private void Prepare(int index)
        {
            drafted = index == 0;
            if (index < 2) PickCard();
            else
            {
                AddCard(pool[0]); AddCard(pool[1]);
                while (player.Deck.Cards.Count < 8) AddCard(pool[rng.Next(pool.Count)]);
                Equip(rng.Next(2)); Begin();
            }
        }

        private void Choices(string title, string[] labels, Action<int> choose)
        {
            Clear();
            prompt.Text = title;
            for (int i=0;i<labels.Length;i++)
            {
                int slot=i;
                var b=GD.Load<PackedScene>("res://scenes/ui/abandon_run_yes_button.tscn").Instantiate<NPopupYesNoButton>();
                root.AddChild(b); b.DisconnectHotkeys(); b.SetText(labels[i]);
                b.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center,Control.LayoutPresetMode.KeepSize);
                b.Position+=new Vector2((i-(labels.Length-1)*0.5f)*195,0);
                b.Released+=_=> { if (!closed && buttons.Contains(b)) choose(slot); };
                buttons.Add(b);
            }
        }

        private void Clear()
        {
            foreach(var b in buttons){ b.SetEnabled(false); b.Hide(); b.QueueFree(); }
            buttons.Clear();
        }
        private void AddCard(CardModel canonical)
        {
            var c=canonical.ToMutable();
            c.Owner=player;
            player.Deck.AddInternal(c,player.Deck.Cards.Count,true);
        }
        private void PickCard()
        {
            if (player.Deck.Cards.Count == 8)
            {
                Choices("Choose a relic",new[]{"Vajra","Anchor"},i=>{Equip(i);Begin();});
                return;
            }
            var offers=drafted ? pool.OrderBy(_=>rng.Next()).Take(2).ToArray() : pool.ToArray();
            if (player.Deck.Cards.Count==7 && !player.Deck.Cards.Any(c=>c.TargetType==MegaCrit.Sts2.Core.Entities.Cards.TargetType.AnyEnemy))
                offers=pool.Where(c=>c.TargetType==MegaCrit.Sts2.Core.Entities.Cards.TargetType.AnyEnemy).ToArray();
            Choices($"Choose card {player.Deck.Cards.Count+1} of 8",offers.Select(c=>c.Title).ToArray(),
                i=>{AddCard(offers[i]);PickCard();});
        }
        private void Equip(int index)
        {
            RelicModel r=index==0 ? ModelDb.Relic<Vajra>() : ModelDb.Relic<Anchor>();
            player.AddRelicInternal(r.ToMutable(),0,true);
        }
        private async void Begin()
        {
            Clear();
            prompt.Text="Ready · Waiting for opponent";
            try
            {
                bool survived=await session.Arrive(player,session.Stage,false);
                if (closed) return;
                if (!survived){prompt.Text=session.Status;return;}
                var card=pool[rng.Next(pool.Count)];
                var upgrade=player.Deck.Cards.FirstOrDefault(c=>c.CurrentUpgradeLevel<c.MaxUpgradeLevel);
                var labels=new List<string>{"Add "+card.Title};
                if(upgrade!=null) labels.Add("Upgrade "+upgrade.Title);
                Choices("Round complete · Choose a reward",labels.ToArray(),i=>
                {
                    if(i==0) AddCard(card);
                    else {upgrade.UpgradeInternal(true);upgrade.FinalizeUpgradeInternal();}
                    Begin();
                });
            }
            catch(Exception e) { if (!closed) {session.Stop("Duel interrupted");prompt.Text=session.Status; GD.PushError(e.Message);} }
        }
        public void Tick(double delta){session.Tick(delta);if(session.Stopped)prompt.Text=session.Status;}
        public void Interrupt()=>session.Stop("Opponent disconnected");
        public void Dispose(){closed=true;session.Dispose();if(GodotObject.IsInstanceValid(root))root.QueueFree();}
    }
}

