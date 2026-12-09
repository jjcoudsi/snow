// PROTOTYPE - NOT FOR PRODUCTION
// W2-09: today's IMGUI screen (from SnowGame.Hud.cs) over the Sim: crosshair, health, hotbar, compass
// with the job marker, notes, the pull-out phone (Messages, Jobs, Bank, Heat) and the title, pause,
// summary and end screens, on a 1280x720 virtual canvas. Also turns Sim events into notes, buzzes and
// customer models. Sim text ids render through Loc; the Runtime's own prompts/notes are still literals.
// M1-16: also builds the Sim/UI HudSnapshot once per play frame (for the M1-17 UI Toolkit views) and
// derives the phone badge from read marks instead of StoryState.Unread (UI-05).
using System.Collections.Generic;
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Police;
  using Snow.Sim.Story;
  using Snow.Sim.Text;
  using Snow.Sim.UI;

  public static class Palette
  {
    public static readonly Color Bad = new Color(1f, 0.69f, 0.63f), Good = new Color(0.62f, 0.96f, 0.6f),
      Gold = new Color(1f, 0.89f, 0.43f), Alert = new Color(1f, 0.54f, 0.48f);
    public static readonly Color Panel = new Color(0.04f, 0.055f, 0.094f, 0.45f);
  }

  public sealed class HudPresenter
  {
    GameContext _x;
    const float VW = 1280, VH = 720;
    static readonly string[] APPS = { "ui.legacy.app.messages", "ui.legacy.app.jobs", "ui.legacy.app.bank", "ui.legacy.app.heat" };
    static readonly K[] DIGITS = { K.D1, K.D2, K.D3, K.D4, K.D5, K.D6 };
    GUIStyle _style;
    readonly List<Note> _notes = new List<Note>();
    readonly LocArgs _args = new LocArgs(8);
    bool _skipSound;

    public bool PhoneOpen;
    public float PhoneRaise;
    /// <summary>A save exists (title shows Continue on C). Set by SnowGame on the title.</summary>
    public bool TitleCanContinue;
    int _phoneApp, _phoneSel;
    /// <summary>The job list and compass job from the last <see cref="RefreshJobs"/> (pooled; read only).</summary>
    public IReadOnlyList<Job> Jobs;
    public Job Active;

    readonly HudSnapshotBuilder _snap = new HudSnapshotBuilder();
    /// <summary>Which texts the player has read; unread is derived from it (never a counter).</summary>
    public readonly PhoneReadMarks Reads = new PhoneReadMarks();
    /// <summary>This frame's HUD view model (null before the first play frame). Read only.</summary>
    public HudSnapshot Snapshot => _snap.Current;
    /// <summary>Unread texts, derived from <see cref="Reads"/>.</summary>
    public int Unread => Reads.Unread(Sim.Story.Inbox);

    public void Init(GameContext ctx) { _x = ctx; }

    SimHost Sim => _x.Sim;

    public void ResetRun()
    {
      _notes.Clear(); PhoneOpen = false; _phoneApp = 0; _phoneSel = 0; PhoneRaise = 0; _skipSound = false;
      Jobs = null; Active = null; Reads.ReadIds.Clear(); Feed.Clear();
    }

    // ---- notes and events -----------------------------------------------------------------------

    public void Note(string msg, Color c) { _notes.Insert(0, new Note { msg = msg, color = c, t = 3.2f }); if (_notes.Count > 3) _notes.RemoveAt(3); }
    public void Note(string msg) { Note(msg, Color.white); }
    public void NoteId(string id, Color c) { Note(Loc.Get(id), c); Feed.Push(id, KindOf(c)); }

    /// <summary>Id-based notes for the HudSnapshot (UI Toolkit views). Literal-text notes stay IMGUI only.</summary>
    public readonly NoteFeed Feed = new NoteFeed();

    static NoteKind KindOf(Color c) =>
      c == Palette.Alert || c == Palette.Bad ? NoteKind.Alert : c == Palette.Good ? NoteKind.Good : c == Palette.Gold ? NoteKind.Gold : NoteKind.Info;

    public void TickNotes(float dt)
    {
      Feed.Tick(dt);
      for (int i = _notes.Count - 1; i >= 0; i--) { _notes[i].t -= dt; if (_notes[i].t <= 0) _notes.RemoveAt(i); }
    }

    /// <summary>One Sim event (drained once per frame by SnowGame).</summary>
    public void OnEvent(in SimEvent e)
    {
      var sfx = _x.Sfx;
      switch (e.Kind)
      {
        case SimEventKind.Text:
          Note(Loc.Format("ui.legacy.note.text", _args.Clear().Set("name", FromName(e.From))), Shapes.Hex("#ffe36e"));
          Feed.Push(e.Text, NoteKind.Gold, e.From);
          sfx.Play(e.From == RaidText.FromDealer ? "textDex" : "textOther");
          break;
        case SimEventKind.Note: OnNote(e.Text); break;
        case SimEventKind.Sound:
          if (_skipSound) { _skipSound = false; break; }
          sfx.Play(e.Cue == "bad" ? "alert" : e.Cue);
          break;
        case SimEventKind.OrderAdded: _x.View.OnOrderAdded(e.Value); break;
        case SimEventKind.OrderClosed: _x.View.OnOrderClosed(e.Value); break;
      }
    }

    void OnNote(string id)
    {
      Color c = Color.white;
      switch (id)
      {
        case PoliceText.Lost: c = Palette.Good; _x.Sfx.Play("starsCleared"); _x.View.OnStarsCleared(); _skipSound = true; break;
        case PoliceText.Slipped: case PoliceText.SearchClean: c = Palette.Good; break;
        case PoliceText.Wanted: c = Palette.Alert; _x.Sfx.Play("alert"); _skipSound = true; break;
        case PoliceText.Stop:
          {
            c = Palette.Alert; _skipSound = true;
            var s = _x.Cops.Searcher();
            if (s != null) _x.Sfx.PlayAt("copHey", s.Pos + Vector3.up * 1.6f); else _x.Sfx.Play("alert");
            break;
          }
        case PoliceText.BackupClosing: case PoliceText.OfficerDown: case RaidText.SquadMoving: c = Palette.Alert; break;
      }
      NoteId(id, c);
    }

    // ---- text helpers ---------------------------------------------------------------------------

    public static string FromName(string id)
    {
      if (id == RaidText.FromDealer) return Loc.Get("name.dex");
      string k = "name." + id;
      if (id != null && Loc.Has(k)) return Loc.Get(k);
      return InteractionSystem.CustomerName(id);
    }

    static string ProductName(string id) { string k = "product." + id; return Loc.Has(k) ? Loc.Get(k) : id; }

    LocArgs JobArgs(Job j)
    {
      j.FillArgs(_args);
      if (j.Kind == JobKind.Order) { _args.Set("name", InteractionSystem.CustomerName(j.Name)).Set("place", _x.View.DropName(j.Place)).Set("product", ProductName(j.Product)); }
      if (j.Kind == JobKind.Pack) _args.Set("stash", Loc.Get(j.Place == StashState.GarageId ? "ui.stash.garage" : "ui.stash.motel"));
      return _args;
    }

    string JobTitle(Job j) => Loc.Format(j.TitleId, JobArgs(j));
    string JobSub(Job j) => Loc.Format(j.SubId, JobArgs(j));

    string MessageText(InboxMessage m)
    {
      Inbox.FillArgs(m, _args);
      string place;
      if (m.TryGet("place", out place)) _args.Set("place", _x.View.DropName(place));
      return Loc.Format(m.TextId, _args);
    }

    static string M(long n) => GameContext.Money(n);

    // ---- jobs and phone -------------------------------------------------------------------------

    bool _routerStop;

    /// <summary>Keeps the views' UiRouter in step with gameplay layers the IMGUI path doesn't mirror: a stop-and-search
    /// pushes the Search layer (closes the phone) until it ends. Phone and pause are mirrored by HudOwner.</summary>
    public void TickRouter()
    {
      var owner = HudOwner.Current; if (owner == null) return;
      var router = owner.Router;
      bool stop = Sim.Police.InStop;
      if (stop == _routerStop) return;
      _routerStop = stop;
      if (stop)
      {
        router.StopStarted(); if (PhoneOpen && !owner.RouterDriven) OpenPhone(false);
        var c = _x.Cops.Nearest(_x.Motor.Pos); if (c != null) Pip(PipKind.Whistle, c.Pos);  // the cop who called the stop
      }
      else router.StopEnded();
    }

    /// <summary>Builds the job list (pooled) and the compass job once per frame.</summary>
    public void RefreshJobs()
    {
      if (Sim.IsM1)
      {
        Jobs = Sim.M1.BuildJobs();
        Active = Sim.M1.Jobs.ActiveTarget(Sim.Story);
        BuildSnapshot();
        return;
      }
      var raid = Sim.Raids.Active; var dex = Sim.Dex.State;
      var inputs = new JobInputs
      {
        RaidStashId = raid != null ? raid.StashId : null,
        RaidAtMinute = raid != null ? (int)(raid.At % GameClock.SecondsPerDay / GameClock.SecondsPerMinute) : 0,
        DealerHired = dex.Hired, DealerJailed = dex.Jailed, DealerStock = dex.Stock.Count, DealerBox = dex.Box,
        NearestVendId = _x.View.NearestVend(_x.Motor.Pos),
      };
      Jobs = Sim.Run.Jobs(inputs);
      Active = Sim.Run.ActiveTarget();
      BuildSnapshot();
    }

    // Legacy 5-slot hotbar (0 pistol, 1 fists, 2 cans, 3 packs, 4 cash) onto M1's 1 Fists · 2 Pistol · 3 Bag · 4 Cash.
    static readonly int[] LegacyToM1Slot = { 1, 0, 2, 2, 3 };

    void BuildSnapshot()
    {
      var cb = _x.Combat;
      var gs = Sim.State;
      if (gs == null) return;
      var facts = new HudFacts
      {
        SelectedSlot = cb.Slot >= 0 && cb.Slot < LegacyToM1Slot.Length ? LegacyToM1Slot[cb.Slot] : 0,
        PistolOwned = Sim.Player.Pistol.Owned,
        Ammo = cb.Ammo,
        PhoneOpen = PhoneOpen,
        Objective = Active,
        Gate = SaveGate.Check(SaveGateInput.From(gs, false, false, false, true)),
      };
      Reads.Prune(gs.Story.Inbox);
      _snap.Build(gs, facts, Feed, Reads);
    }

    void OpenPhone(bool open)
    {
      PhoneOpen = open;
      if (open)
      {
        var inbox = Sim.Story.Inbox;
        // Opens on the texts when any are unread; the Messages app shows every text, so they all count as read.
        if (Reads.Unread(inbox) > 0) { _phoneApp = 0; _phoneSel = 0; }
        if (_phoneApp == 0) for (int i = 0; i < inbox.Count; i++) Reads.MarkRead(inbox[i].Id);
        Sim.Run.Inbox.MarkRead(); // legacy counter, kept in step for code that still reads it
      }
      _x.Sfx.Play(open ? "phoneOpen" : "phoneClose");
    }

    /// <summary>Phone and hotbar input for one play frame (before look and movement).</summary>
    /// <summary>Hotbar keys (1-5, wheel) and, when the views are off, the IMGUI phone. With <paramref name="driven"/>
    /// the UiRouter owns the phone (UiDriver): PhoneOpen only mirrors it, so gameplay locks the same way.</summary>
    public void TickPhone(float dt, bool driven = false)
    {
      var cb = _x.Combat;
      if (driven)
      {
        var owner = HudOwner.Current;
        PhoneOpen = owner != null && owner.Router.Phone.IsOpen;
        PhoneRaise += ((PhoneOpen ? 1 : 0) - PhoneRaise) * (1f - Mathf.Exp(-12f * dt));
        if (PhoneOpen || _x.Street.SaleOpen) return;
        for (int k = 0; k < 5; k++)
          if (SnowInput.Pressed(DIGITS[k]) && cb.Select(k)) _x.Sfx.Play(k == 0 ? "equipPistol" : k == 1 ? "equipFists" : "click");
        float w = SnowInput.Scroll();
        if (w != 0) cb.Cycle(w < 0 ? 1 : -1);
        return;
      }
      if (SnowInput.Pressed(K.Tab)) OpenPhone(!PhoneOpen);
      PhoneRaise += ((PhoneOpen ? 1 : 0) - PhoneRaise) * (1f - Mathf.Exp(-12f * dt));
      float wheel = SnowInput.Scroll();
      if (PhoneOpen)
      {
        if (SnowInput.Pressed(K.Q) || SnowInput.Pressed(K.Left)) { _phoneApp = (_phoneApp + 3) % 4; _phoneSel = 0; _x.Sfx.Play("click"); }
        if (SnowInput.Pressed(K.E) || SnowInput.Pressed(K.Right)) { _phoneApp = (_phoneApp + 1) % 4; _phoneSel = 0; _x.Sfx.Play("click"); }
        if (_phoneApp == 0) { var inbox = Sim.Story.Inbox; for (int i = 0; i < inbox.Count; i++) Reads.MarkRead(inbox[i].Id); }
        int n = Jobs != null ? Jobs.Count : 0;
        if (SnowInput.Pressed(K.Up) || wheel > 0) { _phoneSel = Mathf.Max(0, _phoneSel - 1); _x.Sfx.Play("click"); }
        if (SnowInput.Pressed(K.Down) || wheel < 0) { _phoneSel = Mathf.Min(Mathf.Max(0, n - 1), _phoneSel + 1); _x.Sfx.Play("click"); }
        if (_phoneApp == 1 && (SnowInput.Pressed(K.Enter) || _x.FireClick()) && _phoneSel < n && Sim.Board.Select(Sim.Story, _phoneSel))
        { string job = JobTitle(Jobs[_phoneSel]); Note(Loc.Format("ui.legacy.note.jobSet", _args.Clear().Set("job", job)), Palette.Gold); _x.Sfx.Play("pop"); }
      }
      else
      {
        for (int k = 0; k < 6; k++)
          if (SnowInput.Pressed(DIGITS[k]))
          {
            if (k == 5) OpenPhone(true);
            else if (cb.Select(k)) _x.Sfx.Play(k == 0 ? "equipPistol" : k == 1 ? "equipFists" : "click");
          }
        if (wheel != 0) cb.Cycle(wheel < 0 ? 1 : -1);
      }
    }

    /// <summary>The phone map's job pick (UiRouter SetWaypoint): the board's active job and a note.</summary>
    public void SelectJob(int i)
    {
      if (Jobs == null || i < 0 || i >= Jobs.Count || !Sim.Board.Select(Sim.Story, i)) return;
      Note(Loc.Format("ui.legacy.note.jobSet", _args.Clear().Set("job", JobTitle(Jobs[i]))), Palette.Gold); _x.Sfx.Play("pop");
    }

    /// <summary>A direction pip on the views' HUD (no-op without them).</summary>
    public static void Pip(PipKind kind, Vector3 source, float seconds = 2f)
    {
      var o = HudOwner.Current; if (o != null) o.Pip(kind, source, seconds);
    }

    // ---- drawing --------------------------------------------------------------------------------

    public void Draw(SnowGame.Scene scene)
    {
      if (_style == null) { _style = new GUIStyle(GUI.skin.label); _style.richText = false; _style.clipping = TextClipping.Overflow; }
      float s = Mathf.Min(Screen.width / VW, Screen.height / VH);
      GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - VW * s) / 2, (Screen.height - VH * s) / 2, 0), Quaternion.identity, new Vector3(s, s, 1));
      var story = Sim.Story;
      switch (scene)
      {
        case SnowGame.Scene.Title: DrawTitle(); break;
        case SnowGame.Scene.Play: DrawHud(); break;
        case SnowGame.Scene.Pause: DrawHud(); Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, 0.5f)); Label(Loc.Get("ui.pause.title"), VW / 2, VH / 2, 52, Color.white, TextAnchor.MiddleCenter, true); Label(Loc.Get("ui.legacy.pause.resume"), VW / 2, VH / 2 + 52, 20, new Color(0.8f, 0.8f, 0.8f), TextAnchor.MiddleCenter); break;
        case SnowGame.Scene.Summary: DrawSummary(); break;
        case SnowGame.Scene.Over:
          Fill(new Rect(0, 0, VW, VH), new Color(0.12f, 0, 0, 0.65f));
          Label(EndText(), VW / 2, VH / 2 - 24, 36, Palette.Alert, TextAnchor.MiddleCenter, true);
          Label(Loc.Format("ui.legacy.over.day", _args.Clear().Set("day", Sim.Clock.Day)), VW / 2, VH / 2 + 40, 24, new Color(0.93f, 0.93f, 0.93f), TextAnchor.MiddleCenter);
          break;
        case SnowGame.Scene.Results:
          Fill(new Rect(0, 0, VW, VH), new Color(0, 0.08f, 0.16f, 0.7f));
          Label(EndText(), VW / 2, VH / 2 - 24, 38, Palette.Good, TextAnchor.MiddleCenter, true);
          Label(Loc.Format("ui.legacy.won.cash", _args.Clear().Set("amount", story.EndAmount)), VW / 2, VH / 2 + 40, 24, new Color(0.93f, 0.93f, 0.93f), TextAnchor.MiddleCenter);
          break;
      }
    }

    string EndText()
    {
      string id = Sim.Run.EndTextId;
      return id == null ? "" : Loc.Format(id, _args.Clear().Set("amount", Sim.Story.EndAmount));
    }

    void RR(Rect r, float radius, Color c) { GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius); }
    void Fill(Rect r, Color c) { GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, 0); }
    void Outline(Rect r, float radius, Color c, float width) { GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, width, radius); }

    void Label(string text, float x, float y, int size, Color c, TextAnchor anchor, bool bold = false)
    {
      _style.fontSize = size; _style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; _style.alignment = anchor; _style.wordWrap = false;
      _style.normal.textColor = c;
      float w = 2000, h = size * 2f;
      float x0 = anchor == TextAnchor.MiddleLeft ? x : anchor == TextAnchor.MiddleRight ? x - w : x - w / 2;
      GUI.Label(new Rect(x0, y - h / 2, w, h), text, _style);
    }

    float Wrapped(string text, Rect r, int size, Color c)
    {
      _style.fontSize = size; _style.fontStyle = FontStyle.Normal; _style.alignment = TextAnchor.UpperLeft; _style.wordWrap = true;
      _style.normal.textColor = c;
      float h = _style.CalcHeight(new GUIContent(text), r.width);
      GUI.Label(new Rect(r.x, r.y, r.width, h), text, _style);
      return h;
    }

    void Diamond(float x, float y, float size, Color c)
    {
      var m = GUI.matrix;
      GUIUtility.RotateAroundPivot(45, new Vector2(x, y));
      Fill(new Rect(x - size / 2, y - size / 2, size, size), c);
      GUI.matrix = m;
    }

    void DrawHud()
    {
      var cb = _x.Combat; float intensity = _x.View.Intensity;
      if (cb.DamageFlash > 0)
      {
        Color red = new Color(1, 0, 0, 0.35f * cb.DamageFlash);
        Fill(new Rect(0, 0, VW, 40), red); Fill(new Rect(0, VH - 40, VW, 40), red); Fill(new Rect(0, 0, 50, VH), red); Fill(new Rect(VW - 50, 0, 50, VH), red);
      }
      if (intensity > 0.5f)
      {
        float k = (intensity - 0.5f) * 2; bool red = ((int)(_x.T * 3)) % 2 == 0;
        Color c = red ? new Color(1, 0.16f, 0.16f, 0.22f * k) : new Color(0.16f, 0.35f, 1, 0.22f * k);
        for (int i = 0; i < 6; i++) Fill(new Rect(red ? i * 40 : VW - (i + 1) * 40, 0, 40, VH), new Color(c.r, c.g, c.b, c.a * (1 - i / 6f)));
        Fill(new Rect(0, 0, VW, VH), new Color(0.05f, 0.06f, 0.1f, 0.12f * intensity));
      }
      DrawCompass(Active);
      if (PhoneRaise < 0.5f)
      {
        DrawCrosshair();
        string pr = _x.Interact.Prompt();
        if (pr != null) { float w = Mathf.Min(760, pr.Length * 8.2f + 40); RR(new Rect(VW / 2 - w / 2, VH / 2 + 40, w, 32), 12, new Color(0.04f, 0.055f, 0.094f, 0.55f)); Label(pr, VW / 2, VH / 2 + 56, 15, Color.white, TextAnchor.MiddleCenter, true); }
        float packT = _x.Interact.PackProgress;
        if (packT > 0) { RR(new Rect(VW / 2 - 100, VH / 2 + 80, 200, 8), 4, new Color(1, 1, 1, 0.2f)); RR(new Rect(VW / 2 - 100, VH / 2 + 80, 200 * packT, 8), 4, Shapes.Hex("#2f7fe0")); }
      }
      DrawHealth(); DrawHotbar(); DrawNotes(); DrawPhone();
      if (Sim.Wanted) Label(Loc.Get("ui.legacy.wanted"), 28, 34, 22, new Color(1, 0.3f, 0.3f), TextAnchor.MiddleLeft, true);
      if (Sim.Police.InStop) { RR(new Rect(VW / 2 - 230, VH / 2 - 120, 460, 48), 14, new Color(0.16f, 0, 0, 0.75f)); Label(Loc.Get("cop.search.hud"), VW / 2, VH / 2 - 96, 17, Palette.Alert, TextAnchor.MiddleCenter, true); }
      if (!_x.Locked && !PhoneOpen) Label(Loc.Get("ui.legacy.clickToLook"), VW / 2, VH - 112, 13, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter);
    }

    // hit marker timing (seconds): body and head hold then fade; a kill pops from a larger scale and lasts longer
    const float HIT_HOLD = 0.15f, HIT_FADE = 0.10f, KILL_TOTAL = 0.35f, KILL_POP = 0.08f, KILL_POP_SCALE = 1.4f;
    static readonly Color HIT_BODY = new Color(1f, 1f, 1f), HIT_HEAD = new Color(1f, 0.86f, 0.2f), HIT_KILL = new Color(1f, 0.25f, 0.25f);

    void DrawCrosshair()
    {
      var feel = _x.Feel;
      Color c = new Color(1, 1, 1, 0.9f);
      if (_x.Combat.Slot == 0 && feel.Aim < 0.5f)
      {
        // the gap is the real spread cone projected to the screen: tan(spread) / tan(vfov / 2) * half the screen height,
        // converted back to the virtual canvas (the canvas is scaled by s)
        float s = Mathf.Min(Screen.width / VW, Screen.height / VH);
        float half = Mathf.Tan(_x.Cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float gap = 3f + Mathf.Tan(feel.CurrentSpread()) / half * (Screen.height * 0.5f) / Mathf.Max(s, 0.0001f);
        Fill(new Rect(VW / 2 + gap, VH / 2 - 1, 8, 2), c); Fill(new Rect(VW / 2 - gap - 8, VH / 2 - 1, 8, 2), c);
        Fill(new Rect(VW / 2 - 1, VH / 2 + gap, 2, 8), c); Fill(new Rect(VW / 2 - 1, VH / 2 - gap - 8, 2, 8), c);
      }
      RR(new Rect(VW / 2 - 2.2f, VH / 2 - 2.2f, 4.4f, 4.4f), 2.2f, new Color(1, 1, 1, 0.95f));
      int hitKind = feel.HitKind; float hitT = feel.HitT;
      float total = hitKind == 2 ? KILL_TOTAL : HIT_HOLD + HIT_FADE;
      if (hitT < total)
      {
        float alpha = Mathf.Clamp01((total - hitT) / HIT_FADE);
        float sc = hitKind == 2 ? Mathf.Lerp(KILL_POP_SCALE, 1f, Mathf.Clamp01(hitT / KILL_POP)) : 1f;
        Color baseC = hitKind == 2 ? HIT_KILL : hitKind == 1 ? HIT_HEAD : HIT_BODY;
        Color hc = new Color(baseC.r, baseC.g, baseC.b, alpha);
        float inner = 8f * sc, len = 8f * sc, w = 2f * (hitKind == 2 ? 1.25f : 1f);
        var m = GUI.matrix; GUIUtility.RotateAroundPivot(45, new Vector2(VW / 2, VH / 2));
        Fill(new Rect(VW / 2 + inner, VH / 2 - w / 2, len, w), hc); Fill(new Rect(VW / 2 - inner - len, VH / 2 - w / 2, len, w), hc);
        Fill(new Rect(VW / 2 - w / 2, VH / 2 + inner, w, len), hc); Fill(new Rect(VW / 2 - w / 2, VH / 2 - inner - len, w, len), hc);
        GUI.matrix = m;
      }
    }

    static readonly string[] COMPASS = { "hud.compass.n", "hud.compass.e", "hud.compass.s", "hud.compass.w" };
    static readonly float[] COMPASS_ANG = { Mathf.PI, Mathf.PI / 2, 0, -Mathf.PI / 2 };

    void DrawCompass(Job j)
    {
      float cw = 520, cx = VW / 2, y = 26;
      Vector3 pos = _x.Motor.Pos;
      RR(new Rect(cx - cw / 2, y - 14, cw, 30), 15, Palette.Panel);
      GUI.BeginGroup(new Rect(cx - cw / 2 + 8, y - 16, cw - 16, 36));
      float ox = -(cx - cw / 2 + 8), oy = -(y - 16);
      float heading = _x.Look.Yaw, pxPerRad = cw / (Mathf.PI * 0.9f);
      for (float a = -Mathf.PI; a < Mathf.PI; a += Mathf.PI / 12)
      {
        float rel = Mathf.DeltaAngle(heading * Mathf.Rad2Deg, a * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        Fill(new Rect(cx + rel * pxPerRad - 1 + ox, y - 2 + oy, 2, 6), new Color(1, 1, 1, 0.45f));
      }
      // north is away from the beach (-z)
      for (int i = 0; i < 4; i++)
      {
        float rel = Mathf.DeltaAngle(heading * Mathf.Rad2Deg, COMPASS_ANG[i] * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        Label(Loc.Get(COMPASS[i]), cx + rel * pxPerRad + ox, y + 1 + oy, 15, i == 0 ? Palette.Gold : Color.white, TextAnchor.MiddleCenter, true);
      }
      var story = Sim.Story;
      var open = Sim.Orders.Open;
      for (int i = 0; i < open.Count; i++)
      {
        var o = open[i];
        if (story.ActiveJob == JobKind.Order && story.ActiveOrderId == o.Id) continue;
        var d = _x.View.DropById(o.DropId); if (d != null) CompassMark(d.pos, new Color(1, 0.44f, 0.66f, 0.85f), 8, heading, cw, cx + ox, y + oy);
      }
      foreach (var c in _x.Cops.Agents) if (c.Mode == CopMode.Hostile || c.Mode == CopMode.Search) CompassMark(c.Pos, new Color(1, 0.3f, 0.3f), 7, heading, cw, cx + ox, y + oy);
      Vector3 tp; float ty; bool has = _x.View.TargetPos(j, out tp, out ty);
      if (has) CompassMark(tp, Palette.Gold, 13, heading, cw, cx + ox, y + oy);
      GUI.EndGroup();
      if (has) { float dist = Vector3.Distance(new Vector3(tp.x, 0, tp.z), new Vector3(pos.x, 0, pos.z)); Label(JobTitle(j) + "  ·  " + Mathf.RoundToInt(dist) + " m", cx, y + 30, 14, Palette.Gold, TextAnchor.MiddleCenter, true); }
    }

    void CompassMark(Vector3 target, Color c, float size, float heading, float cw, float cx, float y)
    {
      Vector3 pos = _x.Motor.Pos;
      float ang = Mathf.Atan2(target.x - pos.x, target.z - pos.z);
      float rel = Mathf.DeltaAngle(heading * Mathf.Rad2Deg, ang * Mathf.Rad2Deg) * Mathf.Deg2Rad;
      float x = cx + Mathf.Clamp(rel / (Mathf.PI * 0.45f), -1, 1) * (cw / 2 - 18);
      Diamond(x, y + 1, size, c);
    }

    void DrawHotbar()
    {
      var cb = _x.Combat; var bag = Sim.Bag; var w = Sim.Wallet;
      int n = 5; float sw = 62, gap = 8, x0 = VW / 2 - (n * sw + (n - 1) * gap) / 2, y = VH - 78;
      int cans = bag.LooseCans, packs = bag.PackCount;
      string[] counts = { !Sim.Player.Pistol.Owned ? "" : cb.ReloadT > 0 ? Loc.Get("hud.reloading") : Loc.Format("hud.ammo", _args.Clear().Set("count", cb.Ammo).Set("reserve", cb.Reserve)), "", cans > 0 ? (cans / (float)Sim.Econ.CansPerBag).ToString("0.0") : "", packs > 0 ? packs.ToString() : "", M(w.Total) };
      for (int k = 0; k < n; k++)
      {
        float x = x0 + k * (sw + gap); bool sel = k == cb.Slot;
        var r = new Rect(x, y, sw, sw);
        RR(r, 10, sel ? new Color(1, 1, 1, 0.28f) : Palette.Panel);
        if (sel) Outline(r, 10, Palette.Gold, 2);
        SlotIcon(k, x + sw / 2, y + sw / 2 - 4);
        Label((k + 1).ToString(), x + 9, y + 11, 11, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleCenter, true);
        if (counts[k] != "") Label(counts[k], x + sw / 2, y + sw - 10, k == 4 ? 11 : 13, Color.white, TextAnchor.MiddleCenter, true);
      }
      float px = x0 + n * (sw + gap) + 12;
      RR(new Rect(px, y + 10, 46, 46), 10, Palette.Panel);
      RR(new Rect(px + 15, y + 17, 16, 28), 4, Shapes.Hex("#dfe6f2")); RR(new Rect(px + 17, y + 20, 12, 20), 2, Shapes.Hex("#2a3550"));
      Label(Loc.Get("ui.legacy.phone.key"), px + 23, y + 66, 11, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter, true);
      int unread = Unread;
      if (unread > 0) { RR(new Rect(px + 33, y + 4, 18, 18), 9, Shapes.Hex("#ff4d6d")); Label(unread.ToString(), px + 42, y + 13, 11, Color.white, TextAnchor.MiddleCenter, true); }
    }

    void SlotIcon(int k, float x, float y)
    {
      switch (k)
      {
        case 0: RR(new Rect(x - 16, y - 8, 28, 9), 3, Shapes.Hex("#3a4050")); RR(new Rect(x - 6, y - 2, 9, 16), 3, Shapes.Hex("#ff8a3d")); break;
        case 1: RR(new Rect(x - 13, y - 9, 26, 18), 8, Shapes.Hex("#f2c49b")); for (int i = -1; i < 2; i++) Fill(new Rect(x + i * 7, y - 9, 1.5f, 8), Shapes.Hex("#c9946a")); break;
        case 2: RR(new Rect(x - 14, y - 8, 28, 16), 3, Shapes.Hex("#f4f4f4")); Fill(new Rect(x - 14, y - 2, 28, 3), Shapes.Hex("#c8c8c8")); break;
        case 3:
          RR(new Rect(x - 15, y - 9, 30, 18), 3, Shapes.Hex("#1d559c"));
          for (int i = 0; i < 6; i++) RR(new Rect(x - 12 + (i % 3) * 9, y - 6 + (i / 3) * 7, 6, 6), 3, i < 3 ? Shapes.Hex("#ff6fa8") : Shapes.Hex("#d6dde6"));
          break;
        case 4: RR(new Rect(x - 15, y - 8, 30, 16), 3, Shapes.Hex("#6fcf6f")); Outline(new Rect(x - 5, y - 5, 10, 10), 5, Shapes.Hex("#3f9a3f"), 2); break;
      }
    }

    void DrawHealth()
    {
      float h = Mathf.Max(0, _x.Combat.Health / _x.Combat.MaxHealth), x = 28, y = VH - 46;
      RR(new Rect(x - 6, y - 14, 220, 32), 12, Palette.Panel);
      RR(new Rect(x, y - 7, 9, 9), 4.5f, Shapes.Hex("#ff5d73")); RR(new Rect(x + 7, y - 7, 9, 9), 4.5f, Shapes.Hex("#ff5d73"));
      Diamond(x + 8, y + 1, 10, Shapes.Hex("#ff5d73"));
      RR(new Rect(x + 28, y - 5, 170, 10), 5, new Color(1, 1, 1, 0.18f));
      if (h > 0.01f) RR(new Rect(x + 28, y - 5, 170 * h, 10), 5, h < 0.35f ? new Color(1, 0.3f, 0.3f) : Shapes.Hex("#7ef0a0"));
    }

    void DrawNotes()
    {
      float y = 96;
      foreach (var n in _notes)
      {
        float a = Mathf.Min(1, n.t * 2), w = Mathf.Min(460, n.msg.Length * 8 + 40);
        RR(new Rect(VW - w - 20, y - 15, w, 30), 10, new Color(0.04f, 0.055f, 0.094f, 0.6f * a));
        Label(n.msg, VW - 34, y, 14, new Color(n.color.r, n.color.g, n.color.b, a), TextAnchor.MiddleRight, true);
        y += 36;
      }
    }

    void DrawPhone()
    {
      float r = PhoneRaise; if (r < 0.02f) return;
      var story = Sim.Story; var clock = Sim.Clock;
      float pw = 330, ph = 560, x = VW - pw - 70, y = VH - ph * r + 40 * (1 - r) - 10;
      RR(new Rect(x + 60, y + ph - 40, 240, 200), 100, Shapes.Hex("#f2c49b"));
      RR(new Rect(x - 10, y - 10, pw + 20, ph + 20), 40, Shapes.Hex("#14161d"));
      RR(new Rect(x, y, pw, ph), 32, Shapes.Hex("#0d1220"));
      RR(new Rect(x + pw / 2 - 40, y + 10, 80, 18), 9, Shapes.Hex("#14161d"));
      Label(GameContext.Clock(clock.MinuteOfDay), x + 34, y + 20, 13, Color.white, TextAnchor.MiddleLeft, true);
      Label(Loc.Format("ui.legacy.phone.day", _args.Clear().Set("day", clock.Day)), x + pw - 30, y + 20, 13, Color.white, TextAnchor.MiddleRight, true);
      float tw = (pw - 24) / APPS.Length;
      for (int i = 0; i < APPS.Length; i++)
      {
        bool sel = i == _phoneApp;
        RR(new Rect(x + 12 + i * tw, y + 42, tw - 6, 34), 12, sel ? Shapes.Hex("#2f7fe0") : Shapes.Hex("#1b2236"));
        Label(Loc.Get(APPS[i]), x + 12 + i * tw + (tw - 6) / 2, y + 59, 13, sel ? Color.white : Shapes.Hex("#9fb0d0"), TextAnchor.MiddleCenter, true);
      }
      float cx = x + 18, top = y + 96, cw = pw - 36, yy = top, bottom = y + ph - 44;
      Color sub = Shapes.Hex("#a9b5cf"), card = Shapes.Hex("#1b2236");
      if (_phoneApp == 0)
      {
        foreach (var m in story.Inbox)
        {
          string msg = MessageText(m);
          _style.fontSize = 13; _style.wordWrap = true;
          float th = _style.CalcHeight(new GUIContent(msg), cw - 24), bh = 30 + th;
          if (yy + bh > bottom) break;
          bool vince = m.From == LegacyText.Vince, cop = m.From == RaidText.FromPike || m.From == RaidText.FromScanner;
          RR(new Rect(cx, yy, cw, bh), 14, vince ? Shapes.Hex("#3a1f26") : cop ? Shapes.Hex("#1f2a46") : Shapes.Hex("#202a3d"));
          Label(FromName(m.From), cx + 12, yy + 14, 13, vince ? Shapes.Hex("#ff9a8a") : cop ? Shapes.Hex("#8fb4ff") : Palette.Gold, TextAnchor.MiddleLeft, true);
          Label("day " + m.Day + " " + GameContext.Clock(m.Minute), cx + cw - 12, yy + 14, 11, Shapes.Hex("#7f8aa6"), TextAnchor.MiddleRight);
          Wrapped(msg, new Rect(cx + 12, yy + 24, cw - 24, th), 13, Shapes.Hex("#e6ebf5"));
          yy += bh + 8;
        }
      }
      else if (_phoneApp == 1)
      {
        int n = Jobs != null ? Jobs.Count : 0;
        _phoneSel = Mathf.Min(_phoneSel, Mathf.Max(0, n - 1));
        for (int i = 0; i < n && yy + 54 <= bottom; i++)
        {
          var jb = Jobs[i]; bool sel = i == _phoneSel, act = jb.Is(story.ActiveJob, story.ActiveOrderId);
          RR(new Rect(cx, yy, cw, 54), 14, sel ? Shapes.Hex("#2a3a5e") : card);
          if (act) RR(new Rect(cx, yy, 6, 54), 3, Palette.Gold);
          Label(JobTitle(jb), cx + 16, yy + 18, 14, jb.Hot ? Palette.Alert : Color.white, TextAnchor.MiddleLeft, true);
          Label(JobSub(jb), cx + 16, yy + 38, 12, sub, TextAnchor.MiddleLeft);
          if (act) Label(Loc.Get("ui.legacy.job.active"), cx + cw - 12, yy + 18, 11, Palette.Gold, TextAnchor.MiddleRight, true);
          yy += 62;
        }
        Label(Loc.Get("ui.legacy.jobs.help"), x + pw / 2, y + ph - 30, 11, Shapes.Hex("#7f8aa6"), TextAnchor.MiddleCenter);
      }
      else if (_phoneApp == 2)
      {
        var w = Sim.Wallet; var dex = Sim.Dex.State; var legacy = Sim.Legacy;
        BankRow(cx, ref yy, cw, card, sub, Loc.Get("ui.legacy.bank.dirty"), M(w.Dirty), "#ffe36e");
        BankRow(cx, ref yy, cw, card, sub, Loc.Get("ui.legacy.bank.clean"), M(w.Clean), "#9ff59a");
        BankRow(cx, ref yy, cw, card, sub, Loc.Get("ui.legacy.bank.debt"), M(legacy.DebtTotal() - story.DebtPaid), "#ff9a8a");
        int nd; long amt; if (legacy.NextDebt(clock.Day, out nd, out amt)) BankRow(cx, ref yy, cw, card, sub, Loc.Get("ui.legacy.bank.next"), Loc.Format("ui.legacy.bank.nextValue", _args.Clear().Set("amount", amt).Set("day", nd)), "#ffffff");
        BankRow(cx, ref yy, cw, card, sub, Loc.Get("ui.legacy.bank.bag"), Loc.Format("ui.legacy.bank.bagValue", _args.Clear().Set("cans", Sim.Bag.LooseCans).Set("packs", Sim.Bag.PackCount).Set("max", Sim.Bag.Capacity)), "#ffffff");
        BankRow(cx, ref yy, cw, card, sub, Loc.Get("ui.legacy.bank.rep"), Loc.Int(Sim.Orders.Rep), "#ffffff");
        if (dex.Hired) BankRow(cx, ref yy, cw, card, sub, Loc.Get("name.dex"), dex.Jailed ? Loc.Get("ui.legacy.bank.dexJailed") : Loc.Format("ui.legacy.bank.dexValue", _args.Clear().Set("count", dex.Stock.Count).Set("amount", dex.Box)), "#c9a6ff");
      }
      else
      {
        var police = Sim.Police;
        Bar(cx, ref yy, cw, Loc.Get("ui.legacy.heat.suspicion"), Sim.Suspicion01, police.Wanted ? new Color(1, 0.3f, 0.3f) : Shapes.Hex("#ffb347"), police.Wanted ? Loc.Get("ui.legacy.wanted") : Loc.Format("ui.legacy.heat.percent", _args.Clear().Set("n", Mathf.RoundToInt(police.Suspicion))));
        foreach (var id in new[] { StashState.MotelId, StashState.GarageId })
        {
          var sh = Sim.Stash(id); if (sh == null || !sh.State.Owned) continue;
          Bar(cx, ref yy, cw, Loc.Get(id == StashState.MotelId ? "ui.legacy.heat.motel" : "ui.legacy.heat.garage"), (float)(sh.State.Heat / Sim.RaidRules.RaidLine), Shapes.Hex("#ff6f6f"), Loc.Format("ui.legacy.heat.stock", _args.Clear().Set("cans", sh.LooseCans).Set("packs", sh.PackCount)));
        }
        Label(Loc.Format("ui.legacy.heat.strikes", _args.Clear().Set("count", story.Strikes).Set("max", Sim.Legacy.Strikes)), cx + 14, yy + 14, 14, story.Strikes > 0 ? Shapes.Hex("#ff9a8a") : Color.white, TextAnchor.MiddleLeft, true);
        var raid = Sim.Raids.Active;
        if (raid != null) Label(Loc.Format("ui.legacy.heat.raid", _args.Clear().Set("stash", Loc.Get(raid.StashId == StashState.GarageId ? "ui.stash.garage" : "ui.stash.motel")).Set("time", raid.At % GameClock.SecondsPerDay / 60)), cx + 14, yy + 40, 14, Palette.Alert, TextAnchor.MiddleLeft, true);
        if (!Sim.Bribed) Label(Loc.Format("ui.legacy.heat.pike", _args.Clear().Set("amount", (long)_x.C.bribePrice)), cx + 14, yy + 66, 12, sub, TextAnchor.MiddleLeft);
      }
      Label(Loc.Get("ui.legacy.phone.help"), x + pw / 2, y + ph - 12, 11, Shapes.Hex("#7f8aa6"), TextAnchor.MiddleCenter);
    }

    void BankRow(float cx, ref float yy, float cw, Color card, Color sub, string left, string right, string hex)
    {
      RR(new Rect(cx, yy, cw, 44), 12, card);
      Label(left, cx + 14, yy + 22, 13, sub, TextAnchor.MiddleLeft);
      Label(right, cx + cw - 14, yy + 22, 15, Shapes.Hex(hex), TextAnchor.MiddleRight, true);
      yy += 52;
    }

    void Bar(float cx, ref float yy, float cw, string title, float v, Color c, string right)
    {
      RR(new Rect(cx, yy, cw, 62), 12, Shapes.Hex("#1b2236"));
      Label(title, cx + 14, yy + 18, 13, Color.white, TextAnchor.MiddleLeft, true);
      Label(right, cx + cw - 14, yy + 18, 12, Shapes.Hex("#a9b5cf"), TextAnchor.MiddleRight);
      RR(new Rect(cx + 14, yy + 36, cw - 28, 12), 6, new Color(1, 1, 1, 0.12f));
      if (v > 0.01f) RR(new Rect(cx + 14, yy + 36, (cw - 28) * Mathf.Min(1, v), 12), 6, c);
      yy += 70;
    }

    // ---- screens --------------------------------------------------------------------------------

    void Logo(float x, float y, float size)
    {
      // a snowy peak: white body with a blue cap
      Diamond(x, y + size * 0.3f, size * 1.25f, Shapes.Hex("#eaf7ff"));
      Fill(new Rect(x - size, y + size * 0.3f, size * 2, size), new Color(0, 0, 0, 0));
      Diamond(x, y - size * 0.3f, size * 0.5f, Shapes.Hex("#2f7fe0"));
    }

    static readonly string[] TITLE_LINES = {
      "ui.legacy.title.controls1", "ui.legacy.title.controls2", "ui.legacy.title.controls3", "ui.legacy.title.controls4" };

    void DrawTitle()
    {
      Fill(new Rect(0, 0, VW, VH), new Color(0.04f, 0.055f, 0.11f, 0.35f));
      Logo(VW / 2, 110, 40);
      Label(Loc.Get("ui.title.name"), VW / 2, 220, 110, Shapes.Hex("#eaf7ff"), TextAnchor.MiddleCenter, true);
      Label(Loc.Get("ui.title.tag"), VW / 2, 290, 24, Color.white, TextAnchor.MiddleCenter, true);
      RR(new Rect(VW / 2 - 430, 340, 860, 230), 18, new Color(0.04f, 0.055f, 0.11f, 0.75f));
      for (int i = 0; i < TITLE_LINES.Length; i++) Label(Loc.Get(TITLE_LINES[i]), VW / 2, 378 + i * 38, 17, Shapes.Hex("#e6ebf5"), TextAnchor.MiddleCenter);
      Label(Loc.Format("ui.legacy.title.goal", _args.Clear().Set("amount", Sim.Legacy.DebtTotal()).Set("days", Sim.Legacy.Days)), VW / 2, 540, 18, Palette.Gold, TextAnchor.MiddleCenter, true);
      Label(Loc.Get("ui.legacy.title.start"), VW / 2, 640, 28, Color.white, TextAnchor.MiddleCenter, true);
      if (TitleCanContinue) Label(Loc.Get("ui.menu.continue"), VW / 2, 682, 20, Palette.Gold, TextAnchor.MiddleCenter, true);  // C (writer: a "{continue:key} Continue" id)
    }

    void DrawSummary()
    {
      var story = Sim.Story; var st = story.SummaryStats; var w = Sim.Wallet; var legacy = Sim.Legacy;
      RR(new Rect(VW / 2 - 330, 60, 660, 600), 18, new Color(0.04f, 0.055f, 0.11f, 0.85f));
      Label(Loc.Format("ui.legacy.summary.title", _args.Clear().Set("day", story.SummaryDay)), VW / 2, 150, 40, Color.white, TextAnchor.MiddleCenter, true);
      string[,] rows = {
        { "ui.legacy.summary.sold", st.Dealer > 0 ? Loc.Format("ui.legacy.summary.soldDex", _args.Clear().Set("count", st.Sold).Set("dex", st.Dealer)) : Loc.Int(st.Sold) },
        { "ui.legacy.summary.earned", M(st.Earned) }, { "ui.legacy.summary.laundered", M(st.Laundered) }, { "ui.legacy.summary.spent", M(st.Spent) },
        { "ui.legacy.summary.seized", Loc.Int(st.Seized) },
        { "ui.legacy.summary.paid", story.SummaryDue > 0 ? M(story.SummaryDue) : Loc.Get("ui.legacy.summary.nothingDue") },
        { "ui.legacy.summary.cash", Loc.Format("ui.legacy.summary.cashValue", _args.Clear().Set("dirty", w.Dirty).Set("clean", w.Clean)) },
        { "ui.legacy.bank.debt", M(legacy.DebtTotal() - story.DebtPaid) } };
      for (int i = 0; i < rows.GetLength(0); i++)
      {
        Label(Loc.Get(rows[i, 0]), VW / 2 - 20, 232 + i * 40, 21, Shapes.Hex("#aab3c7"), TextAnchor.MiddleRight);
        Label(rows[i, 1], VW / 2 + 20, 232 + i * 40, 21, Color.white, TextAnchor.MiddleLeft, true);
      }
      int nd; long amt;
      Label(legacy.NextDebt(story.SummaryDay + 1, out nd, out amt) ? Loc.Format("ui.legacy.summary.next", _args.Clear().Set("amount", amt).Set("day", nd)) : Loc.Get("ui.legacy.summary.noMore"), VW / 2, 580, 21, Palette.Gold, TextAnchor.MiddleCenter, true);
      Label(Loc.Get("ui.legacy.summary.continue"), VW / 2, 625, 18, Shapes.Hex("#cfd6e6"), TextAnchor.MiddleCenter);
    }
  }
}
