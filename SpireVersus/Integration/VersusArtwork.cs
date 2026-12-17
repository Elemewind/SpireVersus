using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace SpireVersus.Integration
{
    internal enum VersusArt { Multiplayer, StandardRace, BlitzRace, StandardPvp, BlitzPvp, ProgressiveDuel }

    internal static class VersusArtwork
    {
        internal static string ResourcePath(VersusArt slot) => slot switch
        {
            VersusArt.Multiplayer => "res://images/ui/main_menu/submenu_custom.png",
            VersusArt.StandardRace => "res://images/ui/main_menu/submenu_standard.png",
            VersusArt.BlitzRace => "res://images/ui/main_menu/submenu_blitz.png",
            VersusArt.StandardPvp => "res://images/packed/card_portraits/ironclad/fight_me.png",
            VersusArt.BlitzPvp => "res://images/packed/card_portraits/ironclad/sword_boomerang.png",
            VersusArt.ProgressiveDuel => "res://images/ui/main_menu/submenu_compendium_card_library.png",
            _ => throw new System.ArgumentOutOfRangeException(nameof(slot))
        };

        internal static void Apply(NSubmenuPortrait portrait, VersusArt slot)
        {
            string path = ResourcePath(slot);
            if (!ResourceLoader.Exists(path))
            {
                GD.PushWarning($"[Spire Versus] Vanilla portrait missing: {path}");
                path = ResourcePath(VersusArt.StandardRace);
            }

            portrait.Texture = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
        }
    }
}
