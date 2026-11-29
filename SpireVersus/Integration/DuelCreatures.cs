using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.ValueProps;
using SpireVersus.Combat;

namespace SpireVersus.Integration
{
    // Only the two starter cards enter this path. Other damage sources retain
    // their normal timing in the game. Each queued hit reaches the defender once.
    internal sealed class DuelCreatures : IDuelCreatures
    {
        private readonly Creature[] bodies;
        private readonly ValueProp strikeProps;
        public DuelCreatures(Player host, Player client, int health, ValueProp strikeProps)
        {
            bodies = new[] { new Creature(host, health, health), new Creature(client, health, health) };
            this.strikeProps = strikeProps;
        }

        public int Block(int seat) => bodies[seat].Block;
        public void BeginTurn(int seat) => bodies[seat].LoseBlockInternal(bodies[seat].Block);
        public void GainBlock(int seat, int amount) => bodies[seat].GainBlockInternal(amount);
        public int ResolveHit(int seat, IncomingHit hit)
        {
            Creature defender = bodies[seat];
            decimal blocked = defender.DamageBlockInternal(hit.Amount, strikeProps, false);
            defender.LoseHpInternal(hit.Amount - blocked, false);
            return defender.CurrentHp;
        }
    }
}
