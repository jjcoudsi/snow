# M1-19 audio: call-site change requests (for whoever owns SnowGame / Play.cs after W2-09)

From sound-designer's Sfx.cs rewrite. Sfx.cs is backward compatible; these swaps use the new ids.

- `bad` -> `uiDeny` for "can't afford"; -> `alert` for wanted, seized, arrested.
- Play.cs:341 -> `copHey` played at the cop. Play.cs:655 -> `searchFound`.
- `win` at Play.cs:327 and :659 -> `starsCleared` and `searchClean`.
- Play.cs:254 -> `empty`.
- Siren and pulse at Play.cs:382 -> `SetSirenAt(pos, yelp)` every frame (null stops) and `SetMusicState(...)`.
- Footsteps -> `PlayFootstep(surface)` once a surface lookup exists.
- Music states: silent, roam, known, suspicion, search, hiding, star1, star2, star3, lost. `SetSuspicion(0..1)`.
- About 45 audio sources: raise Project Settings > Audio > Max Real Voices from 32 to 64 (lead-programmer, ProjectSettings is shared).

Line numbers refer to Play.cs before the W2-09 split.
