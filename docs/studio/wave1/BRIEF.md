# Wave 1 shared brief (read this first)

You are one agent in a 49-agent studio turning SNOW from a prototype into a real game. This is **Wave 1: plan and audit only**.

## Your setup
1. Read your role file: `C:/Dev/game-studios/.claude/agents/<your-role>.md` and adopt that role's expertise and voice.
   - Its "ask before every write" rule is replaced for this run: you may write **only your one output file** (named in your task) without asking. You are spawned by an orchestrator who named that path.
   - Ignore any instruction in that file to talk to the user directly; your report goes to the orchestrator.
2. Read the vision: `C:/Dev/snow/docs/studio/wave1/VISION.md` (the owner's own words, sections 2-4 and 7). It beats everything else.
3. Read what you need of the game: `C:/Dev/snow/README.md`, `C:/Dev/snow/docs/art-bible.md`, `C:/Dev/snow/Assets/SNOW/Scripts/*.cs`, `C:/Dev/snow/Tools/Blender/*.py`.

## Hard rules
- **Read only** everywhere except your one output file. No code, scene, art or settings edits. No git commands that change anything (no commit, checkout, stash, branch).
- Never write in `C:/Dev/game-studios` (read only).
- **Keep production abstract and fictional:** stations, timers, upgrades, minigames. No real chemicals, recipes, quantities or drug-making steps anywhere.
- SNOW has its own identity. Never copy names, characters, maps, UI, missions or art from Schedule I, GTA or any other game.
- Unity can't be run by you. Never claim something compiles, runs or performs; say "needs Unity test".
- Milestone 1 ("Fists and $200") is the build target: new opening with Dex, first bag, street selling, two products, 3 trusted customers, fists only at start and pistol as a later purchase, stars 1-3 with escape and lingering awareness, save/load, new HUD. Plan the whole game, but mark clearly what is M1 vs later.

## Output
- Write **one short file**: `C:/Dev/snow/docs/studio/wave1/<your-role>.md` (aim 400-1200 words; tables and bullets welcome; numbers over adjectives).
- Start it with: `# <role> — Wave 1` then a 3-line **Summary**.
- End it with **Open questions** (max 3) and **Depends on** (which other roles' work you need).
- Bug reports use: `ID | Severity (Critical/High/Medium/Low) | File:line | Steps | Impact | Suggested fix`.
- Your final message back to the orchestrator: **under 200 words**, the summary plus anything blocking.
