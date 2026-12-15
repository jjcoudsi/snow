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
  using Snow.Sim.Text;

  public sealed class Autosaver
  {
    GameContext _x;
    AutosavePolicy _policy = new AutosavePolicy();

    public void Init(GameContext ctx) { _x = ctx; }

    /// <summary>New run: a pending autosave from the old run is dropped.</summary>
    public void ResetRun() { _policy = new AutosavePolicy(); }

    // the router knows the live sale / talk / caller facts; without the views, a sale is still a sale
    SaveGateInput Frame()
    {
      var o = HudOwner.Current;
      return o != null ? o.Router.BuildGateInput(_x.Sim.State, _x.Motor.OnGround)
                       : SaveGateInput.From(_x.Sim.State, _x.Street.SaleOpen, _x.Talk != null && _x.Talk.Active, false, _x.Motor.OnGround);
    }

    /// <summary>The 06:00 day start (summary screen → next morning).</summary>
    public void OnDayStart() { var f = Frame(); _policy.OnTrigger(AutosaveTrigger.DayStart, _x.Sim.State, f); }

    /// <summary>Once per play frame: pick up story-beat triggers, then save if one is pending and it is calm.</summary>
    public void Tick()
    {
      var sim = _x.Sim; var s = sim.State;
      if (s == null) return;
      var f = Frame();
      bool due = sim.M1.AutosaveDue;
      if (due)
      {
        sim.M1.ClearAutosave();
        _policy.OnTrigger(AutosaveTrigger.StoryBeat, s, f, "story");
      }
      string reason;
      if (_policy.TryTake(s, f, out reason)) Write(reason);
    }

    /// <summary>A manual save from the phone or pause menu (slot1..slot3). Gated like the menu row was.</summary>
    public bool WriteSlot(string slot)
    {
      string root = Application.persistentDataPath, path, err;
      var attempt = SaveFlow.TryBuild(_x.Sim.State, slot, SaveKind.Manual, Frame(), System.DateTime.UtcNow.ToString("o"), readIds: _x.Hud.Reads.ReadIds);  // M1-16 F5
      if (!attempt.Ok) { _x.Hud.NoteId(attempt.ReasonId ?? "ui.save.fail", Palette.Bad); _x.Sfx.Play("uiDeny"); return false; }
      if (!SaveStore.TrySlotPath(root, slot, out path, out err) || !SaveStore.TryWrite(path, attempt.Text, out err))
      {
        Debug.LogWarning("SNOW save " + slot + " failed: " + err);
        _x.Hud.NoteId("ui.save.fail", Palette.Bad); _x.Sfx.Play("saveFail");
        return false;
      }
      _x.Hud.NoteId("ui.save.done", Palette.Good); _x.Sfx.Play("saveChime");  // no Sim Saved event: the chime is ours
      var o = HudOwner.Current; if (o != null) o.FlashSaved();
      return true;
    }

    // ---- load ---------------------------------------------------------------------------------

    /// <summary>What is on disk for every menu slot (exists + label), for the Load list and Continue.</summary>
    public void RefreshSlots(MenuModel menus)
    {
      string root = Application.persistentDataPath;
      for (int i = 0; i < MenuModel.SlotIds.Length; i++)
      {
        string id = MenuModel.SlotIds[i], path, err;
        long? t = SaveStore.TrySlotPath(root, id, out path, out err) ? SaveStore.LastWriteTicks(path) : null;
        menus.SetSlot(id, t.HasValue, t.HasValue ? new System.DateTime(t.Value, System.DateTimeKind.Utc).ToLocalTime().ToString("g") : null);  // loc-ok: date label
      }
    }

    /// <summary>The most recently written slot, or null (Continue).</summary>
    public string LatestSlot()
    {
      string root = Application.persistentDataPath, best = null; long bestT = long.MinValue;
      for (int i = 0; i < MenuModel.SlotIds.Length; i++)
      {
        string path, err;
        if (!SaveStore.TrySlotPath(root, MenuModel.SlotIds[i], out path, out err)) continue;
        long? t = SaveStore.LastWriteTicks(path);
        if (t.HasValue && t.Value > bestT) { bestT = t.Value; best = MenuModel.SlotIds[i]; }
      }
      return best;
    }

    /// <summary>Reads a slot (SaveStore.Load → SaveCodec.Load at the M1 day length; a damaged file falls back to
    /// its .bak). Says why in a note when it fails. The caller adopts r.Data.State (SimHost.Load).</summary>
    public LoadResult TryLoad(string slot)
    {
      string path, err;
      if (slot == null || !SaveStore.TrySlotPath(Application.persistentDataPath, slot, out path, out err))
      { _x.Hud.NoteId("ui.load.none", Palette.Bad); return LoadResult.Fail(SaveReason.Io, "no slot"); }
      double daySec = _x.Sim.DaySec; int hz = _x.Sim.Ticker.Hz;
      var r = SaveStore.Load(path, text => SaveCodec.Load(text, daySec, hz));
      if (r.Ok) { _x.Sfx.Play("loadChime"); return r; }
      Debug.LogWarning("SNOW load " + slot + " refused: " + r.ReasonKey + " " + r.Detail);  // loc-ok: dev log
      if (r.ReasonKey == SaveReason.Newer || r.ReasonKey == SaveReason.Migrate) _x.Hud.NoteId("ui.load.newer", Palette.Bad);
      else _x.Hud.NoteId("ui.save.fail", Palette.Bad);
      _x.Sfx.Play("saveFail");  // writer: a plain "that save can't be read" id would fit better
      return r;
    }

    /// <summary>After a load from a .bak: say so, with the backup's day and time (ui.load.fail).</summary>
    public void NoteLoaded(LoadResult r)
    {
      if (r == null || !r.Ok || !r.FromBackup) return;
      var clock = r.Data.State.Clock;
      _x.Hud.Note(Loc.Format("ui.load.fail", _args.Clear().Set("day", clock.Day).Set("time", clock.MinuteOfDay)), Palette.Alert);
    }

    readonly LocArgs _args = new LocArgs(2);

    void Write(string reason)
    {
      string root = Application.persistentDataPath, pa, pb, err;
      long? a = SaveStore.TrySlotPath(root, SaveSlots.AutoA, out pa, out err) ? SaveStore.LastWriteTicks(pa) : null;
      long? b = SaveStore.TrySlotPath(root, SaveSlots.AutoB, out pb, out err) ? SaveStore.LastWriteTicks(pb) : null;
      string slot = SaveSlots.PickAutosave(a, b), path;
      var f = Frame();
      var attempt = SaveFlow.TryBuild(_x.Sim.State, slot, SaveKind.Auto, f, System.DateTime.UtcNow.ToString("o"), readIds: _x.Hud.Reads.ReadIds);  // M1-16 F5
      if (!attempt.Ok) { Debug.LogWarning("SNOW autosave (" + reason + ") skipped: " + attempt.ReasonId + " " + attempt.Detail); return; }
      if (!SaveStore.TrySlotPath(root, slot, out path, out err) || !SaveStore.TryWrite(path, attempt.Text, out err))
      {
        Debug.LogWarning("SNOW autosave (" + reason + ") failed: " + err);
        _x.Hud.NoteId("ui.save.fail", Palette.Bad); _x.Sfx.Play("saveFail");
        return;
      }
      _x.Hud.NoteId("note.autosave", Palette.Good); _x.Sfx.Play("saveChime");
    }
  }
}
