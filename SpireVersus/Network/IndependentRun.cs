using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;

namespace SpireVersus.Network
{
    public static class IndependentRun
    {
        // The negotiated lobby owns the real peer ID. The game expects the solo
        // service's identity when looking up the player for local card choices.
        public static Task<RunState> Start(NGame game, Player selection,
            IReadOnlyList<ActModel> acts, IReadOnlyList<ModifierModel> modifiers,
            string seed, GameMode mode, int ascension)
        {
            if (mode != GameMode.Standard && mode != GameMode.Blitz)
                throw new ArgumentOutOfRangeException(nameof(mode));
            if (string.IsNullOrEmpty(seed)) throw new ArgumentException("Missing run seed.");
            var solo = new NetSingleplayerGameService();
            var player = Player.CreateForNewRun(selection.Character, selection.UnlockState, solo.NetId);
            player.ExtraFields.IsPlayingRotatingCharacter = selection.ExtraFields.IsPlayingRotatingCharacter;
            return game.StartNewSingleplayerRun(player, false, acts, modifiers, seed,
                mode, false, ascension, null);
        }
    }
}

