# Replace Spire Versus illustrations

All six slots currently borrow images from the installed game. The mod does not distribute those images. Change the relevant resource path in `Integration/VersusArtwork.cs` to replace one slot. The mode card and its configuration screen share that mode's illustration.

| Slot | Temporary texture |
| --- | --- |
| Multiplayer → Spire Versus | `res://images/ui/main_menu/submenu_host.png` |
| Standard Race | `res://images/ui/main_menu/submenu_standard.png` |
| Blitz Race | `res://images/ui/main_menu/submenu_blitz.png` |
| Standard PvP | `res://images/ui/main_menu/submenu_dread.png` |
| Blitz PvP | `res://images/ui/main_menu/submenu_daily.png` |
| Progressive Duel | `res://images/ui/main_menu/submenu_custom.png` |

Use a landscape **378 × 288 px** PNG, or a larger PNG at the same **21:16** ratio. Those are the dimensions of the six temporary textures in v0.114.0. The native frame displays the image at **252 × 192** game units and crops to fill. Leave decorative borders and lettering out of the image because the game supplies the frame and draws the text separately.

For original art, import each PNG under a unique mod resource path such as `res://spire_versus/art/standard_race.png`. Export the imported textures in the Spire Versus Godot resource pack, enable `has_pck` in the manifest and include the pack in packaging. Point only the intended slot at the new path, rebuild, and check that card and its configuration view. The card and portrait scene code can stay as it is.
