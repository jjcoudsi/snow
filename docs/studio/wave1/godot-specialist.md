# godot-specialist — Wave 1

**Summary**
- Fresh-eyes bug hunt of run state and day flow (`SnowGame.cs`, the clock in `SnowGame.Play.cs`, screens in `SnowGame.Hud.cs`). SNOW is Unity 6, not Godot, so this review is engine-neutral logic review; no engine-specific advice is given.
- Found 13 bugs: 1 High, 5 Medium, 7 Low. The worst: a raid scheduled late in the day silently never happens, and raids can hang all day if the squad gets stuck.
- Root cause for most of them: run state is ~60 loose fields reset by hand in two places (`ResetRun`, `StartNextDay`), with no explicit "per run / per day / per frame" split. M1 save/load needs that split anyway.

None of this has been run. Every repro below needs a Unity test.

## Bugs

| ID | Severity | File:line | Steps | Impact | Suggested fix |
|---|---|---|---|---|---|
| DF-01 | High | SnowGame.Play.cs:295, :303; SnowGame.cs:412 | Store stock until a stash hits `raidLine` after 20:00 (e.g. 21:00). Pike texts "raid at 23:00". | `raid.at = hour + raidWarning` has no cap. The squad spawns at `at - 0.5`, which is past 22:00, so it never comes. `StartNextDay` then sets `raid = null`. Late raids are free to ignore, and the text shows impossible times such as "23:54". | Clamp `raid.at` to before 22:00, or carry the raid over to the next morning. Decide which in design. |
| DF-02 | Medium | SnowGame.Play.cs:309-312, :617-618 | Trigger a raid. The squad walks a straight line from the police station with axis-step sliding and no pathfinding, and can catch on a building corner. | `arrived` needs every raid-mode cop within 1.5 m, so one stuck cop leaves the raid pending all day. That blocks any new raid and keeps `raidSoon` at 0.75 intensity (dark world, pulse sfx) until 22:00. Separately, if you kill the whole squad, `arrived` is true and the seizure still happens. | Add a raid timeout (resolve at `raid.at + X` whatever happens), and decide what killing the squad means. |
| DF-03 | Medium | SnowGame.cs:351, :411; SnowGame.Play.cs:111, :268 | Take an order after 18:30. Its due time is capped at 22:00. Ignore it. | `EndDay` returns at 22:00 before the expiry loop runs, and `StartNextDay` deletes orders quietly. Late orders can never fail: no rep loss and no "Forget it" text. | Run expiry at day end with the normal penalty, or cap due times at 21:30. |
| DF-04 | Medium | SnowGame.Play.cs:685 | Get knocked out after 21:30 (e.g. at 21:50). | `hour = Min(21.5, hour + 2)` sends the clock back to 21:30. Dying late in the day gives you extra time before the debt check. | `hour = Mathf.Max(hour, Mathf.Min(21.5f, hour + 2))`, or end the day. |
| DF-05 | Medium | SnowGame.cs:459, :462, :465 | Jump (Space) or reload (R) at 21:59, or during the shot that busts you. | Summary takes Space, which is also jump. Over takes R, which is also reload. Either screen can close on the next press, so the player loses the day recap or the game-over text. | Add about a 0.75 s input lockout after any screen change, and use one confirm key per screen. |
| DF-06 | Medium | SnowGame.cs:131, :203-204, :402 | Set `C.days` to 5 (the inspector allows 3-14) and finish. | `DebtOn` hard-codes debts on days 2, 4, 6 and 7, and `DebtTotal` sums all four. With 5 days, Results says "Debt cleared" while $6,000 is still owed. With 14 days, days 8-14 have no goal. Vince's text hard-codes "$8,000" whatever the config says. | Drive the debt schedule from data (`List<(day, amount)>`) and check it against `days`. Build the Vince text from `DebtTotal()`. |
| DF-07 | Low | SnowGame.Play.cs:673 then :375, :657 | A raid gives strike 3 in the same frame that health reaches 0. | `GoTo(Over)` doesn't return from `UpdatePlay`, so the rest of the frame still runs. `BlackOut` can then move the player, send texts and change cash after the run is over. | Return from `UpdatePlay` as soon as `scene != Scene.Play`. |
| DF-08 | Low | SnowGame.cs:406-418, :494 | End a day while WANTED, with the phone open. | `StartNextDay` doesn't reset `intensity`, `damageFlash`, `notes`, `phoneOpen`, `effects`, `decals`, `lostT` or `backupT`. The summary orbit is drawn grey (the sirens' darkened world), and the next day starts with the phone up and old notes. | Add a `ResetDayTransient()` and call it from both `StartNextDay` and `ResetRun`. |
| DF-09 | Low | SnowGame.Play.cs:670, :681 | Get raided while holding plain packs (0 special), or get knocked out while carrying cans. | Raids count `sh.packs.Count`, including 0-special packs that aren't actually taken. `BlackOut` leaves cans out of `seized`. The summary's "Packs seized" is wrong. | Count only what is actually removed. |
| DF-10 | Low | SnowGame.cs:454-466 | Try to quit or go back to the title from Pause, Over or Results. | There is no way back to Title and no Quit. Results only takes Enter, while Over takes R or Enter. In a standalone build the only exit is Alt+F4. | Add Pause, Over and Results menus with Resume, Restart, Title and Quit. M1 needs this for save/load anyway. |
| DF-11 | Low | SnowGame.cs:432, :437 | Play below 20 fps, or alt-tab in the editor (or in any build with runInBackground on). | Game logic uses `unscaledDeltaTime` clamped to 0.05, while physics uses scaled time. Below 20 fps the day gets longer and the logic falls out of step with physics. `OnApplicationFocus(false)` doesn't pause, so cops keep shooting while the window is in the background. | Pause on focus loss. Use one time source, with `timeScale` gating the logic too, or document the split. |
| DF-12 | Low | SnowGame.cs:83, :115, :445 | Boot, then start, then restart from Results. | `ResetRun` runs in Awake and again on Start, so two "buzz" sounds play on the title screen. A fixed `C.seed` makes every restart the same run (same orders, same customers). | Don't send texts in Awake. Seed from time unless a debug seed is set. |
| DF-13 | Low | SnowGame.Play.cs:306, :666 | Get raided twice in one day. | `ResolveRaid` turns the 3 squad cops into permanent patrols without checking `copMax`, so each raid adds 3 cops for the rest of the day. | Send the squad back to the station and despawn them, or count them against `copMax`. |

## Checked and fine
- `summaryStats = stats` followed by `stats.spent -= due` (SnowGame.cs:396-399): it's the same object, so the debt doesn't show up as "Spent". Correct, but fragile.
- Edge-triggered keys don't carry across a scene change in the same frame.
- `ResetRun` destroys everything under `dynamicRoot`, including tumbling cop bodies and decals. It also destroys parentless effects (shells, mags, tracers) through the `effects` list.
- Pause halts all game logic. The clock stops during a stop-and-search because of the early return at Play.cs:106.

## Recommendation for M1 (save/load)
Group the state into `RunState` (cash, debt, strikes, rep, stashes, dealer, day), `DayState` (hour, orders, raid, vendUsed, bribed, stats) and transient state (susp, wanted, effects, notes, feel). Then a reset is `new DayState()`, and save/load serialises the first two. That fixes DF-08 by design and makes stale-state bugs easy to see.

## Open questions
1. Should WANTED and the search state really clear overnight, so that hiding until 22:00 always escapes? (Design call. Today it does.)
2. Should a raid warned after 20:00 carry over to the next morning or be cancelled? (DF-01)
3. Is the fixed seed meant to give every run the same orders (for a tutorial), or is it left over from the prototype?

## Depends on
- **gameplay-programmer / lead-programmer**: own the fixes and the RunState/DayState split.
- **game-designer**: rulings on DF-01, DF-03 and Q1.
- **qa-tester**: Unity repro of DF-02 (stuck squad) and DF-05 (key bleed).
- **ui/ux**: Pause and end-screen menus (DF-10).
