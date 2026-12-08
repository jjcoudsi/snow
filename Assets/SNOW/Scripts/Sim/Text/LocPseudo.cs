// Pseudo-locale (dev only): "Hand Dex 3 packs" -> "[Ĥàñđ Ðéx 3 þàçķš·····]".
// Accents every ASCII letter in literal text, wraps in brackets and pads to about +35% length, so
// any on-screen text without brackets is hardcoded and any clipped box is too small for translation.
// Placeholders and plural structure are kept, so formatting still runs on the pseudo template.
// Accented glyphs are from Latin-1 / Latin Extended-A only (the M1 font budget).
using System.Collections.Generic;
using System.Text;

namespace Snow.Sim.Text
{
  public static class LocPseudo
  {
    const string Lower = "\u00e0b\u00e7\u0111\u00e9f\u011d\u0125\u00ee\u0135\u0137\u013cm\u00f1\u00f6\u00feq\u0155\u0161\u0163\u00fbv\u0175x\u00fd\u017e";
    const string Upper = "\u00c5B\u00c7\u00d0\u00c9F\u011c\u0124\u00ce\u0134\u0136\u013bM\u00d1\u00d6\u00deQ\u0154\u0160\u0162\u00dbV\u0174X\u00dd\u017d";
    public const char Pad = '\u00b7';
    public const double Expansion = 0.35;
    const int ArgEstimate = 4; // chars a placeholder is assumed to take, for padding

    /// <summary>Accents a plain string (no brackets, no padding).</summary>
    public static string Accent(string s)
    {
      var sb = new StringBuilder(s.Length);
      AppendAccented(sb, s);
      return sb.ToString();
    }

    /// <summary>Full pseudo transform of a plain string: accents, brackets, +35% padding.</summary>
    public static string Apply(string s)
    {
      var sb = new StringBuilder(s.Length * 2 + 2);
      sb.Append('[');
      AppendAccented(sb, s);
      sb.Append(Pad, PadFor(s.Length));
      sb.Append(']');
      return sb.ToString();
    }

    public static int PadFor(int length)
    {
      int pad = (int)System.Math.Ceiling(length * Expansion);
      return pad < 1 ? 1 : pad;
    }

    static void AppendAccented(StringBuilder sb, string s)
    {
      foreach (char c in s)
      {
        if (c >= 'a' && c <= 'z') sb.Append(Lower[c - 'a']);
        else if (c >= 'A' && c <= 'Z') sb.Append(Upper[c - 'A']);
        else sb.Append(c);
      }
    }

    internal static Seg[] Transform(Seg[] segs)
    {
      var list = new List<Seg>(segs.Length + 2);
      list.Add(new Seg { Kind = SegKind.Literal, Text = "[" });
      int len = 0;
      foreach (var seg in segs) list.Add(Map(seg, ref len));
      list.Add(new Seg { Kind = SegKind.Literal, Text = new string(Pad, PadFor(len)) + "]" });
      return Merge(list);
    }

    static Seg Map(Seg seg, ref int len)
    {
      switch (seg.Kind)
      {
        case SegKind.Literal:
          len += seg.Text.Length;
          return new Seg { Kind = SegKind.Literal, Text = Accent(seg.Text) };
        case SegKind.Plural:
        {
          var branches = new PluralBranch[seg.Branches.Length];
          PluralBranch other = null;
          int otherLen = 0;
          for (int i = 0; i < branches.Length; i++)
          {
            var b = seg.Branches[i];
            int bl = 0;
            var body = new Seg[b.Body.Length];
            for (int k = 0; k < body.Length; k++) body[k] = Map(b.Body[k], ref bl);
            branches[i] = new PluralBranch { Selector = b.Selector, Exact = b.Exact, IsExact = b.IsExact, Body = Merge(new List<Seg>(body)) };
            if (b == seg.Other) { other = branches[i]; otherLen = bl; }
          }
          len += otherLen;
          return new Seg { Kind = SegKind.Plural, Name = seg.Name, Type = seg.Type, Branches = branches, Other = other };
        }
        case SegKind.Hash:
          len += 1;
          return seg;
        default:
          len += ArgEstimate;
          return seg;
      }
    }

    static Seg[] Merge(List<Seg> list)
    {
      var outList = new List<Seg>(list.Count);
      foreach (var s in list)
      {
        int last = outList.Count - 1;
        if (s.Kind == SegKind.Literal && last >= 0 && outList[last].Kind == SegKind.Literal)
          outList[last] = new Seg { Kind = SegKind.Literal, Text = outList[last].Text + s.Text };
        else outList.Add(s);
      }
      return outList.ToArray();
    }
  }
}
