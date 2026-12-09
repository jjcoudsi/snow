// Snow.Sim story (M1-04): the stage-2 gate (GAME_PLAN 2, tuning.stageGate). Checks Dex's first front repaid,
// one regular at trust >= 40 and Day >= 2 (StoryBeats.Stage2GateOpen), then fires beat 17 once through the
// Opening: Dex's sunset talk and an autosave. Stateless: beat 17 is a world flag.
using System;
using Snow.Sim.Customers;

namespace Snow.Sim.Story
{
  public sealed class StageGate
  {
    public readonly StageGateRules Rules;

    public StageGate(StageGateRules rules) { Rules = rules ?? throw new ArgumentNullException(nameof(rules)); }

    /// <summary>True when every gate condition holds now (whether or not beat 17 has fired).</summary>
    public bool IsOpen(DexState dex, Regulars regulars, GameClock clock) =>
      clock != null && StoryBeats.Stage2GateOpen(Rules, dex, regulars != null && regulars.StageGateTrustMet(), clock.Day);

    /// <summary>
    /// Call when the player is calm (no stars, no panel open) and near Dex, or each tick. Fires beat 17 the first
    /// time the gate is open and returns Dex's gate talk; null otherwise. Opening.AutosaveDue is raised when
    /// Rules.Autosave is on.
    /// </summary>
    public Conversation Check(Opening opening, DexState dex, Regulars regulars, GameClock clock, EventQueue events)
    {
      if (opening == null || opening.Fired(Beat.StageGate) || !IsOpen(dex, regulars, clock)) return null;
      // Review F3: never beat 17 before beat 12. A tab squared by the take cut gets its payback (unlocks,
      // texts) here if nobody routed it yet; the payback talk itself is the caller's (M1Run keeps it pending).
      if (!opening.Fired(Beat.PayDex)) opening.OnTabSquared(regulars, clock, events);
      bool due = opening.AutosaveDue;
      Conversation c = opening.FireGate(events);
      if (c != null && !Rules.Autosave) opening.AutosaveDue = due;
      return c;
    }
  }
}
