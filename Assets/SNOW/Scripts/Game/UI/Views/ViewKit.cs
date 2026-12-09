// M1-17: small helpers the UI Toolkit views share: element factories (built once), compare-before-set
// setters, and Loc-backed text caches so per-frame updates build no strings unless a value changed.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Story;
  using Snow.Sim.Text;

  public static class ViewKit
  {
    public static VisualElement El(VisualElement parent, string name = null, string cls = null)
    {
      var e = new VisualElement { pickingMode = PickingMode.Ignore };
      if (name != null) e.name = name;
      if (cls != null) AddClasses(e, cls);
      parent?.Add(e);
      return e;
    }

    public static Label Txt(VisualElement parent, string name = null, string cls = "txt")
    {
      var l = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
      if (name != null) l.name = name;
      if (cls != null) AddClasses(l, cls);
      parent?.Add(l);
      return l;
    }

    public static T Add<T>(VisualElement parent, T child, string cls = null) where T : VisualElement
    {
      if (cls != null) AddClasses(child, cls);
      parent.Add(child);
      return child;
    }

    static void AddClasses(VisualElement e, string cls)
    {
      int start = 0;
      for (int i = 0; i <= cls.Length; i++)
        if (i == cls.Length || cls[i] == ' ')
        {
          if (i > start) e.AddToClassList(cls.Substring(start, i - start));
          start = i + 1;
        }
    }

    public static void Show(VisualElement e, bool on)
    {
      var want = on ? DisplayStyle.Flex : DisplayStyle.None;
      var cur = e.style.display;
      if (cur.keyword == StyleKeyword.Undefined && cur.value == want) return;
      e.style.display = want;
    }

    public static void SetText(Label l, string s)
    {
      if (!string.Equals(l.text, s)) l.text = s;
    }

    public static void Class(VisualElement e, string cls, bool on)
    {
      if (e.ClassListContains(cls) != on) e.EnableInClassList(cls, on);
    }

    public static void Opacity(VisualElement e, float a)
    {
      var cur = e.style.opacity;
      if (cur.keyword == StyleKeyword.Undefined && Mathf.Abs(cur.value - a) < 0.004f) return;
      e.style.opacity = a;
    }

    public static void WidthPercent(VisualElement e, float pct01)
    {
      float pct = Mathf.Clamp01(pct01) * 100f;
      var cur = e.style.width;
      if (cur.keyword == StyleKeyword.Undefined && cur.value.unit == LengthUnit.Percent && Mathf.Abs(cur.value.value - pct) < 0.1f) return;
      e.style.width = Length.Percent(pct);
    }

    // ---- text formatting (call only when the inputs changed) -------------------------------------

    static string ProductName(string id) { if (id == null) return ""; string k = "product." + id; return Loc.Has(k) ? Loc.Get(k) : id; }

    /// <summary>A job's title or sub, with the same args HudPresenter uses (names, places, products).</summary>
    public static string JobText(GameContext x, Job j, string id, LocArgs args)
    {
      if (j == null || id == null) return "";
      j.FillArgs(args);
      if (j.Kind == JobKind.Order)
        args.Set("name", InteractionSystem.CustomerName(j.Name)).Set("place", x.View.DropName(j.Place)).Set("product", ProductName(j.Product));
      if (j.Kind == JobKind.Pack)
      {
        // the garage has no name id yet (requested: ui.stash.garage); it shows its stash id until then
        args.Set("stash", j.Place == StashState.GarageId ? j.Place : Loc.Get("ui.phone.stash.motel"));
      }
      return Loc.Format(id, args);
    }

    public static string MessageText(GameContext x, InboxMessage m, LocArgs args)
    {
      Inbox.FillArgs(m, args);
      if (m.TryGet("place", out string place)) args.Set("place", x.View.DropName(place));
      return Loc.Format(m.TextId, args);
    }

    /// <summary>A cheap change key for a job's visible text (no allocation).</summary>
    public static int JobKey(Job j)
    {
      if (j == null) return 0;
      unchecked
      {
        int h = (int)j.Kind * 397 ^ j.OrderId;
        h = h * 31 + (j.TitleId != null ? j.TitleId.GetHashCode() : 0);
        h = h * 31 + (j.SubId != null ? j.SubId.GetHashCode() : 0);
        h = h * 31 + (j.Name != null ? j.Name.GetHashCode() : 0);
        h = h * 31 + (j.Place != null ? j.Place.GetHashCode() : 0);
        h = h * 31 + (int)j.Amount + (int)j.Cash * 7 + j.Count * 13 + j.Mix * 17 + j.Day * 19 + j.TimeMinute * 23 + (j.Hot ? 1 : 0);
        return h;
      }
    }
  }

  /// <summary>Money text cache: builds Loc.Money only when the value changed.</summary>
  public sealed class MoneyText
  {
    long _v = long.MinValue;
    string _s = "";
    public string Get(long v) { if (v != _v) { _v = v; _s = Loc.Money(v); } return _s; }
    public void Invalidate() => _v = long.MinValue;
  }

  /// <summary>Small non-negative integers through a Loc id (e.g. "hud.compass.dist" → "12 m"), each value built
  /// once and kept, so a value that changes every frame (walking) allocates only the first time it is seen.</summary>
  public sealed class IntText
  {
    readonly string _id;
    readonly string _arg;
    readonly string[] _cache;
    readonly LocArgs _args = new LocArgs(2);

    public IntText(string id, string arg = "count", int max = 1000) { _id = id; _arg = arg; _cache = new string[max]; }

    public string Get(long v)
    {
      if (v < 0) v = 0;
      if (v >= _cache.Length) return Make(v);
      return _cache[v] ?? (_cache[v] = Make(v));
    }

    string Make(long v) => _id == null ? Loc.Int(v) : Loc.Format(_id, _args.Clear().Set(_arg, v));

    public void Invalidate() { for (int i = 0; i < _cache.Length; i++) _cache[i] = null; }
  }

  /// <summary>Id text cache: Loc.Get once per id.</summary>
  public sealed class IdText
  {
    readonly Dictionary<string, string> _map = new Dictionary<string, string>(64);
    public string Get(string id)
    {
      if (id == null) return "";
      if (!_map.TryGetValue(id, out var s)) { s = Loc.Get(id); _map[id] = s; }
      return s;
    }

    /// <summary>The id's text, or the fallback id's text while the writer hasn't added the id yet.</summary>
    public string Get(string id, string fallbackId) => id != null && !Loc.Has(id) && fallbackId != null ? Get(fallbackId) : Get(id);
    public void Invalidate() => _map.Clear();
  }
}
