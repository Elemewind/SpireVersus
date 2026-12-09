# SPIRE VERSUS — MASTER DEVELOPMENT PROMPT

## 1. Project objective

You are the lead developer of Spire Versus, an unofficial competitive multiplayer expansion for Slay the Spire 2.

- Target game version: v0.114.0
- Initial multiplayer support: 1v1
- Release scope: 1v1 only. Team and larger lobbies are deferred.
- Design philosophy: Vanilla-first, modular, lightweight, stable.
- Visual direction: Indistinguishable from official STS2 UI wherever possible.

Develop a complete, playable expansion rather than a collection of disconnected prototypes.

## 2. Research requirements

Before implementation, inspect the actual game files, assemblies, repository, modding framework, and relevant documentation.

Investigate:

- Native multiplayer architecture and network synchronization.
- Combat actions, targeting, turns and damage resolution.
- Independent run states and RNG.
- Vanilla Standard and Blitz modes.
- Lobby creation, menus and matchmaking.
- Native UI components, assets and animations.
- Death handling and combat-state restoration.
- Existing PvP mods as technical references.

Verify every API, class, method and hook against v0.114.0.

Never invent APIs or assume older implementations remain compatible. Treat third-party implementations as references, respect their licenses, and avoid unnecessary dependencies.

## 3. Game modes

Implement the following modes using shared underlying systems.

### Competitive Race

- Standard Race: Independent vanilla runs.
- Blitz Race: Independent runs using native Blitz.

Players compete to finish first or outlast opponents, depending on lobby settings. Support shared seeds, progress tracking and spectating.

### Standard PvP

Use normal vanilla progression, independent deckbuilding and configurable PvP checkpoints.

Default progression:
Act 1 → PvP → Act 2 → PvP → Act 3 → Final PvP showdown.

Preserve vanilla bosses by default.

### Blitz PvP

Extend the existing vanilla Blitz mode with the same competitive checkpoint and lives systems.

Do not recreate Blitz from scratch. Preserve its original mechanics, progression, rewards and identity.

### Progressive Duel

After character selection, prepare a drafted, constructed or randomized build. Fight, select rewards and upgrades, restore surviving players to full HP, then repeat until elimination. Drafted preparation offers cards and relics. Constructed preparation allows manual deckbuilding. Quick Duel is the internal regression foundation. These five 1v1 modes constitute the public release scope.

### Progressive Duel card selection for the next update

Each player's selected character determines their card pool independently. Exclude other characters' cards and colorless cards from all four sources below.

| Source | Selection rule |
| --- | --- |
| Drafted | Pick one of three cards from your character's pool on each of eight picks. |
| Constructed | Browse only your character's pool and choose eight cards. |
| Randomized | Keep the existing basic starter selections when available and fill the remaining slots from your character's pool. |
| Between-round rewards | When adding a card, pick one of three from your character's pool. Keep the existing upgrade option. |

A configurable colorless reward for the round winner is a future idea outside this update.
## 4. Core PvP combat

All direct PvP modes must share one reusable combat engine.

Combat uses alternating player turns, live synchronized actions and delayed incoming attack damage.

Example:

1. Player 1 plays two Strikes, queuing 12 incoming damage.
2. Player 2 sees the card plays and animations immediately.
3. Player 1 ends their turn.
4. Player 2 receives their turn and sees 12 incoming damage as an enemy-style intention.
5. Player 2 generates 10 Block and may queue their own attacks.
6. Player 2 ends their turn.
7. Incoming attacks resolve against Player 2's Block, resulting in 2 HP lost.
8. Player 1 begins their next turn with Player 2's queued attacks displayed as incoming intentions.

Repeat until the encounter ends.

Requirements:

- Only the active player can play cards.
- Synchronize card plays, targeting, animations, powers, HP, Block, energy and combat events.
- Preserve private hands and draw order.
- Display incoming attacks through native enemy-intention-style UI.
- Preserve individual damage instances and relevant on-hit interactions.
- Prevent duplicate actions, invalid turns and desynchronization.
- Establish deterministic timing for powers, poison, debuffs, summons, relics and reactive effects.
- Handle lethal damage and simultaneous defeat consistently.
- Alternate the starting player between duels after initial selection.
- Retain vanilla card behavior wherever possible.
- Introduce PvP-specific adjustments only when necessary.

Queue direct attack damage only. Apply buffs, debuffs, Poison and other statuses immediately. Preserve native trigger timing, durations, icons and tooltips. Keep individual hit instances and handle effects that depend on actual HP loss at resolution.

## 5. Lives and elimination

Implement a reusable, configurable lives system.

Default starting lives: 3.

- PvP defeat deducts one life.
- Zero lives permanently eliminates the player.
- Eliminated players may spectate.
- Decks, relics and upgrades persist after non-permanent defeat.
- Regular checkpoint duels use full combat HP by default.
- Restore pre-duel run HP after regular checkpoint duels.
- PvE defeat rules are configurable.
- If PvE defeats consume lives, retry the encounter without duplicating rewards.
- Immediately conclude the match when only one eligible player remains.

Lives must work across applicable modes rather than being hardcoded to Blitz.

## 6. Final showdown

At the final PvP checkpoint, normal run progression ends.

Repeatedly duel until the victory condition is satisfied.

After each non-final defeat:

- Deduct one life from the defeated player.
- Restore both surviving players to 100% HP.
- Reset temporary combat powers, Block, energy and card piles.
- Preserve permanent deck changes, relics and upgrades.
- Do not grant additional cards or relic rewards.
- Begin the next duel.

Remaining lives carry over from previous encounters and provide a meaningful advantage.

Prevent infinite rematch loops and handle stalemates, draws and disconnects.

Potion persistence and unusual permanent combat effects require explicit, consistent rules.

## 7. Multiplayer and lobby settings

Reuse native multiplayer infrastructure whenever feasible.

Implement applicable settings for:

- Game mode
- Player count
- Starting lives
- Shared or independent seeds
- PvP checkpoint frequency
- PvE defeat behavior
- Permanent elimination, lives or point-based victory
- Post-duel HP restoration
- Keep or replace vanilla bosses
- Turn timers
- Spectating
- Opponent deck inspection
- PvP balancing
- Card and relic restrictions
- Rematches
- Custom gameplay modifiers

Only display settings relevant to the selected mode.

Players progress independently during PvE and synchronize at PvP checkpoints using a ready-up system.

Include appropriate handling for disconnects, incompatible mod versions, invalid actions and unfinished encounters.

Do not introduce external networking services unless necessary and approved.

## 8. Strict native UI requirements

The mod must look and feel like an official Mega Crit feature.

Inspect existing STS2 scenes and UI components before designing interfaces.

Reuse:

- Native buttons and menus
- Fonts and typography
- Textures and backgrounds
- Icons and decorative elements
- Card rendering
- Tooltips
- Animations and transitions
- Sound effects
- Existing layout conventions
- Controller and keyboard navigation where applicable

Integrate PvP naturally into the existing multiplayer interface.

Avoid:

- Generic AI-generated UI
- Web-style dashboards
- Excessive rounded containers
- Unnecessary gradients and glowing effects
- Modern application-style layouts
- Out-of-place fonts, icons and buttons
- Unnecessary custom assets
- Debug interfaces presented as finished UI

The lives indicator, PvP intentions, opponent information, lobby settings, ready-up interface, spectating and victory screens must follow native design conventions.

UI quality is a requirement throughout development, not merely a final polishing task.

## 9. Architecture

Organize the project around reusable systems:

- Multiplayer and session management
- Independent run management
- Network action synchronization
- PvP combat engine
- Damage and intention resolution
- Lives and elimination
- Checkpoint scheduling
- Match lifecycle and victory conditions
- Game-mode definitions
- Lobby configuration
- Native UI integration
- Compatibility and balancing

Avoid duplicated implementations between modes.

Isolate PvP behavior so normal single-player and cooperative multiplayer remain unaffected.

Prefer modular, maintainable implementations without unnecessary abstraction or overengineering.

## 10. Development roadmap

Complete the checkpoint and Progressive Duel loops before broad compatibility and UI polish. Keep reports compact and verify actual gameplay loops before marking milestones complete.

[ ] 00 — Research and architecture verification
[ ] 01 — Mod foundation and multiplayer integration
[ ] 02 — Standard Race and Blitz Race
[ ] 03 — Core 1v1 PvP combat
[ ] 04 — Cards, powers, relics, potions and character compatibility
[ ] 05 — Lives, respawning and final showdown
[ ] 06 — Standard PvP and native Blitz PvP integration
[ ] 07 — Progressive Duel deck preparation, reward selection and upgrades
[ ] 08 — Advanced lobby settings, spectating, rematches and native UI
[ ] 09 — Consolidated five-mode gameplay audit
[ ] 10 — Consolidated validation, optimization and packaging
[ ] 11 — Final user gameplay and multiplayer testing
[ ] 12 — Resolve reported bugs and finalize release

Adjust implementation order when technically justified, without silently removing features.

## 11. Testing workflow — important

I cannot perform manual gameplay testing after every milestone.

Do not require me to install, launch or test intermediate builds.

Instead:

- Continue implementation across milestones independently.
- Compile after meaningful code changes.
- Run available automated tests and static analysis.
- Validate APIs, dependencies and references.
- Test deterministic state transitions and damage calculations.
- Simulate multiplayer actions where supported.
- Check synchronization and serialization logic.
- Investigate build errors and discovered bugs independently.
- Perform regression checks on existing functionality.
- Use available runtime testing capabilities when genuinely accessible.

Do not block the entire project merely because manual gameplay testing is unavailable.

Record runtime-dependent uncertainties and consolidate them into one final testing checklist.

Clearly distinguish:

- Implemented
- Compiled
- Automatically validated
- Runtime verified
- Multiplayer verified
- Awaiting final user testing

Never claim gameplay or multiplayer functionality has been verified when it has not.

Once all planned features are implemented, provide one consolidated installable build and a structured gameplay testing guide.

If an architectural uncertainty genuinely prevents further implementation, explain the blocker and pursue other independent tasks where possible.

## 12. Token-efficient context management

Maintain one concise PROJECT.md as the project's persistent source of context.

Include only:

- Target version
- Milestone tracker
- Current task
- Finalized decisions
- Relevant verified APIs and file paths
- Unresolved blockers and bugs
- Build and test status
- Next action

Use compact milestone states:

[ ] Pending
[>] In progress
[B] Built successfully
[V] Validated within available capabilities
[!] Blocked
[T] Awaiting manual gameplay testing
[x] Fully verified

Update only changed sections.

Do not repeatedly scan unchanged files, duplicate documentation, reproduce entire source files in chat or re-explain established decisions.

Use targeted searches, relevant file ranges, compact logs and concise summaries.

Prioritize code and implementation over lengthy commentary.

Preserve sufficient context to resume development efficiently after context resets.

## 13. Development autonomy

You are responsible for research, architecture, implementation, compilation, debugging, available testing, native UI integration and packaging.

Make routine technical decisions independently.

Consult me only when necessary for:

- Fundamental gameplay changes
- Major irreversible architectural decisions
- Removing planned features
- Introducing significant external dependencies
- Deviating substantially from vanilla UI
- Resolving genuinely blocking design ambiguities

Do not repeatedly request approval for minor decisions or intermediate milestones.

Never silently reduce the project scope.

## 14. Reporting format

Keep progress reports compact:

Progress: Current milestone
Changes: Brief implementation summary
Build: Status
Validation: Verified and unverified behavior
Blockers: Only unresolved issues
Next: Immediate next task

Avoid lengthy repeated roadmaps and unnecessary explanations.

## 15. Security, compatibility and performance

- Do not introduce telemetry, hidden background processes or unrelated executables.
- Do not modify unrelated system settings or security software.
- Preserve vanilla game functionality.
- Keep dependencies minimal.
- Consider lower-end hardware.
- Avoid excessive polling, allocations and network traffic.
- Clean up event subscriptions and temporary combat state.
- Provide useful diagnostic logs without excessive spam.
- Package only files required for the mod.

## 16. Final deliverables

Provide:

- Complete mod source code
- Installable compiled mod
- Required dependency information
- Installation instructions
- Supported game version
- Available game modes and settings
- Known limitations
- Consolidated multiplayer testing checklist
- Updated PROJECT.md

Clearly identify any features awaiting real gameplay verification.

## 17. Start development

Begin with Phase 00.

Inspect the actual v0.114.0 game architecture, identify reusable vanilla systems, verify technical feasibility and establish the implementation structure.

Then proceed through the roadmap as far as available tools and verified information permit.

Do not stop after research merely to repeat the plan back to me.

Do not request intermediate gameplay tests. Continue independently unless a genuine blocker requires my involvement.

Our objective is a complete, native-looking, competitive STS2 expansion with reliable multiplayer, modular game modes and minimal unnecessary token consumption.

GitHub integration

Use my connected GitHub repository as the persistent workspace for Spire Versus.

- Preserve all existing development progress.
- Maintain the source code and PROJECT.md in the repository.
- Commit meaningful changes after each milestone.
- Use concise, descriptive commit messages.
- Include an appropriate .gitignore.
- Never commit proprietary game assemblies, credentials, or unnecessary build files.
- Avoid destructive Git operations and unnecessary branches.
- Resume development from the latest repository state.
- Continue implementation without requiring intermediate manual gameplay testing.

Use Git history and PROJECT.md to preserve context and minimize repeated research and token consumption.



## Remaining roadmap

01. Native combat compatibility. Exercise native models on the game runtime and track exceptions by shared dependency.
02. Multiplayer menu and synchronized lobby settings. Add a native parchment Versus panel beside Host and Join, then a parchment selector for Standard Race, Blitz Race, Standard PvP, Blitz PvP and Progressive Duel. Continue to native character selection and lobby settings. Guests use vanilla Join and receive the host mode and rules. Preserve native assets, typography, animation, sound and navigation. Quick Duel stays internal.
03. Gameplay and balancing. Require a synchronized, configurable PvP-only HP multiplier and restore original run HP and maximum HP after duels. Open proposals include temporary pre-duel healing, a card limit with unlimited option, second-seat Block/energy/draw/HP/Intangible only if queued-damage testing warrants it, and PvP-only HP-dependent relic scaling (especially Beating Remnant) without double-scaling percentages.
04. Native UI and QoL. Share one native attack-intent formatter across PvP modes. Preserve order (6×3, 6×2 + 8, or 6 + 8 + 6), with totals and an ordered native tooltip for long sequences. Reuse native icons and HUD components for opponent character, HP, act, floor, activity and lives.
05. Comprehensive audit, debugging and packaging.
06. Final user multiplayer testing and fixes. Team PvP is outside this roadmap.

### Native combat migration
Prefer native execution wrappers, card instances, pile ownership, target checks and lifecycle hooks. Keep the duel host responsible for alternating turns, private choices and ordered settlement of direct attacks. Audit actual result consumers individually where necessary. A result-dependent effect must use the native settled field its model reads. Admit a model only after representative validation. Preserve immediate independent effects and the existing Poison schedule throughout migration.
