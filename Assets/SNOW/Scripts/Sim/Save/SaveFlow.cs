// Snow.Sim save (M1-15): the rules around writing a save (GAME_PLAN 6.2, D8).
//   - Only when calm: the calm gate (Sim/UI SaveGate) on the Runtime's frame facts AND on the saved
//     state itself, so a chase, a search, a stop or a live raid refuses the save whatever the caller says.
//   - Manual saves go to slot1..3 only, autosaves to auto_a / auto_b only.
//   - The file text is capped at SaveData.MaxBytes (UTF-8 bytes) on the way out as well as in.
// Autosave triggers: sleep, the 06:00 day start, the GAME_PLAN story beats (each waits for calm), and a
// settled deal (only if calm at that moment; it is never queued, the next trigger covers it).
using System.Text;
using Snow.Sim.UI;

namespace Snow.Sim.Save
{
  public enum SaveKind { Manual = 0, Auto = 1 }

  public enum AutosaveTrigger
  {
    /// <summary>Slept at the motel (GAME_PLAN 6.1).</summary>
    Sleep = 0,
    /// <summary>The 06:00 day reset.</summary>
    DayStart = 1,
    /// <summary>A sale finished and the money landed; saves only if calm right now.</summary>
    DealSettled = 2,
    /// <summary>Dex's front, Dex repaid, first trusted delivery, pistol bought, stage-2 gate (beat id as reason).</summary>
    StoryBeat = 3,
  }

  /// <summary>Outcome of a save attempt. Text is the file to hand to SaveStore when Ok.</summary>
  public readonly struct SaveAttempt
  {
    public readonly bool Ok;
    /// <summary>A UiIds.SaveBlocked* id (not calm) or a SaveReason / SaveFlow id; null when Ok.</summary>
    public readonly string ReasonId;
    /// <summary>Developer detail for logs.</summary>
    public readonly string Detail;
    public readonly string Text;

    SaveAttempt(bool ok, string reason, string detail, string text) { Ok = ok; ReasonId = reason; Detail = detail; Text = text; }

    public static SaveAttempt Done(string text) => new SaveAttempt(true, null, null, text);
    public static SaveAttempt No(string reason, string detail) => new SaveAttempt(false, reason, detail, null);

    /// <summary>True when the refusal is the calm gate (show the reason, grey out Save).</summary>
    public bool NotCalm => !Ok && ReasonId != null && ReasonId.StartsWith("ui.save.blocked", System.StringComparison.Ordinal);
  }

  public static class SaveFlow
  {
    public const string ReasonBadSlot = "save.badSlot";

    /// <summary>
    /// The calm verdict for saving now: the frame facts first, then the state's own police / raid /
    /// phase facts (a caller cannot wave a chase through).
    /// </summary>
    public static SaveGateResult Calm(GameState s, in SaveGateInput frame)
    {
      SaveGateResult r = SaveGate.Check(frame);
      if (!r.Ok) return r;
      return SaveGate.Check(SaveGateInput.From(s, false, false, false, true));
    }

    /// <summary>
    /// Builds the file text for <paramref name="slotId"/> if saving is allowed. Never throws; nothing is
    /// written to disk here (SaveStore does that with the returned text).
    /// </summary>
    public static SaveAttempt TryBuild(GameState s, string slotId, SaveKind kind, in SaveGateInput frame,
                                       string savedUtc = null, string label = null,
                                       System.Collections.Generic.IReadOnlyList<int> readIds = null)
    {
      if (!SaveSlots.IsValid(slotId)) return SaveAttempt.No(ReasonBadSlot, "unknown slot");  // loc-ok: dev detail, logged by Autosaver; the player sees ReasonId text
      if (kind == SaveKind.Manual && !SaveSlots.IsManual(slotId)) return SaveAttempt.No(ReasonBadSlot, "manual save to " + slotId);  // loc-ok: dev detail, logged by Autosaver; the player sees ReasonId text
      if (kind == SaveKind.Auto && !SaveSlots.IsAuto(slotId)) return SaveAttempt.No(ReasonBadSlot, "autosave to " + slotId);  // loc-ok: dev detail, logged by Autosaver; the player sees ReasonId text
      if (s == null) return SaveAttempt.No(SaveReason.Invalid, "no state");
      SaveGateResult calm = Calm(s, frame);
      if (!calm.Ok) return SaveAttempt.No(calm.ReasonId, "not calm");  // loc-ok: dev detail, logged by Autosaver; the player sees ReasonId text
      string text = SaveCodec.Write(SaveCodec.Capture(s, savedUtc, label, readIds), out string err);
      if (text == null) return SaveAttempt.No(SaveReason.Invalid, err);
      int bytes = Encoding.UTF8.GetByteCount(text);
      if (bytes > SaveData.MaxBytes) return SaveAttempt.No(SaveReason.TooBig, bytes + " bytes");
      return SaveAttempt.Done(text);
    }
  }

  /// <summary>
  /// Turns triggers into autosaves through the SaveGate latch (share the UI's SaveGate so the pause menu
  /// and the autosave agree). Not saved: a pending autosave is lost on quit.
  /// </summary>
  public sealed class AutosavePolicy
  {
    public readonly SaveGate Gate;

    public AutosavePolicy(SaveGate gate = null) { Gate = gate ?? new SaveGate(); }

    /// <summary>
    /// A trigger fired. Returns true when an autosave is now pending. DealSettled is dropped unless calm
    /// right now (both frame and state); the others wait for calm.
    /// </summary>
    public bool OnTrigger(AutosaveTrigger trigger, GameState s, in SaveGateInput frame, string beatId = null)
    {
      string reason;
      switch (trigger)
      {
        case AutosaveTrigger.Sleep: reason = "sleep"; break;
        case AutosaveTrigger.DayStart: reason = "day_start"; break;
        case AutosaveTrigger.DealSettled:
          if (!SaveFlow.Calm(s, frame).Ok) return Gate.PendingAutosave != null;
          reason = "deal"; break;
        default: reason = string.IsNullOrEmpty(beatId) ? "story" : beatId; break;
      }
      Gate.RequestAutosave(reason);
      return true;
    }

    /// <summary>Call each tick: true (latch cleared) once a pending autosave may run now.</summary>
    public bool TryTake(GameState s, in SaveGateInput frame, out string reason)
    {
      reason = null;
      if (Gate.PendingAutosave == null || !SaveFlow.Calm(s, frame).Ok) return false;
      return Gate.TryTakeAutosave(frame, out reason);
    }
  }
}
