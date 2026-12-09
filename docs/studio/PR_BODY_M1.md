<!-- claude-projects-attribution: {"github_login":"jjcoudsi"} -->
_Requested by **james** · [project thread](https://claude.ai/code/project/chan_01UzDz7cGLvg4Df5oYVr9ZLh?thread=cmsg_01UzDz7cGLvg4Df5oYVr9ZLhRR5YDmf24HAxCrESsDBdQN)_

# SNOW 0.1.0: Milestone 1 "Fists and $200" (draft, do not merge yet)

Draft until James has played it in Unity (docs/PLAYTEST_M1.md).

## What's new
- **M1 rules are the whole game.** You wake in Room 7 at the Sunrise Motel with your fists and $200. Then: Dex's intro talk and front, Steve's first sale, street deals and haggling, regulars and trust, the Lefty shop (pistol and ammo after Dex is repaid), sleep and days, and the stage-2 gate talk.
- **Police:** a sight and hearing meter, a "Known" level, the cop brain with aim and accuracy, escape and caught rules, Pike's bribe, backup capped at 9, and pooled cop models.
- **Combat:** fists and pistol on the Sim. Pedestrians and robbers can be hit, and a knocked-out robber drops your packs.
- **Save/load:** slots with a `.bak` fallback, autosave only when calm, Continue on the title screen, and a frozen v1 save fixture.
- **UI:** UI Toolkit HUD, phone, sale panel and menus. A settings screen with full rebinding, one caption lane, direction pips with shapes, cop head icons, and an arrest ring.
- **World and feel:** night and mood director, sirens, town nav, art for the cast, cops and outfits, Room 7 and Lefty's nook, static batching and an effect pool.
- **Removed:** the old rules (strikes, the Vince game over, legacy screens and strings). The M1 systems in GAME_PLAN section 4 replace them.
- **Release:** CHANGELOG 0.1.0, README for Unity 6000.6.12f1, bundleVersion 0.1.0.

## How it was tested
- `tests/run.cmd`: RUN: PASS (1,637 Sim tests plus the headless runner), run on a clean snapshot of HEAD.
- `tests/shadow-compile.cmd`: SHADOW COMPILE: PASS (Parity, Player, Editor, EditorScripts), compiled against the Unity 6.6 DLLs.
- Balance (M1-24): more than 16,000 headless playthroughs (1,000 seeds × 4 play styles, several passes) with **0 soft locks**. The default stage-2 gate median is about 32 min. The bot test reaches the gate inside 45 min on 47 of 50 seeds.
- Every new model was rendered and looked at; the art-director review passed after fixes.
- Reviews: every M1 task was reviewed by a different agent than the one who built it. QA re-triage found 0 open Critical or High bugs. The technical director signed with conditions, which are now met apart from James's Unity checks.

## Needs James to test in Unity
None of this has been opened in the Unity editor or played. Nothing here claims it runs, looks right or hits 60 fps until James checks.

Follow `docs/PLAYTEST_M1.md`:
1. Console: 0 red errors.
2. Commit the `.meta` files and `packages-lock.json` that Unity generates.
3. One guided 30-45 min run to the stage-2 gate, including save and load.
4. Profiler on the GTX 1660 at 1080p.
5. Settings and rebinding, captions, and art looks.

## Cuts (and why)
- `GameVersion.cs` and `tools/build.cmd`: they need a Unity batch build, and the editor was open.
- LiteralRatchet 42 → 0 and an analyzer ratchet: moved to M2 entry (TD C5).
- Six M1-19 sounds not wired: punchWall, shop door, haggle/saleOffer, searchPat, the hide-ring sounds, menu sounds.
- The IMGUI fallback HUD stays behind F9 as a safety net.

Roster: `docs/studio/ROSTER_M1.md`. Status: `docs/studio/STATUS_M1.md`. Next: `docs/studio/M2_RECOMMENDATION.md`.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
