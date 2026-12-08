# SNOW vision (James's words, copied verbatim from the studio brief)

## 2. The game

**Pitch:** You start with your fists and $200. Your best friend puts you on with a little coke. You climb from corner crook to kingpin in a sunny cartoon beach town where the cops are always watching.

First person, single player for now. The feel is the business loop of *Schedule I* plus the wanted-level chaos of *GTA*, but **SNOW has its own identity**: Bayview, chunky pastel characters, and product hidden in Snowcap Cola six-packs. Never copy names, characters, maps, UI, missions or art from those games.

### The climb

| Stage | You are | You get | What pushes you on |
|---|---|---|---|
| 1. Crook | Alone, fists, $200, a motel room | Dex fronts your first bag; street sales | Pay Dex back, get known |
| 2. Corner | A dealer with regulars | Trusted customers, better product, first gun | More orders than you can carry |
| 3. Crew | A boss with dealers | Hired dealers, cars, territory | Heat rises with every dealer |
| 4. Warehouse | An operator | Warehouse, packers, guards, upgrades | Police raids, forced moves |
| 5. Factory | A supplier | Factory, production lines, drivers, managers | Rivals, big shipments, payroll |
| 6. Kingpin | Running Bayview | Several sites, casino stake, penthouse | Everyone wants you gone |

Every stage needs a new thing to do, not just bigger numbers. Going from stage 1 to stage 2 should take 30 to 45 minutes.

### Story
- **Dex is the best friend** who puts you on. He already exists in the code as a hireable dealer, so promote him. He fronts the first bag, teaches you to sell, and becomes your first crew member. Give him a real arc: loyalty, money, and a late choice that tests the friendship.
- Reuse the cast: **Tess** (cousin, runs logistics), **Marco** (docks supplier), **Officer Pike** (crooked cop), **Vince** (loan shark who becomes the rival boss).
- Tell it through phone texts, short conversations and things that happen in the world. No long cutscenes.
- The opening must be playable within 60 seconds of pressing Start.

### Customers
- **Street customers:** walk up, read them, offer, haggle. They can refuse, rob you, or call the cops.
- **Trusted customers:** named regulars with a favorite product, quality standard, budget, schedule and personality. Trust goes up when you deliver what they asked for on time. High trust unlocks bigger orders, referrals, favors and side jobs. Let them down and they leave or snitch.
- Start from the eight already in the code (Brenda, Lil Tony, Gus, Dr. Feld, Skater Jo, Mrs. Pham, Chad, Old Walt).

### Product
Game-fiction types, each with its own price, demand, heat and look. Starting point, improve it:

| Product | Role |
|---|---|
| Street Cut | Cheap, weak, easy to sell. Where you start |
| Beach Powder | The standard mid-tier |
| Rock | Small, fast sales, low price, high heat |
| Fishscale | High purity; picky, rich customers |
| Glacier | Your own signature brand from the factory |
| Blue Peak | Rare party product for casino and penthouse clients |

- Quality, cut level and packaging change price, trust and risk. Build on the existing 0-6 "special cans" mix.
- **Keep production abstract and fictional:** stations, timers, upgrades and minigames. No real chemicals, recipes, quantities or drug-making steps anywhere in the game, code or docs.

### Police and the 5 stars
Cops patrol and look for people. Get close while carrying or acting suspicious and they stop and search you. Replace the current `wanted` true/false with stars:

| Stars | Trigger examples | Response |
|---|---|---|
| 1 | Seen dealing, fleeing a search | Nearby cops chase on foot to search or arrest |
| 2 | Punching someone, stealing a car | More units, patrol cars |
| 3 | Pulling a gun on or shooting at police | Armed response, roadblocks |
| 4 | Officer down, shootout | Tactical squad, flanking, exits closed off |
| 5 | Sustained war with police | Everything they have, citywide |

- **Suspicious things:** visible product, a gun in hand, running near cops, dealing in view, trespassing, a stolen car, curfew.
- **Escape:** break line of sight and cops search your last known position. Stay hidden long enough and the stars drop. Alleys, interiors, crowds, changing clothes and swapping cars all help.
- **They stay aware.** After you lose them, you are "known" for a while: cops recognize you faster and from farther away. It fades with time, a new look, or a bribe to Pike. Then you can go live life.
- Getting caught costs product, cash and time. It should sting, not delete the save.
- Cops must be fair: the player can always tell who sees them, why, and how to get away.

### Raids
- Stored product, traffic and snitches build heat at each property. High heat brings warning signs, then a raid.
- Choose: clear out early, bribe, sneak out, or **fight them off** with guns, guards, doors and cameras.
- **If you fend them off, that location is burned.** You get a limited window to load product, cash, equipment and crew into vehicles and move to a different warehouse. What you don't move is lost.
- Losing a raid hurts (product, equipment, arrested crew) but never ends the game.

### Crew and property
- Hire dealers, packers, drivers, guards and managers. Each has a wage, skill, loyalty and one clear trait. They can be arrested, robbed, poached, or steal from you.
- Properties: motel room, garage, warehouses, factories, safehouses, a nice home. Buying needs clean money, so laundering matters. Build on the Snowcap vending machines, then add front businesses.
- You should **see** the empire: workers moving, stock on shelves, trucks leaving.

### Living life
- **Cars:** buy, drive, steal, store product in the trunk, repair, repaint, get chased.
- **Guns:** start with fists only. Buy from a back-room dealer: pistol first, then SMG, shotgun, rifle, plus armor and ammo. Match the existing pistol's feel.
- **Casino:** blackjack, slots and roulette with in-game cash only, never real money. Show the odds, set table limits, and don't let it break the economy.
- **Extras:** clothes, food, home upgrades, street fights, side jobs, random street events.

## 3. What "AAA" means here

A small team can't match a AAA budget. We can match the **polish**. Every feature must pass this:

- Something new, tense or funny happens at least every 2 minutes.
- Every action has sound, animation and visual feedback.
- 60 fps at 1080p on a GTX 1660-class PC, within the art bible's triangle budgets.
- A new player understands each mechanic without a wall of text.
- Saving and loading works at every stage. No progress-blocking bugs.
- Everything looks like one game and follows `docs/art-bible.md`.

Fewer finished features beat many half-built ones. If something can't meet the bar this milestone, move it later and say so.

## 4. What already exists (build on it, don't restart)

About 3,700 lines of C#, marked as a prototype:

| File | Has |
|---|---|
| `SnowGame.cs` | Run state, economy, orders, jobs, day flow, interactions |
| `SnowGame.Play.cs` | Movement, pistol, fists, packing, dealer, heat, raids, police |
| `SnowGame.Feel.cs` | Aiming, recoil, hit feedback |
| `SnowGame.Hud.cs` | HUD and phone (placeholder IMGUI) |
| `SnowConfig.cs` | Every tuning value |
| `Town.cs`, `Person.cs`, `Shapes.cs`, `SnowArt.cs`, `Sfx.cs` | Town, characters, meshes, art loading, sounds |
| `Tools/Blender/*.py` | Scripts that generate the FBX models |

**Must change for the new vision:**
- The player starts with the pistol and $400. Change to fists and $200.
- It's a 7-day run with a debt deadline and a 3-strike game over. Change to an open-ended campaign with saves. Vince's debt becomes story, not a timer.
- There is only one dealer, two hardcoded stashes, one product, and on/off `wanted`. All need to become data-driven.
- Found no save system, NavMesh, drivable cars or automated tests.

**Likely bugs to confirm first:**
- Cops in `raid` mode are skipped by `GoHostile()`, so a raid squad probably never shoots back.
- If you kill the whole raid squad, `arrived` stays true and `ResolveRaid()` still seizes your product and adds a strike. This breaks the "fend them off" idea.
- Cops slide along walls without pathfinding and may get stuck on corners.
- The cop shirt color in code (`#3b4f84`) doesn't match the art bible (`#2d3e6b`).
- The README says Unity 6.3, but the project is on 6.6.

## 7. Milestones

| # | Name | Playable result |
|---|---|---|
| **1** | **Fists and $200** | New opening with Dex, first bag, street selling, two products, 3 trusted customers, fists only at the start with the pistol as a later purchase, stars 1-3 with escape and lingering awareness, save/load, new HUD for all of it |
| 2 | The Corner | Full customer trust, all street products, gun dealer, hired dealers, stars 4-5 |
| 3 | Wheels | Driving, stealing, trunks, police cars and chases |
| 4 | The Warehouse | Property, packers, guards, raid defense, burn-and-relocate |
| 5 | Factory and Casino | Production lines, managers, rivals, casino games |
| 6 | Kingpin | Endgame, story finale, full polish pass |

**Milestone 1 is done when** James can start a new game, meet Dex, sell his first bag, build trust with a regular, get chased, hide, lose the stars, get recognized faster afterward, buy a pistol, save, quit, reload and continue.

## Wave 2 note (from section 6)
`SnowGame` will be split into modules: Player, Combat, Economy, Product, Customers, Police, Raids, Crew, Property, Vehicles, Casino, Story, Save, UI. Rules and math go in plain C# with no UnityEngine code under `Assets/SNOW/Scripts/Sim/` so they can be tested without Unity.
