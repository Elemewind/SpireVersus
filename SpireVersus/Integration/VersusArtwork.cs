using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace SpireVersus.Integration
{
    internal enum VersusArt { Multiplayer, StandardRace, BlitzRace, StandardPvp, BlitzPvp, ProgressiveDuel }

    internal static class VersusArtwork
    {
        // Each slot is independent. Only the texture changes when final art is available.
        internal static string ResourcePath(VersusArt slot) => slot switch
        {
            VersusArt.Multiplayer => "res://images/ui/main_menu/submenu_host.png",
            VersusArt.StandardRace => "res://images/ui/main_menu/submenu_standard.png",
            VersusArt.BlitzRace => "res://images/ui/main_menu/submenu_blitz.png",
            VersusArt.StandardPvp => "res://images/ui/main_menu/submenu_dread.png",
            VersusArt.BlitzPvp => "res://images/ui/main_menu/submenu_daily.png",
            VersusArt.ProgressiveDuel => "res://images/ui/main_menu/submenu_custom.png",
            _ => "res://images/ui/main_menu/submenu_unknown.png"
        };

        internal static void Apply(NSubmenuPortrait portrait, VersusArt slot)
        {
            var path = ResourcePath(slot);
            if (!ResourceLoader.Exists(path)) path = "res://images/ui/main_menu/submenu_unknown.png";
            portrait.Texture = GD.Load<Texture2D>(path);
        }
    }
}
