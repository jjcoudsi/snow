// M1-17: the in-play HUD as UI Toolkit (GAME_PLAN 11.2): stars + hide ring + Known + clock (top-left),
// compass + objective (top-centre), crosshair + prompt (centre), cop eyes (world to screen), notes (right),
// search banner + captions (above the hotbar), health (bottom-left, only when hurt), hotbar 1-4
// (bottom-centre, dims when idle), cash dirty/clean + phone badge (bottom-right), "Saved" disc.
// Reads the M1-16 HudSnapshot; every element is built once and cached; updates compare before they set.
using UnityEngine;
using UnityEngine.UIElements;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Police;
  using Snow.Sim.Story;
  using Snow.Sim.Text;
  using Snow.Sim.UI;
  using static ViewKit;

  public enum PipKind { Damage, Gunfire, Whistle, Siren }

  struct DirPip { public PipKind Kind; public Vector3 Source; public float Left, Life; }

  public sealed class HudView
  {
    public const int EyePool = 16;
    const float CompassW = 620f, CompassHalf = CompassW * 0.5f, CompassFovRad = Mathf.PI * 0.9f;
    const float HitHold = 0.15f, HitFade = 0.10f, KillTotal = 0.35f, KillPop = 0.08f, KillPopScale = 1.4f;
    const float CopHeadM = 2.45f, EyeEdge = 30f;

    public readonly VisualElement Root;
    readonly GameContext _x;
    readonly LocArgs _args = new LocArgs(8);
    readonly IdText _ids = new IdText();
    readonly MoneyText _dirty = new MoneyText(), _clean = new MoneyText(), _cashSlot = new MoneyText();
    readonly IntText _count = new IntText(null), _dist = new IntText("hud.compass.dist"), _badge = new IntText("hud.phone.badge");

    // heat
    readonly StarIcon[] _stars = new StarIcon[HudSnapshot.StarCap];
    readonly RingIcon _hide;
    readonly VisualElement _known, _knownFill;
    readonly Label _knownLabel, _clock;
    int _knownPct = -1, _clockMin = -1, _clockDay = -1;
    // compass + objective
    readonly Label[] _letters = new Label[4];
    static readonly float[] LetterAng = { Mathf.PI, Mathf.PI / 2, 0f, -Mathf.PI / 2 }; // N is away from the beach (-z)
    static readonly string[] LetterIds = { "hud.compass.n", "hud.compass.e", "hud.compass.s", "hud.compass.w" };
    readonly ShapeIcon _mark;
    readonly VisualElement _objective;
    readonly Label _objTitle, _objSub;
    int _objKey = int.MinValue, _distM = -1;
    // centre
    readonly VisualElement _cross, _hit;
    readonly VisualElement[] _arms = new VisualElement[4], _hitArms = new VisualElement[4];
    readonly Label _prompt;
    readonly VisualElement _promptWrap, _pack, _packFill;
    // eyes
    readonly EyeIcon[] _eyes = new EyeIcon[EyePool];
    // notes
    readonly Label[] _notes = new Label[NoteFeed.Max];
    readonly int[] _noteKey = new int[NoteFeed.Max];
    // banner, captions, saved
    readonly VisualElement _bannerWrap, _captionWrap, _saved;
    readonly Label _banner;
    readonly Label[] _captions = new Label[NoteFeed.Max];
    readonly int[] _captionKey = new int[NoteFeed.Max];
    float _savedLeft;
    int _captionSize = -1;
    bool _captionsOn = true;
    // direction pips (damage, gunfire, whistle, siren) on a ring around the screen centre
    public const int PipPool = 8;
    readonly ShapeIcon[] _pips = new ShapeIcon[PipPool];
    readonly DirPip[] _pipData = new DirPip[PipPool];
    float _dmgShown;
    // health
    readonly VisualElement _health, _healthFill;
    int _hp = -1;
    // hotbar
    readonly VisualElement _hotbar;
    readonly VisualElement[] _slots = new VisualElement[HudSnapshot.HotbarSlots];
    readonly HotbarGlyph[] _glyphs = new HotbarGlyph[HudSnapshot.HotbarSlots];
    readonly Label[] _slotCount = new Label[HudSnapshot.HotbarSlots];
    readonly long[] _slotN = new long[HudSnapshot.HotbarSlots];
    // cash
    readonly Label _cashDirty, _cashClean, _phoneBadge;
    // damage
    readonly VisualElement _dmgL, _dmgR;

    public HudView(GameContext x)
    {
      _x = x;
      Root = El(null, "hud", "layer");

      _dmgL = El(Root, "damage-l", "damage-edge");
      _dmgR = El(Root, "damage-r", "damage-edge");

      // heat
      var heat = El(Root, "heat");
      var row = El(heat, null, "heat-row");
      for (int i = 0; i < _stars.Length; i++) _stars[i] = Add(row, new StarIcon(), "star");
      _hide = Add(row, new RingIcon(), "hide-ring");
      _known = El(heat, "known");
      _knownLabel = Txt(_known, "known-label");
      var kb = El(_known, "known-bar", "bar");
      _knownFill = El(kb, "known-fill", "bar-fill");
      _clock = Txt(heat, "clock");

      // compass
      var cw = El(Root, "compass-wrap");
      var compass = El(cw, "compass");
      for (int i = 0; i < 4; i++)
      {
        _letters[i] = Txt(compass, null, i == 0 ? "txt compass-letter compass-letter--north" : "txt compass-letter");  // loc-ok: USS class names
        _letters[i].usageHints = UsageHints.DynamicTransform;
      }
      _mark = Add(compass, new ShapeIcon(ShapeIcon.Kind.Diamond), "compass-mark");
      _mark.usageHints = UsageHints.DynamicTransform;
      _objective = El(cw, "objective");
      _objTitle = Txt(_objective, "objective-title");
      _objSub = Txt(_objective, "objective-sub");

      // crosshair
      _cross = El(Root, "crosshair");
      for (int i = 0; i < 4; i++) { _arms[i] = El(_cross, null, i < 2 ? "ch-arm ch-arm--h" : "ch-arm ch-arm--v"); _arms[i].usageHints = UsageHints.DynamicTransform; }  // loc-ok: USS class names
      El(_cross, null, "ch-dot");
      _hit = El(_cross, "hitmark");
      _hit.usageHints = UsageHints.DynamicTransform;
      for (int i = 0; i < 4; i++) _hitArms[i] = El(_hit, null, "hit-arm");
      _promptWrap = El(Root, "prompt-wrap");
      _prompt = Txt(_promptWrap, "prompt");
      _pack = El(_promptWrap, "pack-bar", "bar");
      _packFill = El(_pack, "pack-fill", "bar-fill");

      // eyes
      var eyes = El(Root, "eyes", "layer");
      for (int i = 0; i < EyePool; i++)
      {
        _eyes[i] = Add(eyes, new EyeIcon(), "eye");
        _eyes[i].usageHints = UsageHints.DynamicTransform;
        _eyes[i].style.display = DisplayStyle.None;
      }

      // notes
      var notes = El(Root, "notes");
      for (int i = 0; i < _notes.Length; i++) { _notes[i] = Txt(notes, null, "txt note"); _notes[i].style.display = DisplayStyle.None; }  // loc-ok: USS class names

      // banner, caption, saved
      _bannerWrap = El(Root, "banner-wrap");
      _banner = Txt(_bannerWrap, "search-banner");
      _captionWrap = El(Root, "caption-wrap");
      for (int i = 0; i < _captions.Length; i++) { _captions[i] = Txt(_captionWrap, null, "txt caption caption--medium"); _captions[i].style.display = DisplayStyle.None; }  // loc-ok: USS class names
      var pips = El(Root, "pips", "layer");
      for (int i = 0; i < PipPool; i++)
      {
        _pips[i] = Add(pips, new ShapeIcon(ShapeIcon.Kind.Chevron), "dir-pip");
        _pips[i].usageHints = UsageHints.DynamicTransform;
        _pips[i].style.display = DisplayStyle.None;
      }
      _saved = El(Root, "saved");
      Add(_saved, new ShapeIcon(ShapeIcon.Kind.Disc), "saved-disc");
      var savedLabel = Txt(_saved, "saved-label");
      savedLabel.text = Loc.Get("hud.saved");

      // health
      _health = El(Root, "health");
      Add(_health, new ShapeIcon(ShapeIcon.Kind.Heart), "heart");
      var hb = El(_health, "health-bar", "bar");
      _healthFill = El(hb, "health-fill", "bar-fill");

      // hotbar
      var hw = El(Root, "hotbar-wrap");
      _hotbar = El(hw, "hotbar");
      for (int i = 0; i < _slots.Length; i++)
      {
        _slots[i] = El(_hotbar, null, "slot");
        _glyphs[i] = Add(_slots[i], new HotbarGlyph(), "slot-glyph");
        var key = Txt(_slots[i], null, "txt slot-key");  // loc-ok: USS class names
        key.text = Loc.Int(i + 1);
        _slotCount[i] = Txt(_slots[i], null, "txt slot-count");  // loc-ok: USS class names
        _slotN[i] = long.MinValue;
      }

      // cash + phone badge
      var cash = El(Root, "cash");
      var box = El(cash, "cash-box");
      _cashDirty = Txt(box, "cash-dirty");
      _cashClean = Txt(box, "cash-clean");
      var chip = El(cash, "phone-chip");
      Add(chip, new ShapeIcon(ShapeIcon.Kind.Phone), "phone-glyph");
      _phoneBadge = Txt(chip, "phone-badge", "txt badge");  // loc-ok: USS class names

      Show(_bannerWrap, false); Show(_captionWrap, false); Show(_known, false); Show(_health, false);
      Show(_objective, false); Show(_mark, false); Show(_pack, false); Show(_promptWrap, false);
    }

    /// <summary>Drops cached text (language switch, F9 re-enable).</summary>
    public void Invalidate()
    {
      _ids.Invalidate(); _dirty.Invalidate(); _clean.Invalidate(); _cashSlot.Invalidate();
      _count.Invalidate(); _dist.Invalidate(); _badge.Invalidate();
      _knownPct = _clockMin = _clockDay = _hp = _distM = -1; _objKey = int.MinValue;
      for (int i = 0; i < _slotN.Length; i++) _slotN[i] = long.MinValue;
      for (int i = 0; i < _noteKey.Length; i++) _noteKey[i] = 0;
      for (int i = 0; i < 4; i++) _letters[i].text = Loc.Get(LetterIds[i]);
    }

    // ---- captions + saved disc (called by the game through HudOwner) -------------------------------

    /// <summary>A direction pip toward a world source (damage, gunfire, whistle, siren) for a few seconds.
    /// The same kind refreshes its pip instead of stacking.</summary>
    public void Pip(PipKind kind, Vector3 source, float seconds)
    {
      int slot = -1;
      for (int i = 0; i < PipPool; i++) if (_pipData[i].Left > 0f && _pipData[i].Kind == kind) { slot = i; break; }
      if (slot < 0) for (int i = 0; i < PipPool; i++) if (_pipData[i].Left <= 0f) { slot = i; break; }
      if (slot < 0) slot = 0;
      _pipData[slot] = new DirPip { Kind = kind, Source = source, Left = seconds, Life = seconds };
    }

    public void CaptionSettings(bool on, int size)
    {
      _captionsOn = on;
      if (size == _captionSize) return;
      _captionSize = size;
      for (int i = 0; i < _captions.Length; i++)
      {
        Class(_captions[i], "caption--small", size == 0);
        Class(_captions[i], "caption--medium", size == 1);
        Class(_captions[i], "caption--large", size >= 2);
      }
    }

    public void FlashSaved(float seconds = 2f) => _savedLeft = seconds;

    // ---- per frame --------------------------------------------------------------------------------

    public void Tick(HudSnapshot s, float dt, bool phoneUp, Captions captions, bool reduceFlash)
    {
      if (s == null) return;
      TickHeat(s);
      TickCompass(s);
      TickCentre(phoneUp);
      TickEyes(s, reduceFlash);
      TickPips(dt, reduceFlash);
      TickCaptions(captions);
      TickNotes(s);
      TickBottom(s);

      bool stop = s.InStop;
      Show(_bannerWrap, stop);
      if (stop) SetText(_banner, _ids.Get(PoliceText.Stop)); // requested: a dedicated search-banner id

      _savedLeft -= dt;
      Class(_saved, "saved--on", _savedLeft > 0f);

      // reduce flashing: no flash, a slow steady fade instead (A8)
      float flash = _x.Combat != null ? Mathf.Clamp01(_x.Combat.DamageFlash) : 0f;
      if (reduceFlash) { float target = flash > 0f ? 0.45f : 0f; _dmgShown = Mathf.MoveTowards(_dmgShown, target, dt * 0.9f); }
      else _dmgShown = flash;
      Opacity(_dmgL, _dmgShown); Opacity(_dmgR, _dmgShown);
    }

    void TickHeat(HudSnapshot s)
    {
      for (int i = 0; i < _stars.Length; i++)
      {
        bool on = i < s.Stars;
        Class(_stars[i], "star--on", on && !s.StarsGrey);
        Class(_stars[i], "star--grey", on && s.StarsGrey);
      }
      Show(_hide, s.StarsGrey);
      if (s.StarsGrey) _hide.Value = s.Hide01;

      Show(_known, s.KnownActive);
      if (s.KnownActive)
      {
        int pct = Mathf.CeilToInt(s.Known * 100f);
        if (pct != _knownPct)
        {
          _knownPct = pct;
          _knownLabel.text = Loc.Format("hud.known", _args.Clear().Set("left", Loc.Int(pct) + "%"));
          WidthPercent(_knownFill, s.Known);
        }
      }

      if (s.Minute != _clockMin || s.Day != _clockDay)
      {
        _clockMin = s.Minute; _clockDay = s.Day;
        _clock.text = Loc.Format("hud.clock", _args.Clear().Set("day", s.Day).Set("time", s.Minute));
      }
    }

    void TickCompass(HudSnapshot s)
    {
      float heading = _x.Look != null ? _x.Look.Yaw : 0f;
      float pxPerRad = CompassW / CompassFovRad;
      for (int i = 0; i < 4; i++)
      {
        float rel = Mathf.DeltaAngle(heading * Mathf.Rad2Deg, LetterAng[i] * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        float px = rel * pxPerRad;
        bool vis = Mathf.Abs(px) < CompassHalf - 16f;
        Show(_letters[i], vis);
        if (vis) _letters[i].style.translate = new Translate(px, 0);
      }

      var job = _x.Hud != null ? _x.Hud.Active : null;
      bool active = s.Objective.Active && job != null;
      Show(_objective, active);
      if (active)
      {
        int key = JobKey(job);
        if (key != _objKey)
        {
          _objKey = key; _distM = -1;
          _objTitle.text = JobText(_x, job, job.TitleId, _args);
          Class(_objective, "objective--hot", s.Objective.Hot);
        }
      }
      bool has = false;
      if (active && _x.View != null && _x.Motor != null && _x.View.TargetPos(job, out var tp, out _))
      {
        has = true;
        var pos = _x.Motor.Pos;
        float ang = Mathf.Atan2(tp.x - pos.x, tp.z - pos.z);
        float rel = Mathf.DeltaAngle(heading * Mathf.Rad2Deg, ang * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        _mark.style.translate = new Translate(Mathf.Clamp(rel / (Mathf.PI * 0.45f), -1f, 1f) * (CompassHalf - 18f), 0);
        int d = Mathf.RoundToInt(Vector2.Distance(new Vector2(tp.x, tp.z), new Vector2(pos.x, pos.z)));
        if (d != _distM) { _distM = d; _objSub.text = _dist.Get(d); }
      }
      else if (active && _distM != -2) { _distM = -2; _objSub.text = JobText(_x, job, job.SubId, _args); }
      Show(_mark, has);
    }

    void TickCentre(bool phoneUp)
    {
      Show(_cross, !phoneUp);
      if (phoneUp) { Show(_promptWrap, false); return; }
      var feel = _x.Feel; var cb = _x.Combat;
      bool arms = feel != null && cb != null && cb.Slot == 0 && feel.Aim < 0.5f && _x.Cam != null;
      for (int i = 0; i < 4; i++) Show(_arms[i], arms);
      if (arms)
      {
        float half = Mathf.Tan(_x.Cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        // spread cone projected to the panel (reference height 1080, matched on height)
        float gap = 4f + Mathf.Tan(feel.CurrentSpread()) / Mathf.Max(half, 0.0001f) * 540f;
        _arms[0].style.translate = new Translate(gap, 0);
        _arms[1].style.translate = new Translate(-gap - 12f, 0);
        _arms[2].style.translate = new Translate(0, gap);
        _arms[3].style.translate = new Translate(0, -gap - 12f);
      }

      if (feel != null)
      {
        int kind = feel.HitKind; float t = feel.HitT;
        float total = kind == 2 ? KillTotal : HitHold + HitFade;
        bool hit = t < total;
        Show(_hit, hit);
        if (hit)
        {
          Class(_hit, "hit--head", kind == 1);
          Class(_hit, "hit--kill", kind == 2);
          Opacity(_hit, Mathf.Clamp01((total - t) / HitFade));
          float sc = kind == 2 ? Mathf.Lerp(KillPopScale, 1f, Mathf.Clamp01(t / KillPop)) : 1f;
          // head hits get longer arms, kills thicker ones: shape differs, not only colour
          float inner = 12f * sc, len = (kind == 1 ? 18f : 12f) * sc, w = 3f * (kind == 2 ? 1.5f : 1f);
          Place(_hitArms[0], inner, -w / 2, len, w); Place(_hitArms[1], -inner - len, -w / 2, len, w);
          Place(_hitArms[2], -w / 2, inner, w, len); Place(_hitArms[3], -w / 2, -inner - len, w, len);
        }
      }

      // set only when the prompt text changed
      string pr = _x.Interact != null ? _x.Interact.Prompt() : null;
      float packT = _x.Interact != null ? _x.Interact.PackProgress : 0f;
      bool showPrompt = !string.IsNullOrEmpty(pr);
      Show(_prompt, showPrompt);
      if (showPrompt) SetText(_prompt, pr);
      Show(_pack, packT > 0f);
      if (packT > 0f) WidthPercent(_packFill, packT);
      Show(_promptWrap, showPrompt || packT > 0f);
    }

    static void Place(VisualElement e, float x, float y, float w, float h)
    {
      var st = e.style;
      if (st.left.value.value == x && st.top.value.value == y && st.width.value.value == w && st.height.value.value == h) return;
      st.left = x; st.top = y; st.width = w; st.height = h;
    }

    // Caption lane over Sfx.Captions (M1-19 ring buffer): the newest few younger than HoldSecs, oldest on top,
    // danger ones in the alert colour; an arrow prefix shows left/right/behind for positioned sounds.
    void TickCaptions(Captions feed)
    {
      int n = _captionsOn && feed != null ? Mathf.Min(feed.ActiveCount(), _captions.Length) : 0;
      Show(_captionWrap, n > 0);
      float now = Time.unscaledTime;
      var listener = _x.Cam != null ? _x.Cam.transform : null;
      for (int i = 0; i < _captions.Length; i++)
      {
        var l = _captions[i];
        if (i >= n) { Show(l, false); _captionKey[i] = 0; continue; }
        var c = feed.Get(n - 1 - i); // oldest of the shown ones on top, newest nearest the hotbar
        Show(l, true);
        float bearing = Captions.Bearing(c, listener);
        int side = float.IsNaN(bearing) ? 0 : bearing < -135f || bearing > 135f ? 3 : bearing < -30f ? 1 : bearing > 30f ? 2 : 0;
        int key;
        unchecked { key = (c.Id != null ? c.Id.GetHashCode() : 1) * 31 + (c.From != null ? c.From.GetHashCode() : 0) * 7 + c.Value * 131 + side * 17 + 1; }
        if (key != _captionKey[i])
        {
          _captionKey[i] = key;
          _args.Clear().Set("value", c.Value);
          if (c.From != null) _args.Set("name", Senders.Name(c.From));
          string body = Loc.Format(c.Id, _args);
          l.text = side == 1 ? "< " + body : side == 2 ? body + " >" : side == 3 ? "v " + body : body;
          Class(l, "caption--danger", c.Danger);
          // a positioned danger sound also gets the edge pip of its kind (same shapes as the HUD's pips)
          if (c.HasPos && c.Danger) Pip(PipFor(c.Id), c.Pos, 2f);
        }
        Opacity(l, Mathf.Clamp01((Snow.Captions.HoldSecs - (now - c.Time)) * 2f));
      }
    }

    /// <summary>Caption id to pip kind: gunshots and near misses = burst, whistles and cop barks = whistle, sirens = dome.</summary>
    static PipKind PipFor(string id)
    {
      if (id == null) return PipKind.Whistle;
      if (id.StartsWith("cap.gunshot", System.StringComparison.Ordinal) || id == "cap.nearMiss") return PipKind.Gunfire;
      if (id.StartsWith("cap.siren", System.StringComparison.Ordinal)) return PipKind.Siren;
      return PipKind.Whistle;
    }

    void TickPips(float dt, bool reduceFlash)
    {
      float heading = _x.Look != null ? _x.Look.Yaw : 0f;
      Vector3 pos = _x.Motor != null ? _x.Motor.Pos : Vector3.zero;
      float pw = Root.layout.width, ph = Root.layout.height;
      float rx = pw > 0f ? pw * 0.5f - 70f : 400f, ry = ph > 0f ? ph * 0.5f - 70f : 300f;
      for (int i = 0; i < PipPool; i++)
      {
        ref var d = ref _pipData[i];
        var icon = _pips[i];
        if (d.Left <= 0f) { Show(icon, false); continue; }
        d.Left -= dt;
        float ang = Mathf.Atan2(d.Source.x - pos.x, d.Source.z - pos.z);
        float rel = Mathf.DeltaAngle(heading * Mathf.Rad2Deg, ang * Mathf.Rad2Deg); // 0 = ahead, +90 = right
        float rad = rel * Mathf.Deg2Rad;
        Show(icon, true);
        // shape per kind (not colour only): chevron, burst, whistle, siren dome
        icon.SetKind(d.Kind == PipKind.Damage ? ShapeIcon.Kind.Chevron : d.Kind == PipKind.Gunfire ? ShapeIcon.Kind.Burst
                   : d.Kind == PipKind.Whistle ? ShapeIcon.Kind.Whistle : ShapeIcon.Kind.Siren);
        Class(icon, "dir-pip--damage", d.Kind == PipKind.Damage);
        Class(icon, "dir-pip--gunfire", d.Kind == PipKind.Gunfire);
        Class(icon, "dir-pip--whistle", d.Kind == PipKind.Whistle);
        Class(icon, "dir-pip--siren", d.Kind == PipKind.Siren);
        icon.style.translate = new Translate(pw * 0.5f + Mathf.Sin(rad) * rx, ph * 0.5f - Mathf.Cos(rad) * ry);
        icon.style.rotate = new Rotate(d.Kind == PipKind.Damage ? rel : 0f); // only the chevron points; the others stay upright to read
        float a = Mathf.Clamp01(d.Left / Mathf.Max(0.2f, d.Life * 0.3f));
        if (!reduceFlash && d.Kind == PipKind.Siren) a *= 0.7f + 0.3f * Mathf.Sin(_x.T * 6f);
        Opacity(icon, a);
      }
    }

    void TickEyes(HudSnapshot s, bool reduceFlash)
    {
      var cam = _x.Cam;
      var panel = Root.panel;
      var eyes = s.Eyes;
      int n = cam != null && panel != null ? Mathf.Min(eyes.Count, EyePool) : 0;
      float pw = Root.layout.width, ph = Root.layout.height;
      float pulse = 1f + 0.12f * Mathf.Sin(_x.T * 10f);
      for (int i = 0; i < EyePool; i++)
      {
        var icon = _eyes[i];
        if (i >= n) { Show(icon, false); continue; }
        var e = eyes[i];
        var world = new Vector3(e.Pos.X, e.Pos.Y + CopHeadM, e.Pos.Z);
        var vp = cam.WorldToViewportPoint(world);
        if (vp.z <= 0.1f) { Show(icon, false); continue; }
        Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, cam);
        if (pw > 0f && ph > 0f) { p.x = Mathf.Clamp(p.x, EyeEdge, pw - EyeEdge); p.y = Mathf.Clamp(p.y, EyeEdge, ph - EyeEdge); }
        Show(icon, true);
        icon.State = e.State;
        icon.Fill01 = e.Fill01;
        icon.style.translate = new Translate(p.x, p.y);
        float sc = e.State == EyeState.Chasing && !reduceFlash ? pulse : 1f;
        icon.style.scale = new Scale(new Vector2(sc, sc));
      }
    }

    void TickNotes(HudSnapshot s)
    {
      var notes = s.Notes;
      for (int i = 0; i < _notes.Length; i++)
      {
        var l = _notes[i];
        if (i >= notes.Count) { Show(l, false); _noteKey[i] = 0; continue; }
        var n = notes[i];
        Show(l, true);
        // a phone text's toast needs the message's args ({amount} on vince.open.01): its inbox message, if any
        var msg = n.Kind == NoteKind.Gold && n.From != null ? Inbox.Newest(_x.Sim.Story.Inbox, n.From, n.Id) : null;
        int key;
        unchecked
        {
          key = (n.Id != null ? n.Id.GetHashCode() : 1) * 31 + (n.From != null ? n.From.GetHashCode() : 0) * 7 + n.Count * 131 + (msg != null ? msg.Id * 524287 : 0) + (int)n.Kind + 1;
          if (n.HasSrc) key = key * 397 + n.Src.Value * 8191 + n.Src.Count * 127 + (n.Src.From != null ? n.Src.From.GetHashCode() : 0) + (n.Src.Cue != null ? n.Src.Cue.GetHashCode() * 3 : 0);
        }
        if (key != _noteKey[i])
        {
          _noteKey[i] = key;
          // formatted like the phone does; a Sim note fills its {args} from its event (NoteArgs, as HudPresenter)
          string body = msg != null ? MessageText(_x, msg, _args) : n.HasSrc ? Loc.Format(n.Id, NoteArgs.Fill(n.Src, _args)) : _ids.Get(n.Id);
          // "Dex: ..." and "... (2)" as HudPresenter writes them (requested: note-from / note-count ids)
          if (n.From != null) body = HudPresenter.FromName(n.From) + ": " + body;
          if (n.Count > 1) body = body + " (" + Loc.Int(n.Count) + ")";
          l.text = body;
          Class(l, "note--good", n.Kind == NoteKind.Good);
          Class(l, "note--gold", n.Kind == NoteKind.Gold);
          Class(l, "note--alert", n.Kind == NoteKind.Alert);
        }
        float left = n.Life - n.Age;
        Opacity(l, Mathf.Clamp01(left * 2f));
      }
    }

    void TickBottom(HudSnapshot s)
    {
      // health
      Show(_health, s.HealthVisible);
      if (s.HealthVisible && s.Health != _hp)
      {
        _hp = s.Health;
        WidthPercent(_healthFill, s.Health / 100f);
        Class(_health, "health--low", s.Health < 35);
      }

      // hotbar
      Class(_hotbar, "hotbar--idle", s.HotbarDimmed);
      for (int i = 0; i < _slots.Length; i++)
      {
        var slot = s.Slot(i);
        var el = _slots[i];
        Class(el, "slot--selected", slot.Selected);
        Class(el, "slot--empty", slot.Empty);
        Class(el, "slot--locked", slot.Locked);
        _glyphs[i].Set(slot.Kind, slot.Locked);
        long count = slot.Locked ? -1 : slot.Count;
        if (count != _slotN[i])
        {
          _slotN[i] = count;
          string t = count <= 0 ? (slot.Locked ? _ids.Get(slot.LabelId) : "") : slot.Kind == HotbarKind.Cash ? _cashSlot.Get(count) : _count.Get(count);
          _slotCount[i].text = t;
        }
      }

      // cash
      SetText(_cashDirty, _dirty.Get(s.Dirty));
      Show(_cashClean, s.ShowClean);
      if (s.ShowClean) SetText(_cashClean, Loc.Has("hud.clean") ? CleanText(s.Clean) : "");

      // phone badge
      Show(_phoneBadge, s.Unread > 0);
      if (s.Unread > 0) SetText(_phoneBadge, _badge.Get(s.Unread));
    }

    long _cleanV = long.MinValue;
    string _cleanS = "";
    string CleanText(long v)
    {
      if (v != _cleanV) { _cleanV = v; _cleanS = Loc.Format("hud.clean", _args.Clear().Set("amount", v)); }
      return _cleanS;
    }
  }
}
