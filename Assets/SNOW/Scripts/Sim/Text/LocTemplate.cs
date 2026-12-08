// Template parsing for Loc: splits a string once, at load, into literal / placeholder / plural segments.
// Syntax (see docs/studio/wave3/strings-index.md):
//   {name}                       text the caller passes in, already formatted
//   {name:money|int|clock|key}   typed value, formatted by Loc
//   {name, plural, one {# pack} other {# packs}}   ICU subset; selectors zero/one/two/few/many/other or =N;
//                                                  'other' is mandatory; '#' is the number, inside branches only
// Names are [A-Za-z][A-Za-z0-9_]*. A stray '{' or '}' is a load error.
using System.Collections.Generic;
using System.Text;

namespace Snow.Sim.Text
{
  public sealed class LocFormatException : System.Exception
  {
    public LocFormatException(string message) : base(message) { }
  }

  public enum LocArgType { Text, Int, Money, Clock, Key, Plural }

  /// <summary>One placeholder found in a template (for lint tests and call-site checks).</summary>
  public readonly struct LocPlaceholder
  {
    public readonly string Name;
    public readonly LocArgType Type;
    public LocPlaceholder(string name, LocArgType type) { Name = name; Type = type; }
    public override string ToString() => "{" + Name + ":" + Type + "}";
  }

  internal enum SegKind { Literal, Arg, Plural, Hash }

  internal sealed class PluralBranch
  {
    public string Selector;   // "one", "other", "=0", ...
    public long Exact;        // value for "=N" selectors
    public bool IsExact;
    public Seg[] Body;
  }

  internal sealed class Seg
  {
    public SegKind Kind;
    public string Text;       // Literal
    public string Name;       // Arg / Plural
    public LocArgType Type;   // Arg
    public PluralBranch[] Branches; // Plural
    public PluralBranch Other;      // Plural, never null after parse
  }

  internal static class LocTemplate
  {
    static readonly string[] Categories = { "zero", "one", "two", "few", "many", "other" };

    public static Seg[] Parse(string id, string text)
    {
      int i = 0;
      var segs = ParseSeq(id, text, ref i, false);
      if (i != text.Length) throw Err(id, text, i, "unmatched '}'");
      return segs;
    }

    static Seg[] ParseSeq(string id, string s, ref int i, bool inPlural)
    {
      var list = new List<Seg>(4);
      var lit = new StringBuilder();
      while (i < s.Length)
      {
        char c = s[i];
        if (c == '}')
        {
          if (inPlural) break;
          throw Err(id, s, i, "unmatched '}'");
        }
        if (c == '#' && inPlural)
        {
          Flush(list, lit);
          list.Add(new Seg { Kind = SegKind.Hash });
          i++;
          continue;
        }
        if (c != '{') { lit.Append(c); i++; continue; }
        Flush(list, lit);
        list.Add(ParsePlaceholder(id, s, ref i));
      }
      Flush(list, lit);
      return list.ToArray();
    }

    static void Flush(List<Seg> list, StringBuilder lit)
    {
      if (lit.Length == 0) return;
      list.Add(new Seg { Kind = SegKind.Literal, Text = lit.ToString() });
      lit.Clear();
    }

    // At s[i] == '{'. Leaves i after the matching '}'.
    static Seg ParsePlaceholder(string id, string s, ref int i)
    {
      int open = i;
      i++;
      SkipWs(s, ref i);
      string name = ReadName(id, s, ref i, "placeholder name");
      SkipWs(s, ref i);
      if (i >= s.Length) throw Err(id, s, open, "unterminated placeholder");
      char c = s[i];
      if (c == '}') { i++; return new Seg { Kind = SegKind.Arg, Name = name, Type = LocArgType.Text }; }
      if (c == ':')
      {
        i++;
        SkipWs(s, ref i);
        string type = ReadName(id, s, ref i, "placeholder type");
        SkipWs(s, ref i);
        if (i >= s.Length || s[i] != '}') throw Err(id, s, i, "expected '}' after type of {" + name + "}");
        i++;
        return new Seg { Kind = SegKind.Arg, Name = name, Type = ParseType(id, s, open, type) };
      }
      if (c == ',')
      {
        i++;
        SkipWs(s, ref i);
        string kw = ReadName(id, s, ref i, "plural keyword");
        if (kw != "plural") throw Err(id, s, open, "only 'plural' is supported after ',' (got '" + kw + "')");
        SkipWs(s, ref i);
        if (i >= s.Length || s[i] != ',') throw Err(id, s, i, "expected ',' after 'plural'");
        i++;
        var branches = new List<PluralBranch>(2);
        PluralBranch other = null;
        while (true)
        {
          SkipWs(s, ref i);
          if (i >= s.Length) throw Err(id, s, open, "unterminated plural");
          if (s[i] == '}') { i++; break; }
          var b = new PluralBranch();
          if (s[i] == '=')
          {
            i++;
            int start = i;
            long v = 0;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9') { v = v * 10 + (s[i] - '0'); i++; }
            if (i == start) throw Err(id, s, i, "expected a number after '='");
            b.IsExact = true;
            b.Exact = v;
            b.Selector = "=" + s.Substring(start, i - start);
          }
          else
          {
            b.Selector = ReadName(id, s, ref i, "plural selector");
            if (System.Array.IndexOf(Categories, b.Selector) < 0)
              throw Err(id, s, i, "unknown plural selector '" + b.Selector + "'");
          }
          foreach (var prev in branches)
            if (prev.Selector == b.Selector) throw Err(id, s, i, "duplicate plural selector '" + b.Selector + "'");
          SkipWs(s, ref i);
          if (i >= s.Length || s[i] != '{') throw Err(id, s, i, "expected '{' after plural selector '" + b.Selector + "'");
          i++;
          b.Body = ParseSeq(id, s, ref i, true);
          if (i >= s.Length || s[i] != '}') throw Err(id, s, i, "unterminated plural branch '" + b.Selector + "'");
          i++;
          branches.Add(b);
          if (b.Selector == "other") other = b;
        }
        if (other == null) throw Err(id, s, open, "plural {" + name + "} has no 'other' branch");
        return new Seg { Kind = SegKind.Plural, Name = name, Type = LocArgType.Plural, Branches = branches.ToArray(), Other = other };
      }
      throw Err(id, s, i, "unexpected '" + c + "' in placeholder {" + name + "}");
    }

    static LocArgType ParseType(string id, string s, int pos, string type)
    {
      switch (type)
      {
        case "money": return LocArgType.Money;
        case "int": return LocArgType.Int;
        case "clock": return LocArgType.Clock;
        case "key": return LocArgType.Key;
        default: throw Err(id, s, pos, "unknown placeholder type '" + type + "' (money, int, clock, key)");
      }
    }

    static string ReadName(string id, string s, ref int i, string what)
    {
      int start = i;
      if (i >= s.Length || !IsAlpha(s[i])) throw Err(id, s, i, "expected " + what);
      i++;
      while (i < s.Length && (IsAlpha(s[i]) || (s[i] >= '0' && s[i] <= '9') || s[i] == '_')) i++;
      return s.Substring(start, i - start);
    }

    static bool IsAlpha(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

    static void SkipWs(string s, ref int i)
    {
      while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
    }

    static LocFormatException Err(string id, string s, int pos, string msg)
    {
      return new LocFormatException("'" + id + "' at char " + pos + ": " + msg + " in \"" + s + "\"");
    }

    public static void CollectPlaceholders(Seg[] segs, List<LocPlaceholder> into)
    {
      foreach (var seg in segs)
      {
        if (seg.Kind == SegKind.Arg || seg.Kind == SegKind.Plural)
        {
          bool dup = false;
          foreach (var p in into) if (p.Name == seg.Name && p.Type == seg.Type) { dup = true; break; }
          if (!dup) into.Add(new LocPlaceholder(seg.Name, seg.Type));
        }
        if (seg.Kind == SegKind.Plural)
          foreach (var b in seg.Branches) CollectPlaceholders(b.Body, into);
      }
    }
  }
}
