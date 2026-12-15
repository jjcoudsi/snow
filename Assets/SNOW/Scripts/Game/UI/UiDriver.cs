// PROTOTYPE - NOT FOR PRODUCTION
// M1 switch part 3: the game drives the views' UiRouter (Sim/UI) instead of mirroring the IMGUI phone and
// pause. Once per frame in Play and Pause, while the UI Toolkit views are on: BeginFrame, one UiCommand read
// from SnowInput, UiRouter.Handle, then the result is acted on (pause, resume, phone sounds, the map's job
// pick, save to a slot, new game, quit). With the views off (F9) everything falls back to the legacy IMGUI
// paths in SnowGame/HudPresenter. HudOwner.RouterDriven follows ViewsOn.
//
// Keys: Esc/P pause or close; Tab (or 6 in gameplay) phone (Tab through PressGate: one toggle per real tap). Above gameplay only: E/Enter select, Q back,
// arrows/WASD move, wheel up/down. In gameplay those keys stay with movement and interaction.
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim.UI;

  public sealed class UiDriver
  {
    public enum Act { None, Pause, Resume, NewGame, Title, Quit, Loaded }

    /// <summary>The save read by the last Act.Loaded (SnowGame adopts it, then clears it).</summary>
    public Snow.Sim.Save.LoadResult Loaded;

    GameContext _x;
    public void Init(GameContext x) { _x = x; _x.Talk = new TalkController(); _x.Talk.Init(x); }

    /// <summary>New run or load (after HudPresenter.ResetRun): the router closes everything, the sale deal included,
    /// so a dialling caller from the old run cannot block saves (ui H1). Both paths then share HudPresenter's
    /// marks: cleared on a new game, refilled from SaveData.ReadIds on a load (M1-16 F5).</summary>
    public void ResetRun(bool newGame)
    {
      var o = HudOwner.Current; if (o == null) return;
      o.Router.Reset(newGame);
      o.Router.Reads = _x.Hud.Reads;
    }

    /// <summary>A sale panel or a talk has the keys: the player stands still, E/Q/WASD go to it.</summary>
    public bool Modal => _x.Street.SaleOpen || _x.Talk.Active;

    /// <summary>Per play frame while <see cref="Modal"/>: the talk's keys, or the sale's when the router isn't driving.</summary>
    public void TickModal()
    {
      if (_x.Talk.Active) _x.Talk.TickInput();
      else if (!Driving) _x.Street.TickSaleInput();
    }

    /// <summary>OnGUI in Play: overlays the views don't have yet (talk box, arrest ring).</summary>
    public void DrawOverlays() { _x.Talk.Draw(); ArrestRing.Draw(_x); }

    /// <summary>True while the router owns phone/pause/sale input (views on, Play or Pause).</summary>
    public bool Driving { get; private set; }

    /// <summary>This frame's phone key (Tab), read once at the top of <see cref="Frame"/>. UiDriver is the only
    /// reader of Tab: the router uses it when <see cref="Driving"/>, otherwise HudPresenter's IMGUI phone does.
    /// <see cref="PressGate"/> decides it: one hold never toggles twice, and a press only counts after the key
    /// was up long enough that it can't be an OS key-repeat or keyboard-resync blip (playtest 2026-12-15).</summary>
    public bool PhoneKey { get; private set; }
    readonly PressGate _tabGate = new PressGate();
    // what produced the last phone command, for the open/close log lines (strings are constants: no allocation)
    string _phoneSrc = "";
    float _phoneSrcGap = float.PositiveInfinity;

    void ReadPhoneKey()
    {
      bool pressed = SnowInput.Pressed(K.Tab);
      PhoneKey = _tabGate.Step(pressed, SnowInput.Held(K.Tab), Time.unscaledTime);
      if (PhoneKey) { _phoneSrc = "Tab"; _phoneSrcGap = _tabGate.LastUpGap; }
      else if (_tabGate.RejectedThisFrame)
        Debug.Log("SNOW phone: ignored a Tab re-press " + FormatGap(_tabGate.LastUpGap) + " (key repeat or keyboard resync, not a new tap; frame " + Time.frameCount + ")");
    }

    static string FormatGap(float gap) => float.IsInfinity(gap) ? "after no earlier release"  // loc-ok: log text
      : "after the key was up " + (gap * 1000f).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms";  // loc-ok: log text

    // " via Tab key, after the key was up 212 ms)" / " via 6 key"; only built on an open or close
    string Via(string reason)
    {
      if (reason != "tab" && reason != null) return "";
      return _phoneSrc == "Tab" ? " via Tab key, " + FormatGap(_phoneSrcGap) : _phoneSrc.Length > 0 ? " via " + _phoneSrc : "";  // loc-ok: log text
    }

    System.Action<string> _logClose;
    System.Action _logOpen;
    void LogPhoneClosed(string reason) => PhoneLog.Closed(reason + Via(reason), "");
    void LogPhoneOpened() => PhoneLog.Opened(Via(null));

    public Act Frame(SnowGame.Scene scene)
    {
      ReadPhoneKey();
      var o = HudOwner.Current;
      if (o != null) { o.RouterDriven = o.ViewsOn; o.MirrorLegacy = !o.ViewsOn; }
      Driving = o != null && o.ViewsOn && (scene == SnowGame.Scene.Play || scene == SnowGame.Scene.Pause);
      if (!Driving) return Act.None;
      var r = o.Router; var hud = _x.Hud;
      r.PhoneClosed = _logClose ?? (_logClose = LogPhoneClosed);
      r.PhoneOpened = _logOpen ?? (_logOpen = LogPhoneOpened);
      r.Reads = hud.Reads;  // one set of read marks for the badge and the Messages app
      r.BeginFrame();
      r.Sync();
      var top = r.Focus.Top;
      // the scene and the stack agree: Pause without a menu resumes, Play under a menu pauses
      if (scene == SnowGame.Scene.Pause && top != UiLayer.Menu) return Act.Resume;

      if (o.HandleSettingsInput()) return Act.None;  // SettingsView owns its keys (Bindings capture, sliders) first
      var cmd = Read(top, PhoneKey);
      if (cmd == UiCommand.None) return Act.None;
      if (cmd == UiCommand.Phone && !PhoneKey) { _phoneSrc = "6 key"; _phoneSrcGap = float.PositiveInfinity; }
      var snap = hud.Snapshot;
      var gate = snap == null || snap.SaveBlockedId == null ? SaveGateResult.Calm : SaveGateResult.No(snap.SaveBlockedId);
      int jobs = hud.Jobs != null ? hud.Jobs.Count : 0;
      var res = r.Handle(cmd, _x.Sim.Story.Inbox, jobs, o.Contacts.Count, gate);

      if (res.PhoneToggled) _x.Sfx.Play(r.Phone.IsOpen ? "phoneOpen" : "phoneClose");
      else if (res.Phone.Kind != PhoneIntentKind.SetWaypoint) PlayCue(_x.Sfx, res);  // SelectJob plays its own uiSelect
      if (res.Phone.Kind == PhoneIntentKind.SetWaypoint) hud.SelectJob(res.Phone.Index);

      switch (res.Menu.Kind)
      {
        case MenuIntentKind.Resume:
          r.Menus.CloseAll(); r.Sync(); return Act.Resume;
        case MenuIntentKind.Continue: { var a = Load(_x.Save.LatestSlot()); if (a == Act.None) break; r.Menus.CloseAll(); r.Sync(); return a; }
        case MenuIntentKind.Save: _x.Save.WriteSlot(res.Menu.SlotId); _x.Save.RefreshSlots(r.Menus); break;
        case MenuIntentKind.Load: { var a = Load(res.Menu.SlotId); if (a != Act.None) { r.Menus.CloseAll(); r.Sync(); return a; } break; }
        case MenuIntentKind.NewGame: r.Menus.CloseAll(); r.Sync(); return Act.NewGame;
        case MenuIntentKind.QuitToMenu: r.Menus.CloseAll(); r.Sync(); return Act.Title;
        case MenuIntentKind.QuitToDesktop: return Act.Quit;
      }
      if (res.Paused || res.Phone.Kind == PhoneIntentKind.OpenLoad || res.Phone.Kind == PhoneIntentKind.OpenSave) _x.Save.RefreshSlots(r.Menus);
      if (res.Paused) return Act.Pause;
      if (scene == SnowGame.Scene.Pause && !r.Menus.IsOpen) { r.Sync(); return Act.Resume; }
      return Act.None;
    }

    /// <summary>The router's UI sound for a command (M1-19 cuts): menu/phone nav, select, back, deny, pause open/close,
    /// and the sale panel's offer and haggle ticks (pitch +4% a step from the opening ask, sound-designer spec).</summary>
    public static void PlayCue(Sfx sfx, in UiResult res)
    {
      switch (res.Cue)
      {
        case UiCue.Nav: sfx.Play("uiNav"); break;
        case UiCue.Select: case UiCue.Open: sfx.Play("uiSelect"); break;
        case UiCue.Back: case UiCue.Close: sfx.Play("uiBack"); break;
        case UiCue.Deny: sfx.Play("uiDeny"); break;
        case UiCue.SaleOffer: sfx.Play("saleOffer"); break;
        case UiCue.HaggleUp: sfx.Play("haggleUp", HagglePitch(res.CueSteps)); break;
        case UiCue.HaggleDown: sfx.Play("haggleDown", HagglePitch(res.CueSteps)); break;
      }
    }

    static float HagglePitch(int steps) => Mathf.Clamp(1f + 0.04f * steps, 0.6f, 1.8f);

    /// <summary>Reads a slot; Act.Loaded with <see cref="Loaded"/> set, or None (the note says why).</summary>
    public Act Load(string slot)
    {
      var lr = _x.Save.TryLoad(slot);
      if (!lr.Ok) { _x.Sfx.Play("uiDeny"); return Act.None; }
      Loaded = lr;
      return Act.Loaded;
    }

    /// <summary>Title screen: the newest save, if any.</summary>
    public Act Continue() => _x.Save.LatestSlot() != null ? Load(_x.Save.LatestSlot()) : Act.None;

    static UiCommand Read(UiLayer top, bool phoneKey)
    {
      if (SnowInput.Pressed(K.Escape) || SnowInput.Pressed(K.P)) return UiCommand.Escape;
      if (phoneKey) return UiCommand.Phone;
      if (top == UiLayer.Gameplay) return SnowInput.Pressed(K.D6) ? UiCommand.Phone : UiCommand.None;  // Frame tags it "6 key"
      if (SnowInput.Pressed(K.E) || SnowInput.Pressed(K.Enter)) return UiCommand.Select;
      if (SnowInput.Pressed(K.Q)) return UiCommand.Back;
      if (SnowInput.Pressed(K.Up) || SnowInput.Pressed(K.W)) return UiCommand.Up;
      if (SnowInput.Pressed(K.Down) || SnowInput.Pressed(K.S)) return UiCommand.Down;
      if (SnowInput.Pressed(K.Left) || SnowInput.Pressed(K.A)) return UiCommand.Left;
      if (SnowInput.Pressed(K.Right) || SnowInput.Pressed(K.D)) return UiCommand.Right;
      float w = SnowInput.Scroll();
      if (w > 0) return UiCommand.Up;
      if (w < 0) return UiCommand.Down;
      return UiCommand.None;
    }
  }

  /// <summary>One log line per phone open and close, the close saying how long it was open (frames and seconds).
  /// Shared by the router path (UiDriver) and the IMGUI path (HudPresenter), so a phone handed from one to the
  /// other keeps its open time. Only allocates on an open or close, never per frame.</summary>
  static class PhoneLog
  {
    static int _openFrame = -1;
    static float _openTime;

    /// <summary><paramref name="via"/>: "" for the router, " (IMGUI)" for the legacy phone.</summary>
    public static void Opened(string via)
    {
      _openFrame = Time.frameCount;
      _openTime = Time.unscaledTime;
      Debug.Log("SNOW phone opened" + via + " (frame " + _openFrame + ")");
    }

    public static void Closed(string reason, string via)
    {
      int frame = Time.frameCount;
      string open = _openFrame < 0 ? "open time unknown"  // loc-ok: log text
        : "open " + (frame - _openFrame) + " frames, " + (Time.unscaledTime - _openTime).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s";
      Debug.Log("SNOW phone closed" + via + ": " + reason + " (frame " + frame + ", " + open + ")");
      _openFrame = -1;
    }
  }
}
