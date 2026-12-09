// M1-17: HUD icons drawn in code with Painter2D (no textures; crisp at any scale). Colours come from USS
// custom properties (--icon-fill, --icon-stroke, --icon-accent) so the tokens stay the single source and
// a state class (eye--chasing, star--on) recolours without code. Setters compare before they repaint.
using UnityEngine;
using UnityEngine.UIElements;

namespace Snow.Game
{
  using Snow.Sim.UI;

  public abstract class UiIcon : VisualElement
  {
    static readonly CustomStyleProperty<Color> FillProp = new CustomStyleProperty<Color>("--icon-fill");
    static readonly CustomStyleProperty<Color> StrokeProp = new CustomStyleProperty<Color>("--icon-stroke");
    static readonly CustomStyleProperty<Color> AccentProp = new CustomStyleProperty<Color>("--icon-accent");

    protected Color Fill = Color.white, Stroke = new Color(0.086f, 0.086f, 0.1f), Accent = new Color(1f, 0.83f, 0.3f);

    protected UiIcon()
    {
      pickingMode = PickingMode.Ignore;
      generateVisualContent += OnGenerate;
      RegisterCallback<CustomStyleResolvedEvent>(OnStyles);
    }

    void OnStyles(CustomStyleResolvedEvent e)
    {
      bool dirty = false;
      if (customStyle.TryGetValue(FillProp, out var f) && f != Fill) { Fill = f; dirty = true; }
      if (customStyle.TryGetValue(StrokeProp, out var s) && s != Stroke) { Stroke = s; dirty = true; }
      if (customStyle.TryGetValue(AccentProp, out var a) && a != Accent) { Accent = a; dirty = true; }
      if (dirty) MarkDirtyRepaint();
    }

    void OnGenerate(MeshGenerationContext mgc)
    {
      var r = contentRect;
      if (r.width < 1f || r.height < 1f) return;
      var p = mgc.painter2D;
      p.lineJoin = LineJoin.Round;
      p.lineCap = LineCap.Round;
      Draw(p, r);
    }

    protected abstract void Draw(Painter2D p, Rect r);

    // ---- shared shapes --------------------------------------------------------------------------

    protected static void RoundRect(Painter2D p, float x, float y, float w, float h, float rad)
    {
      rad = Mathf.Min(rad, w * 0.5f, h * 0.5f);
      p.BeginPath();
      p.MoveTo(new Vector2(x + rad, y));
      p.LineTo(new Vector2(x + w - rad, y));
      p.ArcTo(new Vector2(x + w, y), new Vector2(x + w, y + rad), rad);
      p.LineTo(new Vector2(x + w, y + h - rad));
      p.ArcTo(new Vector2(x + w, y + h), new Vector2(x + w - rad, y + h), rad);
      p.LineTo(new Vector2(x + rad, y + h));
      p.ArcTo(new Vector2(x, y + h), new Vector2(x, y + h - rad), rad);
      p.LineTo(new Vector2(x, y + rad));
      p.ArcTo(new Vector2(x, y), new Vector2(x + rad, y), rad);
      p.ClosePath();
    }

    protected static void Circle(Painter2D p, Vector2 c, float rad)
    {
      p.BeginPath();
      p.Arc(c, rad, Angle.Degrees(0f), Angle.Degrees(360f));
      p.ClosePath();
    }

    protected void FillStroke(Painter2D p, Color fill, float line)
    {
      p.fillColor = fill; p.Fill();
      if (line > 0f) { p.strokeColor = Stroke; p.lineWidth = line; p.Stroke(); }
    }

    /// <summary>"!" centred at c, height h.</summary>
    protected static void Bang(Painter2D p, Vector2 c, float h, Color col)
    {
      p.fillColor = col;
      float w = h * 0.2f;
      RoundRect(p, c.x - w * 0.5f, c.y - h * 0.5f, w, h * 0.62f, w * 0.5f); p.Fill();
      Circle(p, new Vector2(c.x, c.y + h * 0.4f), w * 0.6f); p.Fill();
    }

    /// <summary>"?" centred at c, height h.</summary>
    protected static void Query(Painter2D p, Vector2 c, float h, Color col)
    {
      float rad = h * 0.24f;
      var top = new Vector2(c.x, c.y - h * 0.22f);
      p.strokeColor = col; p.lineWidth = h * 0.16f;
      p.BeginPath();
      p.Arc(top, rad, Angle.Degrees(180f), Angle.Degrees(450f));
      p.LineTo(new Vector2(c.x, c.y + h * 0.16f));
      p.Stroke();
      p.fillColor = col;
      Circle(p, new Vector2(c.x, c.y + h * 0.4f), h * 0.1f); p.Fill();
    }
  }

  /// <summary>Five-point star (wanted level). Colour by class: star--on, star--grey.</summary>
  public sealed class StarIcon : UiIcon
  {
    protected override void Draw(Painter2D p, Rect r)
    {
      var c = r.center; float ro = Mathf.Min(r.width, r.height) * 0.47f, ri = ro * 0.46f;
      p.BeginPath();
      for (int i = 0; i < 10; i++)
      {
        float a = (-90f + i * 36f) * Mathf.Deg2Rad, rad = (i & 1) == 0 ? ro : ri;
        var v = new Vector2(c.x + Mathf.Cos(a) * rad, c.y + Mathf.Sin(a) * rad);
        if (i == 0) p.MoveTo(v); else p.LineTo(v);
      }
      p.ClosePath();
      FillStroke(p, Fill, 3f);
    }
  }

  /// <summary>Progress ring 0..1 (grey-star hide timer).</summary>
  public sealed class RingIcon : UiIcon
  {
    float _v = -1f;
    public float Value { get => _v; set { value = Mathf.Clamp01(value); if (Mathf.Abs(value - _v) < 0.004f) return; _v = value; MarkDirtyRepaint(); } }

    protected override void Draw(Painter2D p, Rect r)
    {
      var c = r.center; float rad = Mathf.Min(r.width, r.height) * 0.5f - 4f;
      p.lineWidth = 6f;
      p.strokeColor = Stroke;
      p.BeginPath(); p.Arc(c, rad, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke();
      if (_v <= 0f) return;
      p.strokeColor = Fill;
      p.BeginPath(); p.Arc(c, rad, Angle.Degrees(-90f), Angle.Degrees(-90f + 360f * _v)); p.Stroke();
    }
  }

  /// <summary>Cop eye (GAME_PLAN 11.2): shape and colour per state. Sees = open white eye; Noticing = eye filling
  /// yellow bottom-up; WantsStop = yellow "!" in a rounded square; Chasing = red "!" in a triangle; Lost = grey "?" in a circle.</summary>
  public sealed class EyeIcon : UiIcon
  {
    const int AlmondPts = 24;
    static readonly Vector2[] Pts = new Vector2[AlmondPts];
    EyeState _state = EyeState.None;
    float _fill = -1f;

    public EyeState State
    {
      get => _state;
      set
      {
        if (value == _state) return;
        _state = value;
        EnableInClassList("eye--wants", value == EyeState.WantsStop);
        EnableInClassList("eye--chasing", value == EyeState.Chasing);
        EnableInClassList("eye--lost", value == EyeState.Lost);
        MarkDirtyRepaint();
      }
    }

    public float Fill01 { get => _fill; set { if (Mathf.Abs(value - _fill) < 0.02f) return; _fill = value; if (_state == EyeState.Noticing) MarkDirtyRepaint(); } }

    protected override void Draw(Painter2D p, Rect r)
    {
      var c = r.center; float s = Mathf.Min(r.width, r.height);
      switch (_state)
      {
        case EyeState.Sees:
        case EyeState.Noticing:
          {
            float hw = s * 0.48f, hh = s * 0.3f;
            for (int i = 0; i < AlmondPts; i++)
            {
              float t = i / (float)AlmondPts * Mathf.PI * 2f;
              // almond: sharp corners left and right (|sin|^1.3 squash keeps it convex)
              float sy = Mathf.Sin(t);
              Pts[i] = new Vector2(c.x + Mathf.Cos(t) * hw, c.y + Mathf.Sign(sy) * Mathf.Pow(Mathf.Abs(sy), 1.3f) * hh);
            }
            Poly(p, Pts, AlmondPts, float.NegativeInfinity);
            FillStroke(p, Color.white, 3f);
            if (_state == EyeState.Noticing && _fill > 0f)
            {
              // the part of the convex almond below the fill line: clamp every point's y to the line
              float yLine = c.y + hh - 2f * hh * Mathf.Clamp01(_fill);
              Poly(p, Pts, AlmondPts, yLine);
              p.fillColor = Accent; p.Fill();
              Poly(p, Pts, AlmondPts, float.NegativeInfinity);
              p.strokeColor = Stroke; p.lineWidth = 3f; p.Stroke();
            }
            p.fillColor = Stroke;
            Circle(p, c, hh * 0.55f); p.Fill();
            break;
          }
        case EyeState.WantsStop:
          RoundRect(p, r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f, s * 0.22f);
          FillStroke(p, Fill, 3f);
          Bang(p, c, s * 0.62f, Stroke);
          break;
        case EyeState.Chasing:
          p.BeginPath();
          p.MoveTo(new Vector2(c.x, r.y + 2f));
          p.LineTo(new Vector2(r.xMax - 2f, r.yMax - 3f));
          p.LineTo(new Vector2(r.x + 2f, r.yMax - 3f));
          p.ClosePath();
          FillStroke(p, Fill, 3f);
          Bang(p, new Vector2(c.x, c.y + s * 0.1f), s * 0.5f, Accent);
          break;
        case EyeState.Lost:
          Circle(p, c, s * 0.47f);
          FillStroke(p, Fill, 3f);
          Query(p, c, s * 0.62f, Accent);
          break;
      }
    }

    static void Poly(Painter2D p, Vector2[] pts, int n, float minY)
    {
      p.BeginPath();
      for (int i = 0; i < n; i++)
      {
        var v = pts[i];
        if (v.y < minY) v.y = minY;
        if (i == 0) p.MoveTo(v); else p.LineTo(v);
      }
      p.ClosePath();
    }
  }

  /// <summary>Hotbar glyphs: fists, pistol, bag (six-pack), cash; a padlock when locked.</summary>
  public sealed class HotbarGlyph : UiIcon
  {
    HotbarKind _kind;
    bool _locked, _set;

    public void Set(HotbarKind kind, bool locked)
    {
      if (_set && kind == _kind && locked == _locked) return;
      _set = true; _kind = kind; _locked = locked;
      MarkDirtyRepaint();
    }

    protected override void Draw(Painter2D p, Rect r)
    {
      var c = r.center; float w = r.width, h = r.height;
      if (_locked)
      {
        p.strokeColor = Fill; p.lineWidth = 5f;
        p.BeginPath(); p.Arc(new Vector2(c.x, c.y - h * 0.08f), h * 0.2f, Angle.Degrees(180f), Angle.Degrees(360f)); p.Stroke();
        RoundRect(p, c.x - h * 0.3f, c.y - h * 0.06f, h * 0.6f, h * 0.44f, 5f);
        FillStroke(p, Fill, 3f);
        return;
      }
      switch (_kind)
      {
        case HotbarKind.Fists:
          RoundRect(p, c.x - w * 0.32f, c.y - h * 0.3f, w * 0.64f, h * 0.6f, h * 0.22f);
          FillStroke(p, new Color(0.95f, 0.77f, 0.61f), 3f);
          p.strokeColor = Stroke; p.lineWidth = 2f;
          for (int i = -1; i < 2; i++)
          { p.BeginPath(); p.MoveTo(new Vector2(c.x + i * w * 0.14f, c.y - h * 0.3f)); p.LineTo(new Vector2(c.x + i * w * 0.14f, c.y - h * 0.04f)); p.Stroke(); }
          break;
        case HotbarKind.Pistol:
          RoundRect(p, c.x - w * 0.42f, c.y - h * 0.32f, w * 0.84f, h * 0.26f, 4f);
          FillStroke(p, new Color(0.48f, 0.52f, 0.58f), 3f);
          RoundRect(p, c.x - w * 0.02f, c.y - h * 0.1f, w * 0.22f, h * 0.48f, 4f);
          FillStroke(p, new Color(0.16f, 0.18f, 0.21f), 3f);
          break;
        case HotbarKind.Bag:
          RoundRect(p, c.x - w * 0.42f, c.y - h * 0.3f, w * 0.84f, h * 0.6f, 6f);
          FillStroke(p, new Color(0.11f, 0.33f, 0.61f), 3f);
          for (int i = 0; i < 6; i++)
          {
            float cx = c.x - w * 0.26f + (i % 3) * w * 0.26f, cy = c.y - h * 0.12f + (i / 3) * h * 0.26f;
            p.fillColor = i < 3 ? Accent : new Color(0.84f, 0.87f, 0.9f);
            Circle(p, new Vector2(cx, cy), h * 0.09f); p.Fill();
          }
          break;
        case HotbarKind.Cash:
          RoundRect(p, c.x - w * 0.44f, c.y - h * 0.26f, w * 0.88f, h * 0.52f, 5f);
          FillStroke(p, new Color(0.44f, 0.81f, 0.44f), 3f);
          Circle(p, c, h * 0.14f);
          p.strokeColor = new Color(0.25f, 0.6f, 0.25f); p.lineWidth = 3f; p.Stroke();
          break;
      }
    }
  }

  /// <summary>Phone home-screen app icons (Texts, Map, Contacts, Stash, Settings).</summary>
  public sealed class AppIcon : UiIcon
  {
    PhoneApp _app;
    bool _set;

    public void Set(PhoneApp app)
    {
      if (_set && app == _app) return;
      _set = true; _app = app; MarkDirtyRepaint();
    }

    protected override void Draw(Painter2D p, Rect r)
    {
      var c = r.center; float s = Mathf.Min(r.width, r.height);
      RoundRect(p, r.x, r.y, r.width, r.height, s * 0.26f);
      FillStroke(p, Accent, 3f);
      switch (_app)
      {
        case PhoneApp.Texts:
          RoundRect(p, c.x - s * 0.3f, c.y - s * 0.24f, s * 0.6f, s * 0.38f, s * 0.12f);
          p.fillColor = Fill; p.Fill();
          p.BeginPath(); p.MoveTo(new Vector2(c.x - s * 0.16f, c.y + s * 0.12f)); p.LineTo(new Vector2(c.x - s * 0.22f, c.y + s * 0.28f));
          p.LineTo(new Vector2(c.x - s * 0.02f, c.y + s * 0.12f)); p.ClosePath(); p.Fill();
          break;
        case PhoneApp.Map:
          p.fillColor = Fill;
          p.BeginPath();
          p.Arc(new Vector2(c.x, c.y - s * 0.08f), s * 0.2f, Angle.Degrees(150f), Angle.Degrees(390f));
          p.LineTo(new Vector2(c.x, c.y + s * 0.32f));
          p.ClosePath(); p.Fill();
          p.fillColor = Accent; Circle(p, new Vector2(c.x, c.y - s * 0.08f), s * 0.08f); p.Fill();
          break;
        case PhoneApp.Contacts:
          p.fillColor = Fill;
          Circle(p, new Vector2(c.x, c.y - s * 0.12f), s * 0.14f); p.Fill();
          p.BeginPath(); p.Arc(new Vector2(c.x, c.y + s * 0.3f), s * 0.26f, Angle.Degrees(180f), Angle.Degrees(360f)); p.ClosePath(); p.Fill();
          break;
        case PhoneApp.Stash:
          RoundRect(p, c.x - s * 0.28f, c.y - s * 0.14f, s * 0.56f, s * 0.4f, 4f);
          p.fillColor = Fill; p.Fill();
          RoundRect(p, c.x - s * 0.32f, c.y - s * 0.26f, s * 0.64f, s * 0.14f, 4f); p.Fill();
          break;
        case PhoneApp.Settings:
          p.fillColor = Fill;
          for (int i = 0; i < 8; i++)
          {
            float a = i * 45f * Mathf.Deg2Rad;
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Circle(p, c + d * s * 0.24f, s * 0.08f); p.Fill();
          }
          Circle(p, c, s * 0.24f); p.Fill();
          p.fillColor = Accent; Circle(p, c, s * 0.1f); p.Fill();
          break;
      }
    }
  }

  /// <summary>Small static shapes: heart (health), diamond (compass marker), phone (badge chip), disc (saved).</summary>
  public sealed class ShapeIcon : UiIcon
  {
    public enum Kind { Heart, Diamond, Phone, Disc, Chevron, Burst, Whistle, Siren }
    Kind _kind;

    public ShapeIcon(Kind kind) { _kind = kind; }

    /// <summary>Changes the shape (pooled direction pips); repaints only on change.</summary>
    public void SetKind(Kind kind) { if (kind == _kind) return; _kind = kind; MarkDirtyRepaint(); }

    protected override void Draw(Painter2D p, Rect r)
    {
      var c = r.center; float s = Mathf.Min(r.width, r.height);
      switch (_kind)
      {
        case Kind.Heart:
          p.BeginPath();
          p.MoveTo(new Vector2(c.x, r.yMax - s * 0.08f));
          p.BezierCurveTo(new Vector2(r.x - s * 0.1f, c.y), new Vector2(r.x + s * 0.1f, r.y - s * 0.05f), new Vector2(c.x, r.y + s * 0.28f));
          p.BezierCurveTo(new Vector2(r.xMax - s * 0.1f, r.y - s * 0.05f), new Vector2(r.xMax + s * 0.1f, c.y), new Vector2(c.x, r.yMax - s * 0.08f));
          p.ClosePath();
          FillStroke(p, Fill, 2.5f);
          break;
        case Kind.Diamond:
          p.BeginPath();
          p.MoveTo(new Vector2(c.x, r.y + 2f)); p.LineTo(new Vector2(r.xMax - 2f, c.y));
          p.LineTo(new Vector2(c.x, r.yMax - 2f)); p.LineTo(new Vector2(r.x + 2f, c.y));
          p.ClosePath();
          FillStroke(p, Fill, 2.5f);
          break;
        case Kind.Phone:
          RoundRect(p, r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f, r.width * 0.22f);
          FillStroke(p, Fill, 2.5f);
          RoundRect(p, r.x + r.width * 0.18f, r.y + r.height * 0.14f, r.width * 0.64f, r.height * 0.62f, 3f);
          p.fillColor = Accent; p.Fill();
          break;
        case Kind.Chevron: // points up; rotated toward the source
          p.BeginPath();
          p.MoveTo(new Vector2(c.x, r.y + 2f)); p.LineTo(new Vector2(r.xMax - 2f, r.yMax - 4f));
          p.LineTo(new Vector2(c.x, r.yMax - s * 0.3f)); p.LineTo(new Vector2(r.x + 2f, r.yMax - 4f));
          p.ClosePath();
          FillStroke(p, Fill, 3f);
          break;
        case Kind.Burst: // gunfire: 8-point spiky burst
          p.BeginPath();
          for (int i = 0; i < 16; i++)
          {
            float a = (-90f + i * 22.5f) * Mathf.Deg2Rad, rad = (i & 1) == 0 ? s * 0.48f : s * 0.22f;
            var v = new Vector2(c.x + Mathf.Cos(a) * rad, c.y + Mathf.Sin(a) * rad);
            if (i == 0) p.MoveTo(v); else p.LineTo(v);
          }
          p.ClosePath();
          FillStroke(p, Fill, 2.5f);
          break;
        case Kind.Whistle: // whistle: circle with two sound arcs above
          Circle(p, new Vector2(c.x, c.y + s * 0.14f), s * 0.24f);
          FillStroke(p, Fill, 2.5f);
          p.lineWidth = 3.5f;
          for (int k = 0; k < 2; k++)
          {
            p.strokeColor = Stroke;
            p.BeginPath(); p.Arc(new Vector2(c.x, c.y + s * 0.14f), s * (0.34f + k * 0.12f), Angle.Degrees(-135f), Angle.Degrees(-45f)); p.Stroke();
            p.strokeColor = Fill; p.lineWidth = 2f;
            p.BeginPath(); p.Arc(new Vector2(c.x, c.y + s * 0.14f), s * (0.34f + k * 0.12f), Angle.Degrees(-135f), Angle.Degrees(-45f)); p.Stroke();
            p.lineWidth = 3.5f;
          }
          break;
        case Kind.Siren: // siren: dome lamp on a base bar
          p.BeginPath();
          p.Arc(new Vector2(c.x, c.y + s * 0.12f), s * 0.3f, Angle.Degrees(180f), Angle.Degrees(360f));
          p.ClosePath();
          FillStroke(p, Fill, 2.5f);
          RoundRect(p, c.x - s * 0.44f, c.y + s * 0.14f, s * 0.88f, s * 0.2f, 3f);
          FillStroke(p, Fill, 2.5f);
          break;
        case Kind.Disc:
          Circle(p, c, s * 0.46f);
          FillStroke(p, Fill, 2.5f);
          p.strokeColor = Stroke; p.lineWidth = 3.5f;
          p.BeginPath(); p.MoveTo(new Vector2(c.x - s * 0.2f, c.y)); p.LineTo(new Vector2(c.x - s * 0.04f, c.y + s * 0.16f));
          p.LineTo(new Vector2(c.x + s * 0.22f, c.y - s * 0.14f)); p.Stroke();
          break;
      }
    }
  }
}
