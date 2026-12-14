# Studio handoff (local Mac ⇄ cloud)

James switches between working on his Mac (Unity, live dashboard, Mixamo downloads) and the cloud (code, plain-C# tests, docs, pushes) while he is away. Whoever picks up reads this first and updates it before handing back.

**Branch:** `feat/empire-m1`. Push after every finished piece so the other side starts from it.
**Gates that run anywhere:** `tests/run.sh` (plain C#, .NET 8; set `DOTNET_ROLL_FORWARD=Major` on a newer SDK). `tests/shadow-compile.sh` needs a Unity 6000.6.12f1 install and is local only.
**Local only:** Unity editor and batch-mode tests, `node Tools/StudioDashboard/server.mjs` (http://localhost:4747), Mixamo downloads (James's sign-in).
**Rules:** free assets only; target GTX 1660 at 1080p 60fps; the repo is public, so Mixamo files stay git-ignored (`/Assets/SNOW/ThirdParty/Mixamo/`).

## State (2026-12-14, Mac session)

Done in wave 4 (all pushed or committed on the branch):
- Live agent dashboard (Tools/StudioDashboard), Mac test gates, Mac save-path fixes.
- Phone: Tab is read in one place with a held-key guard, and every close logs `SNOW phone closed: <reason>`. The root cause of James's "phone closes right away" is **not proven**: he must retest in Unity and send the Console line if it still happens.
- Phone texts now get marked read in router mode (the unread badge clears).
- Art Direction C (grounded semi-real, Mixamo), which James picked: `docs/studio/wave4/ART_BIBLE_C.md`, `MIXAMO_DOWNLOADS.md`.
- Rigged character path with a fallback to today's procedural people (Game/Characters, Sim/Look, characters.json, SNOW/Build Character Animator).
- Unity 6000.6.12f1 is installed on the Mac; the first import was clean; EditMode tests and shadow compile pass.

In flight when this was written (check git log; if missing, redo):
- technical-artist: world-space triplanar PBR shader and town material library (fallback: current flat colours).
- gameplay-programmer: talk, hands-up, hit and aim poses from gameplay; first-person rigged arms with WeaponFeel; data-driven 1.65 m eye height when rigged characters are active.

Waiting on James:
- Yes or no to downloading about 22 CC0 town texture sets (ambientCG and Poly Haven, roughly 150-300 MB).
- Mixamo downloads, using the list in MIXAMO_DOWNLOADS.md.
- Keep the repo public (Mixamo files stay out of git) or make it private.
- Playtest in Unity: the phone, plus PLAYTEST_M1 checks J1-J4. GTX 1660 profiling happens on the Windows PC.

Next up after that: import Mixamo files and build the animator; re-texture the town; the semi-real first-person pistol (needs a clean licence); measure triangles and LODs for 30+ NPCs.
