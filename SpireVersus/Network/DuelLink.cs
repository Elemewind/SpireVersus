using System;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using SpireVersus.Combat;

namespace SpireVersus.Network
{
    public sealed class DuelLink : IDisposable
    {
        private readonly INetGameService service;
        private readonly ulong peer;
        private readonly QuickDuel game;
        private ulong session, clientNonce;
        private bool disposed;
        public int Seat => game == null ? 1 : 0;
        public bool Started { get; private set; }
        public DuelView View { get; private set; }
        public event Action Changed;
        public event Action PeerLeft;
        private bool leaving;
        private readonly ulong expectedNonce;

        public DuelLink(INetGameService service, ulong peer, ulong nonce, QuickDuel hostGame, ulong expectedNonce = 0)
        {
            bool host = service.Type == NetGameType.Host;
            if (nonce == 0 || service.NetId == peer || host != (hostGame != null) ||
                (!host && service.Type != NetGameType.Client)) throw new ArgumentException();
            this.service = service;
            this.peer = peer;
            this.expectedNonce = expectedNonce;
            game = hostGame;
            if (host) session = nonce;
            else clientNonce = nonce;
            service.RegisterMessageHandler<DuelRequest>(ReceiveRequest);
            service.RegisterMessageHandler<DuelView>(ReceiveView);
        }

        public void Join()
        {
            if (disposed || Seat != 1 || Started) return;
            service.SendMessage(new DuelRequest { Move = DuelMove.Join, ClientNonce = clientNonce }, peer);
        }

        public void Submit(DuelMove move, byte slot, byte target)
        {
            if (!Started || disposed || View.Active != Seat || View.Winner >= 0 ||
                move == DuelMove.Join) return;
            var request = new DuelRequest { Session = session, ClientNonce = clientNonce,
                Sequence = View.Sequence, Move = move, Slot = slot, Target = target };
            if (Seat == 0) Apply(0, request);
            else service.SendMessage(request, peer);
        }

        private void ReceiveRequest(DuelRequest request, ulong sender)
        {
            if (disposed || sender != peer) return;
            if (request.Move == DuelMove.Leave)
            {
                if (clientNonce != 0 && request.ClientNonce == clientNonce &&
                    (request.Session == session || (Seat == 0 && request.Session == 0)))
                {
                    leaving = true;
                    PeerLeft?.Invoke();
                }
                return;
            }
            if (game == null) return;
            if (request.Move == DuelMove.Join)
            {
                if (request.Session != 0 || request.ClientNonce == 0 || (expectedNonce != 0 && request.ClientNonce != expectedNonce) || Started) return;
                clientNonce = request.ClientNonce;
                Started = true;
                Publish(-1, DuelCard.Empty);
                return;
            }
            if (Started && request.Session == session && request.ClientNonce == clientNonce)
                Apply(1, request);
        }

        private void Apply(int seat, DuelRequest r)
        {
            DuelCard played = r.Move == DuelMove.Play && r.Slot < 5 ? game.Card(seat, r.Slot) : DuelCard.Empty;
            if (game.Apply(seat, r.Sequence, r.Move, r.Slot, r.Target)) Publish(seat, played);
        }

        private DuelView Snapshot(int seat, int actor, DuelCard played)
        {
            var view = new DuelView { Session = session, ClientNonce = clientNonce, Sequence = game.Sequence, ChoiceMask = (byte)game.ChoiceMask(seat),
                Active = game.Active, Winner = game.Winner, Actor = actor, Played = played,
                Hp = game.Hp(seat), OpponentHp = game.Hp(1-seat), Block = game.Block(seat),
                OpponentBlock = game.Block(1-seat), Incoming = game.Incoming(seat), Outgoing = game.Incoming(1-seat),
                Potion = game.HasPotion(seat), Stars = game.Stars(seat), Strength = game.Strength(seat),
                Poison = game.Poison(seat), OpponentPoison = game.Poison(1-seat), Energy = game.Energy };
            for (int i = 0; i < 5; i++)
            {
                view.Hand |= (ulong)game.Card(seat,i) << (i*8);
                view.Upgrades |= (uint)Math.Min(15,game.Upgrade(seat,i)) << (i*4);
            }
            return view;
        }

        private void Publish(int actor, DuelCard played)
        {
            View = Snapshot(0, actor, played);
            service.SendMessage(Snapshot(1, actor, played), peer);
            Changed?.Invoke();
        }

        private void ReceiveView(DuelView v, ulong sender)
        {
            if (disposed || Seat != 1 || sender != peer || v.Session == 0 || v.ClientNonce != clientNonce) return;
            if (Started ? v.Session != session || v.Sequence <= View.Sequence : v.Sequence != 0) return;
            session = v.Session;
            Started = true;
            View = v;
            Changed?.Invoke();
        }

        public void Leave()
        {
            if (!disposed && !leaving && clientNonce != 0 && service.IsConnected)
            {
                leaving = true;
                service.SendMessage(new DuelRequest { Move = DuelMove.Leave,
                    Session = session, ClientNonce = clientNonce }, peer);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            game?.Abort();
            service.UnregisterMessageHandler<DuelRequest>(ReceiveRequest);
            service.UnregisterMessageHandler<DuelView>(ReceiveView);
        }
    }
}




