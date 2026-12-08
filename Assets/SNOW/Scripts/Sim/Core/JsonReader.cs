// Snow.Sim core: hand-written JSON reader. Strict RFC 8259, invariant culture, never throws.
using System;
using System.Globalization;
using System.Text;

namespace Snow.Sim
{
  /// <summary>
  /// Parses JSON text into a <see cref="JsonNode"/> tree. Strict: no comments, no trailing
  /// commas, no NaN/Infinity, no duplicate keys, nothing after the root value (a leading UTF-8
  /// BOM and surrounding whitespace are allowed). Bad input returns false with an error like
  /// <c>"line 3, col 7: expected ':'"</c>; it never throws.
  /// </summary>
  public static class JsonReader
  {
    /// <summary>Deepest nesting accepted (hostile input guard).</summary>
    public const int DefaultMaxDepth = 64;

    public static bool TryParse(string text, out JsonNode root, out string error) =>
      TryParse(text, DefaultMaxDepth, int.MaxValue, out root, out error);

    /// <param name="maxDepth">deepest array/object nesting accepted</param>
    /// <param name="maxChars">longest text accepted (save files use a size cap)</param>
    public static bool TryParse(string text, int maxDepth, int maxChars, out JsonNode root, out string error)
    {
      root = JsonNode.Missing;
      error = null;
      if (text == null) { error = "no text"; return false; }
      if (text.Length > maxChars) { error = "text too long (" + text.Length + " chars, max " + maxChars + ")"; return false; }
      try
      {
        var p = new Parser(text, maxDepth);
        if (p.Pos < text.Length && text[p.Pos] == '\ufeff') p.Pos++;
        p.SkipWs();
        if (!p.ParseValue(0, out JsonNode value)) { error = p.Error; return false; }
        p.SkipWs();
        if (p.Pos != text.Length) { error = p.Where() + "unexpected text after the root value"; return false; }
        root = value;
        return true;
      }
      catch (Exception e)
      {
        // Belt and braces: the parser has no throwing paths by design.
        error = "parser failure: " + e.GetType().Name;
        root = JsonNode.Missing;
        return false;
      }
    }

    /// <summary>Parses or returns null; the error is dropped. Handy for tests and optional data.</summary>
    public static JsonNode ParseOrNull(string text) => TryParse(text, out JsonNode n, out _) ? n : null;

    sealed class Parser
    {
      readonly string _s;
      readonly int _maxDepth;
      readonly StringBuilder _sb = new StringBuilder();
      public int Pos;
      public string Error;

      public Parser(string s, int maxDepth) { _s = s; _maxDepth = maxDepth; }

      public void SkipWs()
      {
        while (Pos < _s.Length)
        {
          char c = _s[Pos];
          if (c == ' ' || c == '\t' || c == '\n' || c == '\r') Pos++;
          else break;
        }
      }

      public string Where()
      {
        int line = 1, col = 1;
        for (int i = 0; i < Pos && i < _s.Length; i++)
        {
          if (_s[i] == '\n') { line++; col = 1; } else col++;
        }
        return "line " + line + ", col " + col + ": ";
      }

      bool Fail(string msg)
      {
        if (Error == null) Error = Where() + msg;
        return false;
      }

      public bool ParseValue(int depth, out JsonNode node)
      {
        node = JsonNode.Missing;
        if (Pos >= _s.Length) return Fail("unexpected end of text");
        char c = _s[Pos];
        switch (c)
        {
          case '{': return ParseObject(depth + 1, out node);
          case '[': return ParseArray(depth + 1, out node);
          case '"':
            if (!ParseString(out string s)) return false;
            node = JsonNode.From(s);
            return true;
          case 't': return Literal("true", JsonNode.From(true), out node);
          case 'f': return Literal("false", JsonNode.From(false), out node);
          case 'n': return Literal("null", JsonNode.NewNull(), out node);
          default:
            if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber(out node);
            return Fail("unexpected character '" + Printable(c) + "'");
        }
      }

      bool Literal(string word, JsonNode value, out JsonNode node)
      {
        node = JsonNode.Missing;
        if (string.CompareOrdinal(_s, Pos, word, 0, word.Length) != 0) return Fail("invalid literal");
        Pos += word.Length;
        node = value;
        return true;
      }

      bool ParseObject(int depth, out JsonNode node)
      {
        node = JsonNode.Missing;
        if (depth > _maxDepth) return Fail("nesting deeper than " + _maxDepth);
        var obj = JsonNode.NewObject();
        Pos++; // {
        SkipWs();
        if (Pos < _s.Length && _s[Pos] == '}') { Pos++; node = obj; return true; }
        while (true)
        {
          SkipWs();
          if (Pos >= _s.Length) return Fail("unexpected end of text in object");
          if (_s[Pos] != '"') return Fail("expected a quoted key");
          int keyPos = Pos;
          if (!ParseString(out string key)) return false;
          if (obj.Has(key)) { Pos = keyPos; return Fail("duplicate key \"" + key + "\""); }
          SkipWs();
          if (Pos >= _s.Length || _s[Pos] != ':') return Fail("expected ':'");
          Pos++;
          SkipWs();
          if (!ParseValue(depth, out JsonNode value)) return false;
          obj.Set(key, value);
          SkipWs();
          if (Pos >= _s.Length) return Fail("unexpected end of text in object");
          char c = _s[Pos++];
          if (c == '}') { node = obj; return true; }
          if (c != ',') { Pos--; return Fail("expected ',' or '}'"); }
        }
      }

      bool ParseArray(int depth, out JsonNode node)
      {
        node = JsonNode.Missing;
        if (depth > _maxDepth) return Fail("nesting deeper than " + _maxDepth);
        var arr = JsonNode.NewArray();
        Pos++; // [
        SkipWs();
        if (Pos < _s.Length && _s[Pos] == ']') { Pos++; node = arr; return true; }
        while (true)
        {
          SkipWs();
          if (!ParseValue(depth, out JsonNode value)) return false;
          arr.Add(value);
          SkipWs();
          if (Pos >= _s.Length) return Fail("unexpected end of text in array");
          char c = _s[Pos++];
          if (c == ']') { node = arr; return true; }
          if (c != ',') { Pos--; return Fail("expected ',' or ']'"); }
        }
      }

      bool ParseString(out string value)
      {
        value = null;
        Pos++; // opening quote
        _sb.Clear();
        while (true)
        {
          if (Pos >= _s.Length) return Fail("unterminated string");
          char c = _s[Pos++];
          if (c == '"') { value = _sb.ToString(); return true; }
          if (c < 0x20) { Pos--; return Fail("raw control character in string"); }
          if (c != '\\') { _sb.Append(c); continue; }
          if (Pos >= _s.Length) return Fail("unterminated escape");
          char e = _s[Pos++];
          switch (e)
          {
            case '"': _sb.Append('"'); break;
            case '\\': _sb.Append('\\'); break;
            case '/': _sb.Append('/'); break;
            case 'b': _sb.Append('\b'); break;
            case 'f': _sb.Append('\f'); break;
            case 'n': _sb.Append('\n'); break;
            case 'r': _sb.Append('\r'); break;
            case 't': _sb.Append('\t'); break;
            case 'u':
              if (Pos + 4 > _s.Length) return Fail("short \\u escape");
              int code = 0;
              for (int k = 0; k < 4; k++)
              {
                int h = Hex(_s[Pos + k]);
                if (h < 0) return Fail("bad hex digit in \\u escape");
                code = code * 16 + h;
              }
              Pos += 4;
              _sb.Append((char)code);
              break;
            default:
              Pos--;
              return Fail("invalid escape '\\" + Printable(e) + "'");
          }
        }
      }

      bool ParseNumber(out JsonNode node)
      {
        node = JsonNode.Missing;
        int start = Pos;
        bool isInteger = true;
        if (_s[Pos] == '-') Pos++;
        if (Pos >= _s.Length) return Fail("bad number");
        if (_s[Pos] == '0') Pos++;
        else if (_s[Pos] >= '1' && _s[Pos] <= '9') { while (Pos < _s.Length && IsDigit(_s[Pos])) Pos++; }
        else return Fail("bad number");
        if (Pos < _s.Length && _s[Pos] == '.')
        {
          isInteger = false;
          Pos++;
          if (Pos >= _s.Length || !IsDigit(_s[Pos])) return Fail("digit expected after '.'");
          while (Pos < _s.Length && IsDigit(_s[Pos])) Pos++;
        }
        if (Pos < _s.Length && (_s[Pos] == 'e' || _s[Pos] == 'E'))
        {
          isInteger = false;
          Pos++;
          if (Pos < _s.Length && (_s[Pos] == '+' || _s[Pos] == '-')) Pos++;
          if (Pos >= _s.Length || !IsDigit(_s[Pos])) return Fail("digit expected in exponent");
          while (Pos < _s.Length && IsDigit(_s[Pos])) Pos++;
        }
        string text = _s.Substring(start, Pos - start);
        if (isInteger && long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long l))
        {
          node = JsonNode.From(l);
          return true;
        }
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
            || double.IsNaN(d) || double.IsInfinity(d))
        {
          Pos = start;
          return Fail("number out of range");
        }
        node = JsonNode.From(d);
        return true;
      }

      static bool IsDigit(char c) => c >= '0' && c <= '9';

      static int Hex(char c)
      {
        if (c >= '0' && c <= '9') return c - '0';
        if (c >= 'a' && c <= 'f') return c - 'a' + 10;
        if (c >= 'A' && c <= 'F') return c - 'A' + 10;
        return -1;
      }

      static string Printable(char c) => c < 0x20 || c > 0x7e ? "\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture) : c.ToString();
    }
  }
}
