# world-builder — Wave 1

**Summary**
1. Bayview is 5 districts on today's 4x3 `Town.cs` grid, plus 3 off-map districts that open at stages 4-6. M1 uses Sunrise Row, Fountain Square, the Boardwalk, the Pier, and Dex's corner in Depot Flats.
2. Factions are your crew (the Six-Pack), Vince's arcade outfit, the Low Tide Club (stage 3), the Polar Pop syndicate (stage 5) and Marco's boat-to-pier supply line. The BPD has 5 ranks that map to the 5 heat levels, and being "known" means your face is on the station's **Lookout Sheet**.
3. Snowcap Cola is Bayview's real, legal hometown soda. Its pink-cap flavor is so unpopular that nobody buys it, and that is why it works as a hiding place. Town rules (Lights Out, shift change, pie break, gossip) give the cops readable routines. Three of them conflict with current docs and code (see the Contradictions check).

Canon key: **E** = established (code or VISION), **P** = provisional (this doc). Visibility: **Y** = shown to the player, **D** = discoverable, **H** = hidden. Product names follow whatever is decided on creative-director R1. This doc says "product", never a real drug name.

## 1. Districts

Grid: column i 0-3 runs west to east, row j 0-2 runs inland to beach, and the beach is +z. Block (1,1) is the park.

| District | Vibe | Town.cs buildings and places | Police presence | Opens at | M1? |
|---|---|---|---|---|---|
| **Sunrise Row** (NW, i0-1 j0-1) | Faded pastel strip for locals. Neon VACANCY sign, smell of pie. Home turf | `motel` Sunrise Motel (E), `diner` Mel's Diner (Brenda's shift, E), `laundro` Suds (hiding interior) | **Low.** 1 beat cop passes about every 8 min | Stage 1 | **Yes** |
| **Fountain Square** (center, i1-2 j0-2) | The civic postcard: a giant Snowcap can on the fountain, chapel bell, retirees on benches | park (Old Walt's 09:00 bench), `police` station, `apts` Palm Apts, `church` Bayview Chapel | **High.** The station is here. 2 cops are always within 40 m | Stage 1 (dangerous) | **Yes** |
| **The Boardwalk** (south strip, i0-2 j2 + beach) | Tourists, gulls, crowds, the main selling ground | `arcade` Pixel Arcade (Vince's front), `shops` Strip Mall (Lucky Loot Pawn, gun back room, P), 3 beach huts, `SNOWCAP COLA` billboard, vending machine v1 | **Medium.** Crowds of 4 or more count the escape timer down 2x | Stage 1 | **Yes** |
| **Depot Flats** (east column, i3 j0-2) | Loading docks, forklifts, a soda-sweet smell. Quiet by day, empty at night | `depot` Snowcap bottling, `garage` (second stash, E), `apts2` Seaview Flats, vending machines v2 and v3, Dex's corner (RX3/RZ2, E) | **Low by day, medium at night** | Corner in stage 1. Territory in stage 3 | Dex's corner and garage only |
| **The Pier** (x=120, shore) | Planks, crates, fishing boats, Marco's stall | Marco and his crates (E) | **Very low.** BPD doesn't walk the planks | Stage 1, after Dex introduces Marco | **Yes** |
| **Gull Point** (off-map, past the east wall) | Rusting warehouses, a seagull colony | Warehouses, emergency lockup | Low patrols, high raid risk | Stage 4 | No (M4) |
| **Saltworks** (off-map, north) | Old salt flats and empty factories | Factory sites | Low, plus rival pressure | Stage 5 | No (M5) |
| **The Bluffs** (off-map, west cliffs) | White cliffs, the Seafoam Casino, penthouses | Casino, penthouse, rich clients | High, private security | Stage 6 | No (M5-6) |

Off-map districts need level-designer to open the invisible edge walls (`Town.cs:94-96`).

## 2. Factions

| Faction | Who | Want | Power structure | Turf | Relationship to you | Stage |
|---|---|---|---|---|---|---|
| **The Six-Pack** (your crew; Dex coins the name) | You, Dex (first member), Tess (logistics, stage 3), later hires | Get out of the motel, stay friends | Flat, then a hierarchy. Dex is your number two until the late choice | Sunrise Row, then the territories you take | — | 1+ (M1: just you and Dex) |
| **Vince's outfit** ("Easy Terms") | Vince plus collectors called **Ticket Takers**, who wear arcade staff polos | Own every corner. Everyone owes him | Loan-shark logic: power is who owes whom. Debt is the leash | The Pixel Arcade back office. Prize-counter tickets launder his money | Lender in stages 1-2 (uncle Ray's old debt is story, not a timer). Courts Dex in stages 3-4. Open rival from stage 4 | 1 (texts only in M1) → 4 rival |
| **Low Tide Club** | Aging surf crew in matching floral shirts that run the beach huts | Keep the beach theirs, "like it was in '89" | Clubhouse vote. They argue for hours | The beach huts and the Boardwalk sand | Turf fight when you hire dealers. They can be bought out or beaten | 3 (M2-3) |
| **Polar Pop syndicate** | A rival soda brand (ice-blue penguin mascot) that fronts an out-of-town supplier | Push Snowcap, and you, out of Bayview | Corporate: regional managers, quotas, memos | The Saltworks, then vending-machine wars | Rival supplier and big-shipment hijacks | 5 |
| **Marco's line** | Marco, plus the fishing boat *Lucky Mackerel* and a deckhand | Steady customers who don't attract trouble | Middleman. The boat crew never comes ashore. Marco is the only face | The Pier, open 08:00-20:00 (E, `SnowGame.cs:245`) | Supplier from stage 1. Stage 4 brings bulk crates. When your stage 5 factory competes with him, he can sell to Polar Pop instead | 1 (M1: bricks after Dex's intro) |

How Marco's supply chain works (abstract, P/H): sealed fish crates come in on the *Mackerel* before dawn. Marco sells bricks from the crates during market hours, and his 20:00 closing time is when the boat leaves. A raid on the pier closes the line for a day. No sourcing details or real geography, ever.

## 3. Bayview Police Department (BPD)

About 14 sworn officers and 1 station. Motto on the door: "Keeping Bayview Sunny." (P/Y)

| Heat | Who responds (in world) | Rank on scene | M1? |
|---|---|---|---|
| 1 | Beat officers on foot ("Beat") | Officer | **Yes** |
| 2 | Extra beat units. Sgt. Rhonda Okafor calls them in | Sergeant | **Yes** |
| 3 | Armed response. Entry roads into town get sawhorse roadblocks | Lieutenant Cal Brisket runs the radio | **Yes** |
| 4 | **BTU** (Bayview Tactical Unit), 6 officers in helmets, a van with a squeaky door | Captain Joan Vexley | M2 |
| 5 | "Code Sunburn": every officer plus county backup and a helicopter | Chief Harlan Dunmore | M2 |

- **Officer Dale Pike** (E name, P details): 22 years an officer and never promoted. He works the front desk and the evidence locker. That is why "paperwork gets lost" (E, `SnowGame.cs:295`), and why he can tip you off about raids (E). He only takes clean cash because "dirty cash is evidence" (E rule, P reason). His limits: he can pull your sheet and lose files, but **he can't call off a live chase.** He has no pull over the BTU or anything above it. In stage 6 you go over his head to his bosses (game-designer's stage 6). Flag for game-designer.
- **What "known" means (P/Y): the Lookout Sheet.** Each morning the desk prints a photocopy sheet of faces. Every officer carries one, and one hangs on the diner's corkboard. While your sketch is on it, cops recognize you faster and from farther away (game-designer: 1.5x). It fades as newer sheets cover it. A new shirt means the sketch "doesn't look like you". Pike's bribe means the sheet goes into the shredder. Every known rule from game-designer section 2 has an in-world reason.
- Cop line while you're known: "Hey... you're from the sheet." (for writer to finish)
- Uniform colors are the art bible's reserved navy and gold. The code's `#3b4f84` is still wrong (already logged).

## 4. Snowcap Cola (brand and front)

| Fact | Canon |
|---|---|
| Bayview's hometown soda, bottled at the Depot Flats depot since 1961 by founder "Hap" Winters. The logo is a white mountain peak. Brand blue is `#2f7fe0`. Slogan: "it hits different" (billboard, `Town.cs:317`) | E / P (history) |
| Locals drink it everywhere, so carrying a six-pack is normal. That is the whole cover (Hidden in Plain Sight) | E |
| **Pink caps = "Pink Peak"**, a real limited flavor that famously tastes like a candle. Shops stock it and nobody buys it, so a pink can never draws a second look from civilians. Cops who search you learn to check them (D) | P |
| Vending machines run on a "route operator" contract you take over. Restocking the coin box is how you launder (E, `launderCap`) | E / P |
| The company itself is legal and doesn't know. The depot manager, Gloria Fizz, notices that sales of an unpopular flavor make no sense (stage 3 hook) | P/H |
| Stage 5-6: buy into the depot and own the brand that hides you | P |

## 5. Living-town rules

| Rule | Detail | M1? |
|---|---|---|
| **Lights Out ordinance** | 00:00-06:00 by town law (game-designer's curfew). Anyone out counts as suspicious. Lamps dim and only cops and gulls are on the streets | Needs a call (see Contradictions) |
| **Shift change** | 08:00, 16:00 and 00:00. For about 10 in-game minutes the station swaps crews, and only 1 cop is on each beat. A readable opening, announced by the chapel bell | **Yes** (cheap win) |
| **Pie break** | 15:00-15:30: 2 cops sit in Mel's Diner. Fountain Square is safer and the diner is hot | Yes |
| **Patrol routes** | Fountain Square is a constant loop. Boardwalk sweeps run at :00 and :30. Depot Flats is a car loop (M3). Nobody patrols the pier | Yes (foot only) |
| **Soda trucks** | A Snowcap truck leaves the depot at 07:00 and 15:00 and jams a street for 60 s. That is cover in M1 and a smuggling verb in M3 | M3 (art prop M1 optional) |
| **Gossip ("word on the Boardwalk")** | Witnessed acts spread. Good word raises your name (rep). Bad word reaches the BPD **Sunshine Tip Line** | Partly |
| **Snitch sources** | Callers (street type, E in GD), let-down regulars (Walt after 2 strikes), arrested dealers (M2), and window-watchers at Palm Apts (D) | Callers and Walt only |
| **Gulls** | Steal a dropped pack or a hat. Pure comedy, no heat | Street event (M1 optional) |

## Contradictions check

| ID | Conflict | Established | Proposed fix |
|---|---|---|---|
| L1 | Curfew 00:00-06:00 (game-designer), but the day clock runs 08:00-22:00 (`SnowConfig.cs:13`), so it never reaches curfew | Code | Either the clock runs 24 h, or Lights Out moves to 22:00-08:00. Game-designer decides |
| L2 | Game-designer puts roadblocks "on the 2 bridges". Bayview has no bridges, only edge walls (`Town.cs:94-96`) | Code | Make them entry-road sawhorses at the 4 road ends, or level-designer adds bridges |
| L3 | Game-designer's pawn shop back room isn't a building | — | It's a unit in the Strip Mall ("Lucky Loot Pawn"). Sign work for art |
| L4 | Creative-director R3 suggests renaming the motel "Seashell Inn". Code and art have "Sunrise Motel" | Code | Keep **Sunrise Motel**: a new name means sign and FBX churn. Narrative-director decides |
| L5 | Vince's uncle-Ray $8k debt (`SnowGame.cs:131`) | Code | Keep it as backstory only (Vince "remembers"). No timer (VISION) |

## Open questions
1. Is Lights Out in M1? If so, at which hours (L1)?
2. Do we approve the faction names (Six-Pack, Easy Terms, Low Tide Club, Polar Pop) and the Lookout Sheet as the in-world meaning of "known"?
3. Pike's ceiling: can he bribe away 1-2 heat in a live chase, or only known and raid heat?

## Depends on
narrative-director (canon approval, Dex and Vince arcs), game-designer (L1, L2, Pike's ceiling, shift-change window), level-designer (district bounds, off-map districts, pawn unit), art-director (Pink Peak cap story, Polar Pop and Lucky Loot signs), writer (all player-facing lines).
