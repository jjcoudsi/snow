// Minimal flat JSON object reader for string tables: { "id": "text", ... } with standard escapes.
// Kept private to Sim/Text so Loc does not depend on Sim/Core/Json. Anything else (nested objects,
// numbers, arrays) is a load error: string tables are flat by contract (ARCHITECTURE section 5).
using System.Collections.Generic;
using System.Text;

namespace Snow.Sim.Text
{
  internal static class LocJson
  {
    public static List<KeyValuePair<string, string>> ParseFlat(string json)
    {
      if (json == null) throw new LocFormatException("string table JSON is null");
      var result = new List<KeyValuePair<string, string>>(1024);
      var seen = new HashSet<string>();
      var sb = new StringBuilder(256);
      int i = 0;
      if (json.Length > 0 && json[0] == '\ufeff') i = 1;
      SkipWs(json, ref i);
      Expect(json, ref i, '{');
      SkipWs(json, ref i);
      if (Peek(json, i) == '}') { i++; SkipWs(json, ref i); EndCheck(json, i); return result; }
      while (true)
      {
        SkipWs(json, ref i);
        string key = ReadString(json, ref i, sb);
        SkipWs(json, ref i);
        Expect(json, ref i, ':');
        SkipWs(json, ref i);
        if (Peek(json, i) != '"')
          throw Err(json, i, "value of '" + key + "' must be a string");
        string value = ReadString(json, ref i, sb);
        if (!seen.Add(key)) throw Err(json, i, "duplicate id '" + key + "'");
        result.Add(new KeyValuePair<string, string>(key, value));
        SkipWs(json, ref i);
        char c = Peek(json, i);
        if (c == ',') { i++; continue; }
        if (c == '}') { i++; break; }
        throw Err(json, i, "expected ',' or '}'");
      }
      SkipWs(json, ref i);
      EndCheck(json, i);
      return result;
    }

    static void EndCheck(string s, int i)
    {
      if (i != s.Length) throw Err(s, i, "unexpected text after the closing '}'");
    }

    static char Peek(string s, int i) => i < s.Length ? s[i] : '\0';

    static void SkipWs(string s, ref int i)
    {
      while (i < s.Length)
      {
        char c = s[i];
        if (c == ' ' || c == '\t' || c == '\r' || c == '\n') i++;
        else break;
      }
    }

    static void Expect(string s, ref int i, char c)
    {
      if (Peek(s, i) != c) throw Err(s, i, "expected '" + c + "'");
      i++;
    }

    static string ReadString(string s, ref int i, StringBuilder sb)
    {
      Expect(s, ref i, '"');
      sb.Clear();
      while (true)
      {
        if (i >= s.Length) throw Err(s, i, "unterminated string");
        char c = s[i++];
        if (c == '"') return sb.ToString();
        if (c < ' ') throw Err(s, i - 1, "control character in string");
        if (c != '\\') { sb.Append(c); continue; }
        if (i >= s.Length) throw Err(s, i, "unterminated escape");
        char e = s[i++];
        switch (e)
        {
          case '"': sb.Append('"'); break;
          case '\\': sb.Append('\\'); break;
          case '/': sb.Append('/'); break;
          case 'b': sb.Append('\b'); break;
          case 'f': sb.Append('\f'); break;
          case 'n': sb.Append('\n'); break;
          case 'r': sb.Append('\r'); break;
          case 't': sb.Append('\t'); break;
          case 'u':
            if (i + 4 > s.Length) throw Err(s, i, "short \\u escape");
            int code = 0;
            for (int k = 0; k < 4; k++)
            {
              int h = Hex(s[i + k]);
              if (h < 0) throw Err(s, i + k, "bad hex digit in \\u escape");
              code = code * 16 + h;
            }
            i += 4;
            sb.Append((char)code);
            break;
          default: throw Err(s, i - 1, "unknown escape '\\" + e + "'");
        }
      }
    }

    static int Hex(char c)
    {
      if (c >= '0' && c <= '9') return c - '0';
      if (c >= 'a' && c <= 'f') return c - 'a' + 10;
      if (c >= 'A' && c <= 'F') return c - 'A' + 10;
      return -1;
    }

    static LocFormatException Err(string s, int pos, string msg)
    {
      int line = 1, col = 1;
      for (int k = 0; k < pos && k < s.Length; k++)
      {
        if (s[k] == '\n') { line++; col = 1; } else col++;
      }
      return new LocFormatException("string table JSON line " + line + " col " + col + ": " + msg);
    }
  }
}
