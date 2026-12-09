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
    readonly Label _banner, _caption;
    float _captionLeft, _savedLeft;
    string _captionId;
    int _captionSize = -1;
    bool _captionsOn = true;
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
        _letters[i] = Txt(compass, null, i == 0 ? "txt compass-letter compass-letter--north" : "txt compass-letter");
        _letters[i].usageHints = UsageHints.DynamicTransform;
      }
      _mark = Add(compass, new ShapeIcon(ShapeIcon.Kind.Diamond), "compass-mark");
      _mark.usageHints = UsageHints.DynamicTransform;
      _objective = El(cw, "objective");
      _objTitle = Txt(_objective, "objective-title");
      _objSub = Txt(_objective, "objective-sub");

      // crosshair
      _cross = El(Root, "crosshair");
      for (int i = 0; i < 4; i++) { _arms[i] = El(_cross, null, i < 2 ? "ch-arm ch-arm--h" : "ch-arm ch-arm--v"); _arms[i].usageHints = UsageHints.DynamicTransform; }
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
      for (int i = 0; i < _notes.Length; i++) { _notes[i] = Txt(notes, null, "txt note"); _notes[i].style.display = DisplayStyle.None; }

      // banner, caption, saved
      _bannerWrap = El(Root, "banner-wrap");
      _banner = Txt(_bannerWrap, "search-banner");
      _captionWrap = El(Root, "caption-wrap");
      _caption = Txt(_captionWrap, "caption", "txt caption--medium");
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
        var key = Txt(_slots[i], null, "txt slot-key");
        key.text = Loc.Int(i + 1);
        _slotCount[i] = Txt(_slots[i], null, "txt slot-count");
        _slotN[i] = long.MinValue;
      }

      // cash + phone badge
      var cash = El(Root, "cash");
      var box = El(cash, "cash-box");
      _cashDirty = Txt(box, "cash-dirty");
      _cashClean = Txt(box, "cash-clean");
      var chip = El(cash, "phone-chip");
      Add(chip, new ShapeIcon(ShapeIcon.Kind.Phone), "phone-glyph");
      _phoneBadge = Txt(chip, "phone-badge", "txt badge");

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

    public void Caption(string id, float seconds)
    {
      _captionId = id; _captionLeft = seconds;
      SetText(_caption, id != null ? _ids.Get(id) : "");
    }

    public void CaptionSettings(bool on, int size)
    {
      _captionsOn = on;
      if (size == _captionSize) return;
      _captionSize = size;
      Class(_caption, "caption--small", size == 0);
      Class(_caption, "caption--medium", size == 1);
      Class(_caption, "caption--large", size >= 2);
    }

    public void FlashSaved(float seconds = 2f) => _savedLeft = seconds;

    // ---- per frame --------------------------------------------------------------------------------

    public void Tick(HudSnapshot s, float dt, bool phoneUp)
    {
      if (s == null) return;
      TickHeat(s);
      TickCompass(s);
      TickCentre(phoneUp);
      TickEyes(s);
      TickNotes(s);
      TickBottom(s);

      bool stop = s.InStop;
      Show(_bannerWrap, stop);
      if (stop) SetText(_banner, _ids.Get(PoliceText.Stop)); // requested: a dedicated search-banner id

      _captionLeft -= dt;
      Show(_captionWrap, _captionsOn && _captionId != null && _captionLeft > 0f);
      _savedLeft -= dt;
      Class(_saved, "saved--on", _savedLeft > 0f);

      float flash = _x.Combat != null ? Mathf.Clamp01(_x.Combat.DamageFlash) : 0f;
      Opacity(_dmgL, flash); Opacity(_dmgR, flash);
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
          float inner = 12f * sc, len = 12f * sc, w = 3f * (kind == 2 ? 1.25f : 1f);
          Place(_hitArms[0], inner, -w / 2, len, w); Place(_hitArms[1], -inner - len, -w / 2, len, w);
          Place(_hitArms[2], -w / 2, inner, w, len); Place(_hitArms[3], -w / 2, -inner - len, w, len);
        }
      }

      // InteractionSystem.Prompt builds its string each call (not ours; see report); we set it only when it changed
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

    void TickEyes(HudSnapshot s)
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
        float sc = e.State == EyeState.Chasing ? pulse : 1f;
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
        int key;
        unchecked { key = (n.Id != null ? n.Id.GetHashCode() : 1) * 31 + (n.From != null ? n.From.GetHashCode() : 0) * 7 + n.Count * 131 + (int)n.Kind + 1; }
        if (key != _noteKey[i])
        {
          _noteKey[i] = key;
          string body = _ids.Get(n.Id);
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
