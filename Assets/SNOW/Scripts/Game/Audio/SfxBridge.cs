// PROTOTYPE - NOT FOR PRODUCTION
// M1-19 part 2: Sim events -> sounds, stingers, music state and captions. Sfx.Tick(context) runs this once per
// frame from SnowGame.Update, just before DrainEvents(): it reads the frame's events from SimHost.Events by
// index (it never drains, so the HUD still gets every event), then polls police/raid state for the music
// state, the siren and the ambience. Everything here is reachable from the Sim alone; sounds that need a
// Game controller (shots, hits, footsteps, menus, shop doors) stay at their call sites
// (docs/studio/wave3/M1-19-callsites.md, part 2). M1-19 cuts: the pat-down (searchPat) and the hide ring
// (hideEnter, hideTick by quarter, hideBroken) come as Sound cues from Search/Escape; hideLoop follows grey stars.
// De-dup: each id the bridge plays (or decides is its own) is claimed for the rest of the frame, so a
// controller that still plays it for the same event is swallowed instead of doubling.
using UnityEngine;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Police;
  using Snow.Sim.Story;
  using Snow.Sim.Events;

  public sealed class SfxBridge
  {
    const float LostLickSecs = 4f;      // "lost" music before roam
    const float RadioGapSecs = 1.5f;    // copRadio at most this often
    const float SirenCaptionSecs = 2f;  // keep the siren caption alive while it sounds
    const float KnownOnDelay = 0.9f;    // knownOn after starsCleared
    const float KnownMin = 0.05f;       // Known K (0..1) that counts as "known"
    const float BarkHeight = 1.6f;

    readonly GameContext _x;
    GameState _state;          // reset when a new game replaces the state
    int _stars;                // stars as last reported by StarsChanged
    bool _known, _sirenOn, _lostAsked, _hideLoop;
    static readonly float[] HideTickPitch = { 1f, 1.06f, 1.12f, 1.19f };  // quarters 1..4 of the hide ring
    float _lostT, _radioT = -100f, _sirenCapT = -100f;
    bool _specific;            // a specific sound already covered this frame's generic "bad"/"win"
    string _genericCue;        // this frame's generic "bad"/"win" Sound cue, if any

    public SfxBridge(GameContext x) { _x = x; }

    Sfx S => _x.Sfx;
    Captions Cap => _x.Sfx.Captions;

    public void Tick()
    {
      var sim = _x.Sim;
      if (!ReferenceEquals(sim.State, _state)) Reset(sim);
      float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

      _specific = false; _genericCue = null;
      var q = sim.Events;
      for (int i = 0; i < q.Count; i++) OnEvent(q[i]);
      if (_genericCue != null)
      {
        string id = _genericCue == PoliceText.CueBad ? "alert" : "win";
        if (!_specific) Generic(id);
        S.Claim(id);  // the HUD's passthrough of the same cue is swallowed either way
      }

      if (!sim.Ticker.Paused) PlayState(sim, dt);  // menus keep SnowGame's "silent"; pause keeps the last state
      else HideLoop(false);
    }

    void Reset(SimHost sim)
    {
      _state = sim.State;
      _stars = sim.Police.Stars(sim.Law.Tuning);
      _known = sim.Police.Known >= KnownMin;
      _lostT = 0f; _sirenOn = false;
      S.SetSirenAt(null);
      _hideLoop = false; S.StopLoop("hideLoop");
      Cap.Clear();
    }

    // ---- helpers --------------------------------------------------------------------------------

    /// <summary>Plays id unless something already played it this frame, then claims it for the frame.</summary>
    void P(string id) { if (!S.FiredThisFrame(id)) S.Play(id); S.Claim(id); _specific = true; }
    void PAt(string id, Vector3 pos) { if (!S.FiredThisFrame(id)) S.PlayAt(id, pos); S.Claim(id); _specific = true; }
    void Beat(string id) { if (!S.FiredThisFrame(id)) S.PlayOnBeat(id); S.Claim(id); _specific = true; }

    static Vector3 At(V2 p) => new Vector3(p.X, BarkHeight, p.Z);
    static bool HasPos(V2 p) => p.X != 0f || p.Z != 0f;
    static bool Ends(string s, string tail) => s != null && s.EndsWith(tail, System.StringComparison.Ordinal);
    static bool IsDex(string from) => from == "dex" || from == RaidText.FromDealer;

    void Radio(string captionId)
    {
      float now = Time.unscaledTime;
      if (now - _radioT >= RadioGapSecs) { _radioT = now; P("copRadio"); }
      else S.Claim("copRadio");
      if (captionId != null) Cap.Push(captionId, true);
    }

    Vector3? StopCopPos()
    {
      var p = _x.Sim.Police;
      var c = p.InStop ? p.Cop(p.StopCopId) : null;
      return c != null ? GameContext.ToUnity(c.Pos) + Vector3.up * BarkHeight : (Vector3?)null;
    }

    // ---- events ---------------------------------------------------------------------------------

    void OnEvent(in SimEvent e)
    {
      switch (e.Kind)
      {
        case SimEventKind.Text: OnText(e); break;
        case SimEventKind.Note: OnNote(e); break;
        case SimEventKind.Sound: OnSound(e); break;
        case SimEventKind.StarsChanged: OnStars(e.Value); break;
        case SimEventKind.OrderAdded:
          if (!S.FiredThisFrame("orderIn")) { P("orderIn"); Cap.Push("cap.order", false, e.From); }
          break;
        case SimEventKind.OrderClosed: OnOrderClosed(e); break;
        case SimEventKind.ItemBought: P("register"); break;
        case SimEventKind.Dispatch: Radio("cap.dispatch"); break;
        case SimEventKind.SearchArea: Radio(null); break;
        case SimEventKind.CaughtOutcome: OnCaught(e.Cue); break;
        case SimEventKind.Saved: P("saveChime"); break;
      }
    }

    void OnText(in SimEvent e)
    {
      string t = e.Text;
      if (t == RaidText.DealerJailed) { P("alert"); S.Claim("textDex"); Cap.Push("cap.dealer.jailed", true); return; }
      if (t != null && t.Contains(".order.")) { P("orderIn"); S.Claim("textOther"); S.Claim("textDex"); Cap.Push("cap.order", false, e.From); return; }
      if (IsDex(e.From)) { P("textDex"); S.Claim("textOther"); }
      else { P("textOther"); S.Claim("textDex"); }
      Cap.Push("cap.phone.text", false, e.From);
      if (Ends(t, ".trustUp")) { S.PlayAfter("trustUp", 0.35f); S.Claim("trustUp"); }
      else if (Ends(t, ".trustDown") || Ends(t, ".cold") || Ends(t, ".leave")) { S.PlayAfter("trustDown", 0.35f); S.Claim("trustDown"); }
      else if (Ends(t, ".snitch")) { S.PlayAfter("custCallsCops", 0.35f); S.Claim("custCallsCops"); Cap.Push("cap.caller", true); }
      else if (t == "dex.debt.late" || t == "dex.debt.vig" || t == "dex.debt.cut") { S.PlayAfter("uiDeny", 0.3f); }
      else if (t == RaidText.Warning) { S.PlayAfter("alert", 0.3f); S.Claim("alert"); }
    }

    void OnNote(in SimEvent e)
    {
      switch (e.Text)
      {
        case PoliceText.Wanted:
          S.Claim("alert");  // the StarsChanged in the same frame lands the star stinger on the beat
          Cap.Push("cap.wanted", true);
          _specific = true;
          break;
        case PoliceText.Stop:
          {
            var at = StopCopPos();
            if (at.HasValue) { PAt("copHey", at.Value); Cap.PushAt(PoliceText.Stop, at.Value, true); }
            else { P("copHey"); Cap.Push(PoliceText.Stop, true); }
            S.PlayAfter("searchStart", 0.4f); S.Claim("searchStart");
            S.Claim("alert");
            break;
          }
        case PoliceText.SearchClean: P("searchClean"); Cap.Push(PoliceText.SearchClean); break;
        case PoliceText.Lost: Cleared(); break;
        case PoliceText.Slipped: _specific = true; break;
        case PoliceText.Investigate: case PoliceText.LostSight: case PoliceText.Fled: case PoliceText.HeardShot:
          Cap.Push(e.Text, true); break;
        case PoliceText.Resighted:
          P("copRecognize"); Cap.Push(PoliceText.Resighted, true); break;
        case PoliceText.Called: P("custCallsCops"); Radio("cap.caller"); break;
        case PoliceText.BackupClosing: Radio("cap.backup"); break;
        case PoliceText.OfficerDown: Radio("cap.officerDown"); break;
        case RaidText.SquadMoving: P("alert"); Radio("cap.raid"); break;
        case "note.dex.front": P("bagReceived"); break;
        case "note.dex.paid": P("debtCleared"); break;
        case "note.pistol.bought": P("pistolBuy"); S.Claim("register"); break;
        case "note.snitch": P("custCallsCops"); Cap.Push("cap.caller", true); break;
        case "note.busted.search": _specific = true; break;  // CaughtOutcome plays it
        case "steve.approach.01": P("talkBlip"); break;
      }
    }

    void OnSound(in SimEvent e)
    {
      string cue = e.Cue;
      if (string.IsNullOrEmpty(cue)) return;
      bool hasPos = HasPos(e.Pos);
      Vector3 at = At(e.Pos);
      if (cue == PoliceText.CueBad || cue == PoliceText.CueWin)  // generic: only when nothing specific covered it
      {
        _genericCue = cue;
        return;
      }
      if (cue.StartsWith("cop.", System.StringComparison.Ordinal)) { Bark(cue, at, hasPos); return; }
      if (cue.StartsWith(EventDirector.CueStart, System.StringComparison.Ordinal)) { P("pop"); return; }
      if (cue.StartsWith(EventDirector.CueEnd, System.StringComparison.Ordinal)) return;
      if (cue == PoliceText.CueHideTick)
      {
        float pitch = HideTickPitch[Mathf.Clamp(e.Value, 1, HideTickPitch.Length) - 1];
        if (!S.FiredThisFrame(cue)) S.Play(cue, pitch);
        S.Claim(cue);
        return;
      }
      if (cue == PoliceText.CueSearchPat || cue == PoliceText.CueHideEnter || cue == PoliceText.CueHideBroken)
      {
        // feedback, not a verdict: they leave a same-frame generic "bad"/"win" alone (no _specific)
        if (!S.FiredThisFrame(cue)) S.Play(cue);
        S.Claim(cue);
        return;
      }
      if (S.Has(cue)) { if (hasPos) PAt(cue, at); else P(cue); }
    }

    /// <summary>A cop bark (CopBrain): the caption is the bark text itself; the sound by brain state.</summary>
    void Bark(string bark, Vector3 at, bool hasPos)
    {
      if (hasPos) Cap.PushAt(bark, at, true); else Cap.Push(bark, true);
      string id = null;
      if (bark.StartsWith("cop.notice", System.StringComparison.Ordinal) || bark.StartsWith("cop.stop", System.StringComparison.Ordinal)
          || bark.StartsWith("cop.suspect", System.StringComparison.Ordinal) || bark.StartsWith("cop.dropIt", System.StringComparison.Ordinal))
        id = _known ? "copRecognize" : "copHey";
      else if (bark.StartsWith("cop.backup", System.StringComparison.Ordinal)) { Radio(null); return; }
      if (id == null) { _specific = true; return; }
      if (hasPos) PAt(id, at); else P(id);
    }

    /// <summary>"bad" is danger (alert bus); "win" stays the milestone fanfare (day won, run won).</summary>
    void Generic(string id)
    {
      if (!S.FiredThisFrame(id)) S.Play(id);
      if (id == "alert") Cap.Push("cap.alert", true);
    }

    void OnStars(int stars)
    {
      int prev = _stars; _stars = stars;
      if (stars > prev) { Beat("starGain" + Mathf.Clamp(stars, 1, 3)); Cap.Push("cap.stars.up", true, null, stars); }
      else if (stars < prev)
      {
        if (stars <= 0) Cleared();
        else { P("starLost" + Mathf.Clamp(prev, 1, 3)); Cap.Push("cap.stars.down", false, null, stars); }
      }
    }

    /// <summary>All stars gone: the cleared sting, the "lost" lick on the music, knownOn after if Known.</summary>
    void Cleared()
    {
      if (S.FiredThisFrame("starsCleared")) { S.Claim("starsCleared"); return; }
      P("starsCleared"); S.Claim("win");
      Cap.Push("cap.stars.cleared");
      _lostT = LostLickSecs;
      if (_x.Sim.Police.Known >= KnownMin) { S.PlayAfter("knownOn", KnownOnDelay); _known = true; Cap.Push("cap.known", true); }
    }

    void OnOrderClosed(in SimEvent e)
    {
      switch (e.Cue)
      {
        case OrderBoard.CueDelivered: P("saleAccept"); break;
        case OrderBoard.CueMissed: P("trustDown"); break;
        case Regulars.CueRefused: P("saleRefuse"); break;
        case Regulars.CueLeft: P("trustDown"); break;
        case Regulars.CueSnitch: P("custCallsCops"); Cap.Push("cap.caller", true); break;
      }
    }

    void OnCaught(string cue)
    {
      switch (cue)
      {
        case Caught.CueArrest: P("alert"); Cap.Push("cap.arrest", true); break;
        case Caught.CueBusted: P("searchFound"); Cap.Push("cap.search.found", true); break;
        case Caught.CueKo: P("playerPunched"); break;
        case Caught.CueWarning: P("searchClean"); break;
      }
    }

    // ---- state: music, suspicion, siren, ambience -------------------------------------------------

    void PlayState(SimHost sim, float dt)
    {
      var police = sim.Police;
      int stars = police.Stars(sim.Law.Tuning);
      float susp = sim.Suspicion01;
      bool known = police.Known >= KnownMin;
      if (_known && !known) S.Play("knownFade");
      _known = known;
      if (stars > 0) _lostT = 0f; else _lostT -= dt;

      string state;
      if (stars > 0) state = police.Searching ? "hiding" : stars >= 3 ? "star3" : stars == 2 ? "star2" : "star1";
      else if (police.InStop || police.AnySearching) state = "search";
      else if (sim.Raids.Active != null) state = "raid";
      else if (_lostT > 0f) state = "lost";
      else if (susp > 0f) state = "suspicion";
      else if (known) state = "known";
      else state = "roam";
      // escalation lands on the next beat, de-escalation on the next bar (MusicDirector). "lost" is asked for
      // once: the director plays its one-bar lick on the downbeat and returns to roam by itself.
      if (state != "lost") { S.SetMusicState(state); _lostAsked = false; }
      else if (!_lostAsked) { S.SetMusicState(state); _lostAsked = true; }
      if (susp > 0f) S.SetSuspicion(susp);

      Siren(police, stars);
      HideLoop(stars > 0 && police.Searching);  // the hide ring is up (HudSnapshot.StarsGrey)
      if (_x.Cam != null) S.SetAmbienceAt(_x.Cam.transform.position, sim.HourOfDay);
    }

    /// <summary>hideLoop while the hide ring shows (it also caps the world bus HF); edge-triggered.</summary>
    void HideLoop(bool on)
    {
      if (on == _hideLoop) return;
      _hideLoop = on;
      if (on) S.StartLoop("hideLoop"); else S.StopLoop("hideLoop");
    }

    /// <summary>Siren at the nearest hostile cop from 2 stars, yelp at 3+; off below 2 (legacy has one star: no siren).</summary>
    void Siren(PoliceState police, int stars)
    {
      Vector3? at = null;
      if (stars >= 2 && _x.Cam != null)
      {
        Vector3 me = _x.Cam.transform.position; float best = float.MaxValue;
        var cops = police.Cops;
        for (int i = 0; i < cops.Count; i++)
        {
          var c = cops[i];
          if (c.Mode != CopMode.Hostile && c.Mode != CopMode.Raid) continue;
          Vector3 p = GameContext.ToUnity(c.Pos);
          float d = (p - me).sqrMagnitude;
          if (d < best) { best = d; at = p + Vector3.up * BarkHeight; }
        }
      }
      S.SetSirenAt(at, stars >= 3);
      float now = Time.unscaledTime;
      if (at.HasValue && (!_sirenOn || now - _sirenCapT >= SirenCaptionSecs))
      {
        _sirenCapT = now;
        Cap.PushAt(stars >= 3 ? "cap.siren.yelp" : "cap.siren", at.Value, true);
      }
      _sirenOn = at.HasValue;
    }
  }
}
