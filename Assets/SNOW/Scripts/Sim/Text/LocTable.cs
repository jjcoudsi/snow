// One loaded string table (one locale), plus an optional fallback table (locale -> en).
// Templates are parsed once at load; formatting writes into one reused StringBuilder.
// All number formatting is our own (digits + separators from fmt.* keys): CultureInfo is never read,
// so output is identical on every machine, in IL2CPP, in tests and in saves.
using System;
using System.Collections.Generic;
using System.Text;

namespace Snow.Sim.Text
{
  public sealed class LocTable
  {
    sealed class Entry
    {
      public string Raw;
      public Seg[] Segs;          // null for fmt.* settings
      public string Literal;      // non-null when the template has no placeholders
      public Seg[] PseudoSegs;    // built lazily
      public string PseudoLiteral;
    }

    readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(1024, StringComparer.Ordinal);
    readonly List<string> _ids = new List<string>(1024);
    readonly Dictionary<string, string> _missing = new Dictionary<string, string>(StringComparer.Ordinal);
    readonly HashSet<string> _logged = new HashSet<string>(StringComparer.Ordinal);
    readonly Dictionary<string, string[]> _variants = new Dictionary<string, string[]>(StringComparer.Ordinal);
    readonly StringBuilder _sb = new StringBuilder(256);
    readonly char[] _digits = new char[24];
    int _depth;

    string _moneyPrefix = "$", _moneySuffix = "";
    char[] _group = { ',' };
    bool _clock12;

    /// <summary>Table consulted when an id is missing here (normally en).</summary>
    public LocTable Fallback { get; set; }

    /// <summary>Pseudo-locale: accented, bracketed, +35% length. Placeholders stay intact.</summary>
    public bool Pseudo { get; set; }

    /// <summary>Action name ("interact") to the glyph of its live binding ("E"). Used by {x:key}.</summary>
    public Func<string, string> KeyNameProvider { get; set; }

    /// <summary>Dev log sink (missing ids, missing args). Each distinct problem is logged once.</summary>
    public Action<string> Log { get; set; }

    /// <summary>Plural category for a number ("one", "other", ...). English by default.</summary>
    public Func<long, string> PluralRule { get; set; } = EnglishPlural;

    public string DecimalSeparator { get; private set; } = ".";
    public string GroupSeparator => new string(_group);

    public int Count => _ids.Count;
    public IReadOnlyList<string> Ids => _ids;

    public static string EnglishPlural(long n) => n == 1 ? "one" : "other";

    /// <summary>Parses a flat { "id": "text" } table. Throws LocFormatException on any malformed JSON or template.</summary>
    public static LocTable Parse(string json, LocTable fallback = null)
    {
      var t = new LocTable { Fallback = fallback };
      var errors = new List<string>();
      foreach (var kv in LocJson.ParseFlat(json))
      {
        var e = new Entry { Raw = kv.Value };
        if (!kv.Key.StartsWith("fmt.", StringComparison.Ordinal))
        {
          try
          {
            e.Segs = LocTemplate.Parse(kv.Key, kv.Value);
            if (e.Segs.Length == 0) e.Literal = "";
            else if (e.Segs.Length == 1 && e.Segs[0].Kind == SegKind.Literal) e.Literal = e.Segs[0].Text;
          }
          catch (LocFormatException ex) { errors.Add(ex.Message); continue; }
        }
        t._entries[kv.Key] = e;
        t._ids.Add(kv.Key);
      }
      try { t.ApplyFormatSettings(); }
      catch (LocFormatException ex) { errors.Add(ex.Message); }
      if (errors.Count > 0)
        throw new LocFormatException(errors.Count + " bad string(s):\n" + string.Join("\n", errors));
      return t;
    }

    void ApplyFormatSettings()
    {
      if (TryRaw("fmt.money", out var money))
      {
        int at = money.IndexOf("{n}", StringComparison.Ordinal);
        if (at < 0) throw new LocFormatException("'fmt.money' must contain {n}: \"" + money + "\"");
        _moneyPrefix = money.Substring(0, at);
        _moneySuffix = money.Substring(at + 3);
      }
      if (TryRaw("fmt.group", out var group)) _group = group.ToCharArray();
      if (TryRaw("fmt.decimal", out var dec)) DecimalSeparator = dec;
      if (TryRaw("fmt.clock", out var clock))
      {
        if (clock == "24h") _clock12 = false;
        else if (clock == "12h") _clock12 = true;
        else throw new LocFormatException("'fmt.clock' must be 24h or 12h: \"" + clock + "\"");
      }
    }

    bool TryRaw(string id, out string raw)
    {
      if (_entries.TryGetValue(id, out var e)) { raw = e.Raw; return true; }
      raw = null;
      return false;
    }

    public bool Has(string id) => id != null && _entries.ContainsKey(id);

    /// <summary>The unformatted template text, or null.</summary>
    public string Raw(string id) => id != null && _entries.TryGetValue(id, out var e) ? e.Raw : null;

    /// <summary>Placeholders of a template, in first-seen order (plural branches included).</summary>
    public List<LocPlaceholder> Placeholders(string id)
    {
      var list = new List<LocPlaceholder>();
      if (id != null && _entries.TryGetValue(id, out var e) && e.Segs != null) LocTemplate.CollectPlaceholders(e.Segs, list);
      return list;
    }

    public string Get(string id) => Format(id, null);

    /// <summary>Formats a string. Missing id shows [[id]]; a missing arg stays visible as {name}. Both log once.</summary>
    public string Format(string id, LocArgs args)
    {
      if (id == null) id = "";
      if (!_entries.TryGetValue(id, out var e) || e.Segs == null)
      {
        if (Fallback != null && Fallback.Has(id))
        {
          // The fallback renders with this table's switches and hooks.
          Fallback.Pseudo = Pseudo;
          Fallback.KeyNameProvider = KeyNameProvider;
          Fallback.Log = Log;
          return Fallback.Format(id, args);
        }
        return Missing(id);
      }
      if (Pseudo) EnsurePseudo(e);
      string lit = Pseudo ? e.PseudoLiteral : e.Literal;
      if (lit != null) return lit;
      var segs = Pseudo ? e.PseudoSegs : e.Segs;
      // Re-entrancy (a key provider calling back into Loc) gets its own builder.
      var sb = _depth == 0 ? _sb : new StringBuilder(128);
      _depth++;
      try
      {
        sb.Clear();
        Render(sb, segs, args, id, 0, false);
        return sb.ToString();
      }
      finally { _depth--; }
    }

    /// <summary>Same as Format: the ARCHITECTURE name.</summary>
    public string T(string id, LocArgs args = null) => Format(id, args);

    /// <summary>Picks one of baseId.a / .b / .c ... using a caller-supplied random value (e.g. from SimRandom).</summary>
    public string Pick(string baseId, uint roll, LocArgs args = null)
    {
      if (!_variants.TryGetValue(baseId, out var ids))
      {
        var found = new List<string>(3);
        for (char c = 'a'; c <= 'z'; c++)
        {
          string v = baseId + "." + c;
          if (!Has(v) && !(Fallback != null && Fallback.Has(v))) break;
          found.Add(v);
        }
        ids = found.ToArray();
        _variants[baseId] = ids;
      }
      if (ids.Length == 0) return Format(baseId, args);
      return Format(ids[roll % (uint)ids.Length], args);
    }

    public int VariantCount(string baseId)
    {
      int n = 0;
      for (char c = 'a'; c <= 'z'; c++) { if (!Has(baseId + "." + c)) break; n++; }
      return n;
    }

    // ---- formatting -------------------------------------------------------------------------

    /// <summary>"$1,200" with this table's money pattern and grouping. Negative: "-$1,200".</summary>
    public string Money(long dollars) { var sb = Scratch(); AppendMoney(sb, dollars); return sb.ToString(); }

    /// <summary>"1,200" with this table's grouping.</summary>
    public string Int(long n) { var sb = Scratch(); AppendInt(sb, n); return sb.ToString(); }

    /// <summary>In-game clock from absolute sim minutes (wrapped to the day): "22:00", or "10pm" in 12h.</summary>
    public string Clock(long minutes) { var sb = Scratch(); AppendClock(sb, minutes); return sb.ToString(); }

    StringBuilder Scratch()
    {
      if (_depth > 0) return new StringBuilder(32);
      _sb.Clear();
      return _sb;
    }

    public void AppendMoney(StringBuilder sb, long dollars)
    {
      if (dollars < 0) sb.Append('-');
      sb.Append(_moneyPrefix);
      AppendDigits(sb, Abs(dollars), true);
      sb.Append(_moneySuffix);
    }

    public void AppendInt(StringBuilder sb, long n)
    {
      if (n < 0) sb.Append('-');
      AppendDigits(sb, Abs(n), true);
    }

    public void AppendClock(StringBuilder sb, long minutes)
    {
      long m = minutes % 1440;
      if (m < 0) m += 1440;
      int h = (int)(m / 60), mm = (int)(m % 60);
      if (!_clock12)
      {
        sb.Append((char)('0' + h / 10)).Append((char)('0' + h % 10)).Append(':');
        sb.Append((char)('0' + mm / 10)).Append((char)('0' + mm % 10));
        return;
      }
      int h12 = h % 12 == 0 ? 12 : h % 12;
      if (h12 >= 10) sb.Append('1');
      sb.Append((char)('0' + h12 % 10));
      if (mm != 0) sb.Append(':').Append((char)('0' + mm / 10)).Append((char)('0' + mm % 10));
      sb.Append(h < 12 ? "am" : "pm");
    }

    static ulong Abs(long n) => n < 0 ? (ulong)(-(n + 1)) + 1UL : (ulong)n;

    void AppendDigits(StringBuilder sb, ulong v, bool grouped)
    {
      int len = 0;
      do { _digits[len++] = (char)('0' + (int)(v % 10)); v /= 10; } while (v != 0);
      for (int k = len - 1; k >= 0; k--)
      {
        sb.Append(_digits[k]);
        if (grouped && k > 0 && k % 3 == 0) sb.Append(_group);
      }
    }

    void Render(StringBuilder sb, Seg[] segs, LocArgs args, string id, long hash, bool inPlural)
    {
      for (int s = 0; s < segs.Length; s++)
      {
        var seg = segs[s];
        switch (seg.Kind)
        {
          case SegKind.Literal: sb.Append(seg.Text); break;
          case SegKind.Hash: AppendInt(sb, hash); break;
          case SegKind.Arg: RenderArg(sb, seg, args, id); break;
          case SegKind.Plural:
          {
            int i = args == null ? -1 : args.IndexOf(seg.Name);
            if (i < 0 || args.IsText(i))
            {
              LogOnce(id + "|" + seg.Name, "Loc: '" + id + "' needs a number for {" + seg.Name + "}");
              sb.Append('{').Append(seg.Name).Append('}');
              break;
            }
            long n = args.NumberAt(i);
            Render(sb, SelectBranch(seg, n).Body, args, id, n, true);
            break;
          }
        }
      }
    }

    PluralBranch SelectBranch(Seg seg, long n)
    {
      foreach (var b in seg.Branches) if (b.IsExact && b.Exact == n) return b;
      string cat = (PluralRule ?? EnglishPlural)(n);
      foreach (var b in seg.Branches) if (!b.IsExact && b.Selector == cat) return b;
      return seg.Other;
    }

    void RenderArg(StringBuilder sb, Seg seg, LocArgs args, string id)
    {
      int i = args == null ? -1 : args.IndexOf(seg.Name);
      if (seg.Type == LocArgType.Key)
      {
        if (i >= 0 && args.IsText(i)) { sb.Append(args.TextAt(i)); return; }
        string glyph = KeyNameProvider?.Invoke(seg.Name);
        if (glyph == null)
        {
          LogOnce("key|" + seg.Name, "Loc: no key name for action '" + seg.Name + "'");
          sb.Append('[').Append(seg.Name).Append(']');
        }
        else sb.Append(glyph);
        return;
      }
      if (i < 0)
      {
        LogOnce(id + "|" + seg.Name, "Loc: '" + id + "' is missing arg {" + seg.Name + "}");
        sb.Append('{').Append(seg.Name).Append('}');
        return;
      }
      if (args.IsText(i)) { sb.Append(args.TextAt(i)); return; }
      long v = args.NumberAt(i);
      switch (seg.Type)
      {
        case LocArgType.Money: AppendMoney(sb, v); break;
        case LocArgType.Clock: AppendClock(sb, v); break;
        default: AppendInt(sb, v); break;
      }
    }

    string Missing(string id)
    {
      if (_missing.TryGetValue(id, out var shown)) return shown;
      shown = "[[" + id + "]]";
      _missing[id] = shown;
      Log?.Invoke("Loc: missing id '" + id + "'");
      return shown;
    }

    void LogOnce(string key, string message)
    {
      if (_logged.Add(key)) Log?.Invoke(message);
    }

    // ---- pseudo-locale ----------------------------------------------------------------------

    void EnsurePseudo(Entry e)
    {
      if (e.PseudoSegs != null) return;
      e.PseudoSegs = LocPseudo.Transform(e.Segs);
      if (e.Literal != null) e.PseudoLiteral = e.PseudoSegs.Length == 1 ? e.PseudoSegs[0].Text : ConcatLiterals(e.PseudoSegs);
    }

    static string ConcatLiterals(Seg[] segs)
    {
      var sb = new StringBuilder();
      foreach (var s in segs) sb.Append(s.Text);
      return sb.ToString();
    }
  }
}
