using System;
using System.Linq;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Pooling;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using SpireVersus.Combat;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    // The lobby continues pumping its native service while this duel is open.
    internal sealed class QuickDuelPanel : IDisposable
    {
        public event Action CloseRequested;
        private readonly Control root;
        private readonly DuelLink link;
        private readonly Label status;
        private readonly NIntent intent;
        // Presentation-only owner for native intent preview outside a PvE room.
        private readonly Creature previewOwner = new Creature((Player)null, 40, 40);
        private readonly NPopupYesNoButton aim, end, potion;
        private readonly Button[] slots = new Button[5];
        private readonly NCard[] cards = new NCard[5];
        private readonly DuelCard[] shown = new DuelCard[5];
        private readonly int[] shownUpgrade = new int[5];
        private readonly TextureRect[] poisons = new TextureRect[2];
        private readonly Label[] stacks = new Label[2];
        private NCard lastCard;
        private int selected = -1;
        private const string ButtonScene = "res://scenes/ui/abandon_run_yes_button.tscn";

        private static CardModel Model(DuelCard id) => NativeDuelEffects.Model(id);

        public static QuickDuel NewMatch(StartRunLobby lobby)
        {
            var attack = Model(DuelCard.Strike);
            var guard = Model(DuelCard.Defend);
            if (attack.TargetType != TargetType.AnyEnemy || guard.TargetType != TargetType.Self)
                throw new InvalidOperationException("Starter card targeting changed.");
            var rng = new Random(System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue));
            var players = lobby.GeneratePlayers(rng.Next().ToString(System.Globalization.CultureInfo.InvariantCulture));
            var bodies = new NativeDuelEffects(players.Single(p => p.NetId == lobby.NetService.NetId),
                players.Single(p => p.NetId != lobby.NetService.NetId), 40);
            return new QuickDuel(rng, rng.Next(2), 40, (int)attack.DynamicVars.Damage.BaseValue,
                (int)guard.DynamicVars.Block.BaseValue, attack.EnergyCost.Canonical, guard.EnergyCost.Canonical, bodies);
        }

        public QuickDuelPanel(Control screen, DuelLink link, Label template)
        {
            this.link = link;
            root = new ColorRect { Color = new Color(0.07f, 0.06f, 0.05f, 0.97f) };
            screen.AddChild(root);
            root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            status = (Label)template.Duplicate(0);
            root.AddChild(status);
            Place(status, 0.5f, 0.15f, 850, 145);
            status.HorizontalAlignment = HorizontalAlignment.Center;
            status.MouseFilter = Control.MouseFilterEnum.Ignore;
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                var holder = new Button { Flat = true, FocusMode = Control.FocusModeEnum.All };
                root.AddChild(holder);
                Place(holder, 0.19f + i * 0.155f, 0.68f, 190, 265);
                holder.Pressed += () => Choose(slot);
                slots[i] = holder;
            }
            for (int i=0; i<2; i++)
            {
                int owner=i;
                var model=ModelDb.Power<PoisonPower>();
                var icon=new TextureRect {Texture=model.Icon,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize};
                poisons[i]=icon;
                root.AddChild(icon);
                Place(icon,0.73f,0.14f+0.06f*i,32,32);
                var count=(Label)template.Duplicate(0);
                stacks[i]=count;
                icon.AddChild(count);
                count.Position=new Vector2(30,0);
                count.MouseFilter=Control.MouseFilterEnum.Ignore;
                icon.MouseEntered+=()=> NHoverTipSet.CreateAndShow(icon,model.GetDumbHoverTip(
                    owner==0?link.View.Poison:link.View.OpponentPoison));
                icon.MouseExited+=()=>NHoverTipSet.Remove(icon);
            }
            intent = NIntent.Create(0);
            root.AddChild(intent);
            intent.MouseFilter = Control.MouseFilterEnum.Ignore;
            intent.Visible = false;
            aim = ActionButton(0.5f, 0.4f, () =>
            {
                if (selected >= 0) link.Submit(DuelMove.Play, (byte)selected, (byte)(1 - link.Seat));
            });
            aim.SetText("Opponent");
            end = ActionButton(0.83f, 0.91f, () =>
            {
                if (link.View.ChoiceMask == 0) link.Submit(DuelMove.EndTurn,0,0);
                else link.Submit(DuelMove.Choose,HandSelection.Finish,(byte)link.Seat);
            });
            end.SetText("End Turn");
            potion = ActionButton(0.55f, 0.91f, () => link.Submit(DuelMove.Potion, 0, (byte)link.Seat));
            potion.SetText("Block Potion");
            var leave = ActionButton(0.14f, 0.91f, () => CloseRequested?.Invoke());
            leave.SetText("Leave");
            link.Changed += Render;
            Render();
        }

        private static void Place(Control c, float x, float y, int width, int height)
        {
            c.AnchorLeft = c.AnchorRight = x; c.AnchorTop = c.AnchorBottom = y;
            c.OffsetLeft = -width / 2; c.OffsetRight = width / 2;
            c.OffsetTop = -height / 2; c.OffsetBottom = height / 2;
        }

        private NPopupYesNoButton ActionButton(float x, float y, Action action)
        {
            var b = GD.Load<PackedScene>(ButtonScene).Instantiate<NPopupYesNoButton>();
            root.AddChild(b);
            Place(b, x, y, 160, 72);
            b.DisconnectHotkeys();
            b.Released += _ => action();
            return b;
        }

        private void Choose(int slot)
        {
            if (!link.Started || link.View.Active != link.Seat || link.View.Winner >= 0) return;
            if (link.View.ChoiceMask != 0) { link.Submit(DuelMove.Choose,(byte)slot,(byte)link.Seat); return; }
            var id = link.View.Card(slot);
            if (id == DuelCard.Empty) return;
            if (!NativeDuelEffects.TargetsOpponent(Model(id).TargetType))
                link.Submit(DuelMove.Play, (byte)slot, (byte)link.Seat);
            else
            {
                selected = slot;
                aim.SetEnabled(true);
                aim.GrabFocus();
            }
        }

        private static NCard RenderCard(Control parent, DuelCard id, float scale, int upgrades = 0)
        {
            var model = Model(id).ToMutable();
            for (int i = 0; i < upgrades; i++) { model.UpgradeInternal(true); model.FinalizeUpgradeInternal(); }
            var card = NCard.Create(model, ModelVisibility.Visible);
            parent.AddChild(card);
            card.Position = parent.Size / 2;
            card.Scale = Vector2.One * scale;
            card.MouseFilter = Control.MouseFilterEnum.Ignore;
            foreach (var child in card.FindChildren("*", "Control", true, false))
                ((Control)child).MouseFilter = Control.MouseFilterEnum.Ignore;
            card.UpdateVisuals(PileType.None, CardPreviewMode.None);
            return card;
        }

        private void Render()
        {
            selected = -1;
            aim.SetEnabled(false);
            var v = link.View;
            bool turn = link.Started && v.Winner < 0 && v.Active == link.Seat;
            end.SetText(v.ChoiceMask == 0 ? "End Turn" : "Done");
            end.SetEnabled(turn && (v.ChoiceMask == 0 || (v.ChoiceMask & HandSelection.FinishBit) != 0));
            for (int i=0;i<2;i++)
            {
                int amount=i==0?v.Poison:v.OpponentPoison;
                poisons[i].Visible=amount>0;
                stacks[i].Text=amount.ToString();
            }
            potion.Visible = v.Potion;
            potion.SetEnabled(turn && v.Potion);
            intent.Visible = link.Started && v.Winner < 0 && v.Incoming > 0;
            if (intent.Visible)
            {
                AbstractIntent display = new SingleAttackIntent(v.Incoming);
                intent.Position = root.Size * new Vector2(0.68f, 0.37f);
                intent.UpdateIntent(display, Array.Empty<Creature>(), previewOwner);
            }
            status.Text = !link.Started ? "Waiting for opponent to choose Quick Duel" :
                $"{(v.Winner >= 0 ? (v.Winner == link.Seat ? "Victory" : "Defeat") : (turn ? "Your turn" : "Opponent's turn"))}   �   Energy {v.Energy}   Stars {v.Stars}   Strength {v.Strength}\n" +
                $"You   {v.Hp} HP   {v.Block} Block   {v.Incoming} incoming\nOpponent   {v.OpponentHp} HP   {v.OpponentBlock} Block   {v.Outgoing} incoming";
            for (int i = 0; i < slots.Length; i++)
            {
                DuelCard id = link.Started ? v.Card(i) : DuelCard.Empty;
                if (id != shown[i] || v.Upgrade(i) != shownUpgrade[i])
                {
                    shownUpgrade[i] = v.Upgrade(i);
                    if (cards[i] != null) NodePool.Free(cards[i]);
                    cards[i] = id == DuelCard.Empty ? null : RenderCard(slots[i], id, 0.65f, shownUpgrade[i]);
                    shown[i] = id;
                }
                var model = cards[i]?.Model;
                slots[i].Disabled = v.ChoiceMask != 0 ? (v.ChoiceMask & (1 << i)) == 0 : !turn || model == null ||
                    v.Energy < model.EnergyCost.Canonical || v.Stars < model.CanonicalStarCost;
            }
            if (v.ChoiceMask != 0) status.Text = "Choose a card from your hand";
            if (lastCard != null) { NodePool.Free(lastCard); lastCard = null; }
            if (v.Played != DuelCard.Empty)
            {
                lastCard = RenderCard(root, v.Played, 0.48f);
                lastCard.Position = root.Size * new Vector2(0.24f, 0.32f);
                lastCard.Modulate = new Color(1,1,1,0);
                lastCard.CreateTween().TweenProperty(lastCard, "modulate:a", 1f, 0.18);
            }
        }

        public void Dispose()
        {
            link.Changed -= Render;
            if (!GodotObject.IsInstanceValid(root)) return;
            foreach (var card in cards) if (GodotObject.IsInstanceValid(card)) NodePool.Free(card);
            if (GodotObject.IsInstanceValid(lastCard)) NodePool.Free(lastCard);
            root.QueueFree();
        }
    }
}






