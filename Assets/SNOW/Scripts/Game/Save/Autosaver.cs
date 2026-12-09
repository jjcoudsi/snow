// PROTOTYPE - NOT FOR PRODUCTION
// M1-15 Runtime side: turns autosave triggers (opening beats via Opening.AutosaveDue, the day start) into
// a pending autosave through the Sim's AutosavePolicy, and writes it once calm: SaveFlow.TryBuild builds
// the text, SaveStore writes it atomically under Application.persistentDataPath, alternating auto_a / auto_b.
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Save;
  using Snow.Game.Save;
  using Snow.Sim.UI;

  public sealed class Autosaver
  {
    GameContext _x;
    AutosavePolicy _policy = new AutosavePolicy();

    public void Init(GameContext ctx) { _x = ctx; }

    /// <summary>New run: a pending autosave from the old run is dropped.</summary>
    public void ResetRun() { _policy = new AutosavePolicy(); }

    SaveGateInput Frame() => SaveGateInput.From(_x.Sim.State, false, false, false, _x.Motor.OnGround);

    /// <summary>The 06:00 day start (summary screen → next morning).</summary>
    public void OnDayStart() { var f = Frame(); _policy.OnTrigger(AutosaveTrigger.DayStart, _x.Sim.State, f); }

    /// <summary>Once per play frame: pick up story-beat triggers, then save if one is pending and it is calm.</summary>
    public void Tick()
    {
      var sim = _x.Sim; var s = sim.State;
      if (s == null) return;
      var f = Frame();
      bool due = sim.IsM1 ? sim.M1.AutosaveDue : sim.Opening != null && sim.Opening.AutosaveDue;
      if (due)
      {
        if (sim.IsM1) sim.M1.ClearAutosave(); else sim.Opening.AutosaveDue = false;
        _policy.OnTrigger(AutosaveTrigger.StoryBeat, s, f, "story");
      }
      string reason;
      if (_policy.TryTake(s, f, out reason)) Write(reason);
    }

    /// <summary>A manual save from the phone or pause menu (slot1..slot3). Gated like the menu row was.</summary>
    public bool WriteSlot(string slot)
    {
      string root = Application.persistentDataPath, path, err;
      var attempt = SaveFlow.TryBuild(_x.Sim.State, slot, SaveKind.Manual, Frame(), System.DateTime.UtcNow.ToString("o"));
      if (!attempt.Ok) { _x.Hud.NoteId(attempt.ReasonId ?? "ui.save.fail", Palette.Bad); return false; }
      if (!SaveStore.TrySlotPath(root, slot, out path, out err) || !SaveStore.TryWrite(path, attempt.Text, out err))
      {
        Debug.LogWarning("SNOW save " + slot + " failed: " + err);
        _x.Hud.NoteId("ui.save.fail", Palette.Bad);
        return false;
      }
      _x.Hud.NoteId("ui.save.done", Palette.Good);
      var o = HudOwner.Current; if (o != null) o.FlashSaved();
      return true;
    }

    void Write(string reason)
    {
      string root = Application.persistentDataPath, pa, pb, err;
      long? a = SaveStore.TrySlotPath(root, SaveSlots.AutoA, out pa, out err) ? SaveStore.LastWriteTicks(pa) : null;
      long? b = SaveStore.TrySlotPath(root, SaveSlots.AutoB, out pb, out err) ? SaveStore.LastWriteTicks(pb) : null;
      string slot = SaveSlots.PickAutosave(a, b), path;
      var f = Frame();
      var attempt = SaveFlow.TryBuild(_x.Sim.State, slot, SaveKind.Auto, f, System.DateTime.UtcNow.ToString("o"));
      if (!attempt.Ok) { Debug.LogWarning("SNOW autosave (" + reason + ") skipped: " + attempt.ReasonId + " " + attempt.Detail); return; }
      if (!SaveStore.TrySlotPath(root, slot, out path, out err) || !SaveStore.TryWrite(path, attempt.Text, out err))
      {
        Debug.LogWarning("SNOW autosave (" + reason + ") failed: " + err);
        _x.Hud.NoteId("ui.save.fail", Palette.Bad);
        return;
      }
      _x.Hud.NoteId("note.autosave", Palette.Good);
    }
  }
}
