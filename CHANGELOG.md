# Spire Versus changelog

Development milestones in reverse chronological order. Detailed test results and playtest findings are recorded in [PROGRESS.md](PROGRESS.md).

> **Historical status:** Versions 0.1.0–0.3.x are reconstructed development milestones, not verified release tags. Version 0.4.0 is a confirmed historical package according to the maintainer's records. Historical game-mode names and scope reflect their respective milestones, not necessarily the current game modes. Earlier implementation details and regression results have not been independently reverified for this documentation update.

## Version overview

| Version | Player-facing changes / development milestones |
| --- | --- |
| [1.0.0](#100--first-release) | First release with native STS2 artwork, including Sword Boomerang for Blitz PvP. |
| [0.7.0](#070--foundation-and-recovery) | Paired recovery, race objectives, shared seeds and STS2 v0.115.0 support. Protocol 11. |
| [0.6.2](#062--pvp-power-timing-and-duel-fixes) | Corrected PvP power expiration, repaired Go for the Eyes play action, and made Progressive Duel preparation a shared host setting. Protocol 9. |
| [0.6.1](#061--mode-setup-and-interface-refinements) | Refined mode setup controls, Direct IP, match details, results layouts, and the settings arrow border. |
| [0.6.0](#060--match-rules-presets-and-rematches) | Added configurable lives, act checkpoints, PvP modifiers, presets, and mutual-consent rematches. Protocol 8. |
| [0.5.5](#055--combat-cleanup-and-race-statistics) | Corrected combat-room cleanup, bounded checkpoint acknowledgments, preserved terminal race statistics, and adjusted preparation focus. |
| [0.5.4](#054--native-results-direct-ip-and-card-pools) | Added native-styled results, revised Windows Direct IP, and excluded cooperative-only cards from Progressive Duel. |
| [0.5.3](#053--match-hud-and-mode-screens) | Added compact HUD, expandable match information, illustrated mode screens, and Windows Direct IP entry. |
| [0.5.2](#052-experimental--duel-completion-character-pools-and-hud) | Fixed lethal turn cleanup, introduced character-specific duel preparation, and improved HUD and skin facing. Protocol 7. |
| [0.5.1](#051-experimental--native-pvp-with-acquired-and-constructed-decks) | Integrated native PvP series and constructed deck pools. Protocol 6. |
| [0.5.0](#050-experimental--native-two-player-combat-proof) | Demonstrated native two-player combat and fixed independent-run lifecycle. Protocol 5. |
| [0.4.4](#044-experimental--illustrated-mode-cards-and-match-setup) | Added illustrated mode cards, match configuration, and negotiated join flow. |
| [0.4.3](#043-experimental--dedicated-ui-and-lan-routing) | Added dedicated setup UI and direct Steam/LAN routing. |
| [0.4.2](#042-experimental--optional-windows-lan-host) | Added optional Windows LAN hosting for desktop and Android. |
| [0.4.1](#milestone-1--041--startup-recovery) | Recovered startup with Harmony hook and safe initialization fixes. |
| [0.4.0](#040--experimental-playable-build) | First experimental playable package for STS2 v0.114.0 (historical package). |
| [0.3.x](#03x--native-combat-integration) | Native card, damage, Block, pile, energy, choice, and private combat integration (reconstructed). |
| [0.3.0](#030--competitive-game-modes) | Defined the original five competitive modes and Progressive Duel (reconstructed). |
| [0.2.0](#020--duel-system-development) | Developed initial duel framework and internal Quick Duel testing (reconstructed). |
| [0.1.0](#010--initial-multiplayer-foundation) | Established multiplayer architecture and independent player runs (reconstructed). |

## 1.0.0 — First release

- Swapped all six portraits to original Slay the Spire 2 artwork loaded from the installed game. Blitz PvP uses Sword Boomerang.
- Targets STS2 v0.115.0 public-beta (5b7e59a8) with protocol 11. Use the same package on both devices. Live device verification is listed in the packaged checklist.

## 0.7.0 — Foundation and recovery

- Added paired checkpoints, Save & Quit, saved match selection and Turn 1 duel recovery across five modes.
- Added Classic, Act Sprint, Survival and Timed Progression race objectives, shared seeds, duel starter and round-limit settings, and Progressive deck and reward options.
- Ported startup to v0.115.0. Moved its presets to native ModStorage.

## 0.6.2 — PvP power timing and duel fixes

Corrected PvP power expiration, fixed the stuck Go for the Eyes preview by repairing its play action, and made Progressive Duel preparation a shared host setting. Both peers use protocol 9.

## 0.6.1 — Mode setup and interface refinements

Refined all five mode setup screens with arrow steppers, act checkboxes, collapsible modifiers and fixed footer actions. Improved Direct IP, match details and results layouts. Fixed the clipped gold border on the right settings arrow.

## 0.6.0 — Match rules, presets, and rematches

Added configurable lives and act checkpoints, PvP modifiers, per-mode settings, named presets and mutual-consent rematches. Protocol 8 negotiates the host rules.

## 0.5.5 — Combat cleanup and race statistics

Corrected outgoing combat-room cleanup, bounded checkpoint acknowledgments, preserved terminal race statistics and adjusted preparation focus.

## 0.5.4 — Native results, Direct IP, and card pools

Added native-styled results, revised the Windows Direct IP dialog and excluded cooperative-only cards from Progressive Duel preparation and rewards.

## 0.5.3 — Match HUD and mode screens

Added the compact upper-right HUD, expandable match information, illustrated mode screens and a Windows Direct IP entry point.

## 0.5.2 experimental — Duel completion, character pools, and HUD

- **Lethal Poison / Turn-Loop Fix:** `NativeDuel.CheckOutcome` now invokes the native turn state's `Cancel` once before scheduling the result so lethal Poison (and other turn-start deaths) stops the outer `IsLive` combat loop and releases pending turn waits instead of repeating enemy-turn start/end checksums.
- **Progressive Duel:** Drafted, Constructed, Randomized, and between-round add-card offers use each participant's character pool (Drafted offers 3 choices per pick; Randomized keeps basic Attack/Skill when available; final targeted-card rule remains).
- **HUD & Skins:** Top-right match panel displays duel number, numerical lives, and active native participant's turn (including extra turns); Starter fight shows a single-fight caption and turn indicator. Opponent visuals are mirrored once at the visual parent so replacement bodies/skins inherit facing.
- **Protocol:** Bumped to Protocol 7 (both peers require 0.5.2).

## 0.5.1 experimental — Native PvP with acquired and constructed decks

- **Native PvP Pipeline:** Normal PvP paths switched to `NativeSeries`, `ArenaRun`, and `NativeDuel` (exchanging serialized character builds, verifying host-first build hashes before room entry, and agreeing on winners before advancing lives). Temporary native multiplayer runs use fresh duel HP while keeping the independent run in memory; `ArenaService` scopes registrations per round.
- **Constructed Pool:** Enumerates vanilla pools (excluding `Deprecated`) without a per-card compatibility list; drafts, random picks, and rewards use native character and colorless reward generation.
- **Protocol:** Bumped to Protocol 6.

## 0.5.0 experimental — Native two-player combat proof

- **Native Duel Proof (`Integration/NativeDuel.cs`):** Added **Progressive Duel → Host native duel** using the real two-player lobby, native multiplayer run, and first room transition (with run saving disabled). Uses vanilla action queues, card execution, piles, costs, damage, Block, animation, and checksums for a single starter-build fight.
- **Independent-Run Lifecycle:** Captures the scene tree from `NGame` before embark and installs handlers before releasing buffered messages (fixing the Standard/Blitz disposed-screen crash).
- **Protocol:** Bumped to Protocol 5 (51 hooks verified in startup).

## 0.4.4 experimental — Illustrated mode cards and match setup

- **Multiplayer Entry & Mode Cards:** Title menu kept vanilla; **Multiplayer** adds **Spire Versus** beside Host and Join, opening five illustrated native mode cards (`Integration/VersusArtwork.cs`, wrapping/scrolling at narrower widths).
- **Configuration & Lobby Caption:** Each mode card opens a configuration screen with its portrait, detailed rules, applicable PvP/deck-prep settings, Steam/LAN selection, Back, and Create Lobby. Fixed the 0.4.3 white-rectangle background issue using a 50% black tint and native cream/gold text; character lobby adds an outlined match caption below the heading.
- **Join Flow:** Guests join via **Multiplayer → Join** (with Windows Direct IP in the native Join screen) and receive host settings via negotiation.

## 0.4.3 experimental — Dedicated UI and LAN routing

- **Dedicated Submenu & Styling:** Replaced the five hijacked vanilla Host buttons with a dedicated setup screen using native settings tabs, Back, loading overlay, Spectral/Kreon fonts, and character-selection panel texture.
- **LAN Routing Fix:** Wired **Create Lobby** directly to the selected transport (Steam default, or native ENet host on UDP 33771) with transport retained across mode changes and error handling that stays in setup if LAN bind fails. (34 hooks verified in startup.)

## 0.4.2 experimental — Optional Windows LAN host

- **Windows LAN Host:** Added an unchecked LAN option to the Windows Versus mode selector that starts `NetHostGameService` on UDP 33771 with `PeerVersionInfo.LocalDefault()` and uses the game's native handshake (`ENetClientConnectionInitializer` / host ID 1) for Android/desktop LAN play without patching Steam or vanilla Host/Join. (43 hooks verified in startup.)

## Milestone 1 / 0.4.1 — Startup recovery

- **Harmony Hook Fix:** Fixed the startup crash where `NMultiplayerSubmenu.OnSubmenuOpened` (declared on base `NSubmenu`) was rejected by Harmony by switching the reset hook to `NMultiplayerSubmenu.OnSubmenuShown()`.
- **Safe Initialization:** Resolved all declared hook targets/callbacks before patching, added owner-scoped rollback on failure, and ensured idempotent single-time installation (43 hooks verified on `.NET 9.0.7`).

## 0.4.0 — Experimental Playable Build

**Release period:** November 30 – December 1, 2026  
**Status:** Confirmed historical package

### Overview

Packaged the initial experimental playable Spire Versus build after substantial multiplayer and native combat integration work.

### Build Information

- Target game version: Slay the Spire 2 v0.114.0
- Target commit: `a7b9a9c0`
- Package: `SpireVersus-0.4.0.zip`

### Included Systems

- Five public multiplayer game modes.
- Standard and Blitz race concepts.
- Standard and Blitz PvP concepts.
- Progressive Duel.
- Independent player run architecture.
- Host-authoritative multiplayer coordination.
- Private combat state management.
- Initial native card and combat compatibility.
- Internal Quick Duel testing mode.

### Native Compatibility

Verified integration work included:

- Native damage and Block.
- Card pile interactions.
- Card draws during effect resolution.
- Energy and choice handling.
- Native combat card instance reuse.
- Initial potion and relic interactions.

### Regression Testing

Reported test coverage:

- Approximately 40 base/upgraded card cases.
- Three listed potion cases.
- 41 NativeEffects hooks.
- DuelRules and RaceLink testing.
- Quick Duel regression testing.

### Known Limitations

- Not all vanilla cards were supported or verified.
- Not all upgrades and card interactions were verified.
- Potion compatibility remained limited.
- Advanced native mechanics required further integration.
- Live multiplayer validation was still required.
- Some UI implementation claims required package-level verification.

### Development Significance

v0.4.0 established the first experimental playable package and became the foundation for subsequent compatibility, multiplayer, and gameplay improvements.

## 0.3.x — Native Combat Integration

**Status:** Reconstructed development milestone

### Overview

Focused on integrating native Slay the Spire 2 combat mechanics into multiplayer encounters.

The primary objective was to reuse vanilla game behavior rather than recreate every card and effect through custom implementations.

### Native Card Integration

- Integrated initial native card interactions.
- Expanded beyond basic Strike and Defend.
- Added support for additional native cards and relic interactions.
- Began incorporating potion behavior.

Related commit:

- `2aed761` — Native Strike, Defend, Twin Strike, Vajra, Block Potion, and Regent-related content.

### Native Damage and Block

Implemented native damage and Block handling.

Verified examples included:

- Iron Wave.
- Sword Boomerang.
- Footwork.
- Inflame.
- Oddly Smooth Stone.

Reported regression coverage included approximately 40 base and upgraded card cases.

Related commit:

- `076a4b1` — Native damage and Block integration.

### Card Pile Integration

Expanded native card movement and pile handling.

Related commit:

- `9ad899a` — Card pile integration.

### In-Effect Card Draws

Extended card draw handling to account for draws triggered during card-effect resolution.

Related commit:

- `ecb5fda` — In-effect card draws.

### Choices and Energy

Expanded combat integration to handle native card choices and energy-related interactions.

Related commit:

- `ddae1d30` — Choices and energy integration.

### Native Damage Settlement

Implemented native damage settlement for multiplayer combat interactions.

Related commit:

- `2d717a2` — Native damage settlement.

### Native Card Instance Reuse

Improved compatibility by reusing actual native combat card instances rather than relying exclusively on simplified representations.

Related commit:

- `1fc0cfc` — Native combat card instance reuse.

### Private Combat Manager

Introduced a private combat manager to improve player combat isolation.

Related commit:

- `2d20f8e` — Private combat manager.

### Combat Rules

Established the following PvP behavior:

- Direct attack damage is queued for competitive encounters.
- Status effects are applied immediately.
- Native power timing is preserved.
- Native combat icons and behavior are retained wherever supported.

## 0.3.0 — Competitive Game Modes

**Status:** Reconstructed milestone

### Overview

Expanded Spire Versus from a basic multiplayer duel concept into a collection of competitive game modes.

### Public Game Modes

The project eventually established five public modes:

1. Standard Race
2. Blitz Race
3. Standard PvP
4. Blitz PvP
5. Progressive Duel

### Progressive Duel

Introduced a progression-based duel concept involving:

- Consecutive competitive encounters.
- Between-round rewards.
- Drafted starting configurations.
- Constructed starting configurations.
- Random starting configurations.
- Health recovery between battles.
- Elimination through limited lives.

### Mode Scope

The final public scope excluded:

- Boss Rush.
- Chaos as a separate public mode.
- Mirror Duel.
- Team PvP.

Quick Duel was retained exclusively for internal testing.

### Architectural Requirements

- Independent player runs.
- Host-authoritative match coordination.
- Private player hands.
- Synchronized competitive settings.
- Isolated combat sessions.

### Related Commit

- `8c2519f` — Five public modes and Progressive Duel specification.

## 0.2.0 — Duel System Development

**Status:** Reconstructed milestone

### Overview

Expanded the multiplayer foundation toward actual competitive encounters between two players.

### Development Goals

- Develop the initial duel framework.
- Establish independent player combat sessions.
- Introduce host-authoritative coordination.
- Begin handling multiplayer combat events.
- Establish private player information boundaries.

### Combat Development

- Initial Strike and Defend interaction experiments.
- Basic duel encounter structure.
- Initial combat-state synchronization.
- Exploration of isolated player combat execution.

### Internal Testing

Introduced the direction that eventually became Quick Duel, an internal testing environment for validating combat interactions without requiring complete multiplayer runs.

### Notes

Quick Duel would later remain an internal regression mode rather than becoming one of the five public game modes.

## 0.1.0 — Initial Multiplayer Foundation

**Status:** Reconstructed milestone

### Overview

Established the initial direction and architectural foundation of Spire Versus, a competitive multiplayer modification for Slay the Spire 2.

### Development Goals

- Establish Spire Versus as a separate project within ShatteredSpire.
- Explore multiplayer connectivity and lobby architecture.
- Establish the foundation for host-authoritative match coordination.
- Design independent player runs and isolated gameplay states.
- Begin developing a framework for competitive encounters.

### Architectural Direction

- Separate player progression and combat state.
- Avoid sharing character and run data between competitors.
- Establish a foundation for synchronized multiplayer events.
- Keep multiplayer functionality separate from normal single-player gameplay.

### Notes

This milestone represents the reconstructed initial project foundation. Exact implementation details and original release contents remain unverified.

## Historical Notes

The v0.1.0–v0.3.x assignments are reconstructed development milestones, not confirmed historical releases.

The recovered commits establish implementation work but do not independently establish the exact version in which each feature was introduced.

Preserve these entries as provisional history until the original Git commits, release archives, and AntiGravity records can establish their exact chronology.

**Marsh** is the creator and maintainer.
