// Snow.Sim core: hand-written JSON writer. Invariant culture, no reflection, stable key order.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Snow.Sim
{
  /// <summary>
  /// Streaming JSON writer. Keys are written in the order the caller writes them, so the same
  /// state always gives the same bytes. Non-finite numbers are written as <c>null</c>.
  /// Misuse (a value where a key is needed, unbalanced End calls) throws
  /// <see cref="InvalidOperationException"/>: that is a programming error, not bad data.
  /// </summary>
  public sealed class JsonWriter
  {
    readonly StringBuilder _sb;
    readonly bool _pretty;
    // One entry per open container: true = object. _count = values written in it so far.
    readonly List<bool> _isObject = new List<bool>(16);
    readonly List<int> _count = new List<int>(16);
    bool _afterName;
    bool _rootDone;

    public JsonWriter(bool pretty = false, int capacity = 256)
    {
      _pretty = pretty;
      _sb = new StringBuilder(capacity);
    }

    public override string ToString() => _sb.ToString();

    /// <summary>Clears the output so the writer can be reused.</summary>
    public void Reset()
    {
      _sb.Clear();
      _isObject.Clear();
      _count.Clear();
      _afterName = false;
      _rootDone = false;
    }

    // ---- structure -------------------------------------------------------------------

    public JsonWriter BeginObject() { BeforeValue(); _sb.Append('{'); Push(true); return this; }
    public JsonWriter EndObject() { Pop(true, '}'); return this; }
    public JsonWriter BeginArray() { BeforeValue(); _sb.Append('['); Push(false); return this; }
    public JsonWriter EndArray() { Pop(false, ']'); return this; }

    /// <summary>Writes a property name; the next call must write its value.</summary>
    public JsonWriter Name(string name)
    {
      if (name == null) throw new ArgumentNullException(nameof(name));
      int depth = _isObject.Count;
      if (depth == 0 || !_isObject[depth - 1] || _afterName)
        throw new InvalidOperationException("JsonWriter: Name() is only valid inside an object, before a value");
      if (_count[depth - 1] > 0) _sb.Append(',');
      NewLine(depth);
      WriteString(_sb, name);
      _sb.Append(_pretty ? ": " : ":");
      _afterName = true;
      return this;
    }

    // ---- values ----------------------------------------------------------------------

    public JsonWriter Null() { BeforeValue(); _sb.Append("null"); return this; }
    public JsonWriter Value(bool b) { BeforeValue(); _sb.Append(b ? "true" : "false"); return this; }
    public JsonWriter Value(long l) { BeforeValue(); _sb.Append(l.ToString(CultureInfo.InvariantCulture)); return this; }
    public JsonWriter Value(int i) => Value((long)i);

    public JsonWriter Value(double d)
    {
      BeforeValue();
      _sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : FormatDouble(d));
      return this;
    }

    public JsonWriter Value(float f)
    {
      BeforeValue();
      _sb.Append(float.IsNaN(f) || float.IsInfinity(f) ? "null" : FormatFloat(f));
      return this;
    }

    public JsonWriter Value(string s)
    {
      BeforeValue();
      if (s == null) _sb.Append("null"); else WriteString(_sb, s);
      return this;
    }

    // Name + value shortcuts.
    public JsonWriter Prop(string name, string v) => Name(name).Value(v);
    public JsonWriter Prop(string name, long v) => Name(name).Value(v);
    public JsonWriter Prop(string name, int v) => Name(name).Value(v);
    public JsonWriter Prop(string name, double v) => Name(name).Value(v);
    public JsonWriter Prop(string name, float v) => Name(name).Value(v);
    public JsonWriter Prop(string name, bool v) => Name(name).Value(v);
    public JsonWriter Prop(string name, JsonNode v) => Name(name).Node(v);

    /// <summary>Writes a whole DOM node. Missing is written as null.</summary>
    public JsonWriter Node(JsonNode n)
    {
      if (n == null || n.IsNullOrMissing) return Null();
      switch (n.Kind)
      {
        case JsonKind.Bool: return Value(n.RawBool);
        case JsonKind.String: return Value(n.RawString);
        case JsonKind.Number: return n.IsInteger ? Value(n.RawLong) : Value(n.RawDouble);
        case JsonKind.Array:
          BeginArray();
          for (int i = 0; i < n.Count; i++) Node(n[i]);
          return EndArray();
        default:
          BeginObject();
          for (int i = 0; i < n.Count; i++) Name(n.KeyAt(i)).Node(n.ValueAt(i));
          return EndObject();
      }
    }

    /// <summary>Serialises a node to a string.</summary>
    public static string Write(JsonNode node, bool pretty = false)
    {
      var w = new JsonWriter(pretty);
      w.Node(node);
      return w.ToString();
    }

    // ---- number and string formatting ------------------------------------------------

    /// <summary>Shortest invariant text that parses back to exactly the same double.</summary>
    public static string FormatDouble(double d)
    {
      string s = d.ToString("R", CultureInfo.InvariantCulture);
      // Older runtimes (Mono/.NET Framework) have "R" values that do not round-trip; G17 always does.
      if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double back) || !back.Equals(d))
        s = d.ToString("G17", CultureInfo.InvariantCulture);
      return s;
    }

    /// <summary>Shortest invariant text that parses back to exactly the same float.</summary>
    public static string FormatFloat(float f)
    {
      string s = f.ToString("R", CultureInfo.InvariantCulture);
      if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float back) || !back.Equals(f))
        s = f.ToString("G9", CultureInfo.InvariantCulture);
      return s;
    }

    /// <summary>Writes a quoted, escaped JSON string. Non-ASCII text is written as-is (UTF-8 files);
    /// control characters, U+2028/9 and lone surrogates are \u-escaped so they survive any encoder.</summary>
    public static void WriteString(StringBuilder sb, string s)
    {
      sb.Append('"');
      for (int i = 0; i < s.Length; i++)
      {
        char c = s[i];
        switch (c)
        {
          case '"': sb.Append("\\\""); continue;
          case '\\': sb.Append("\\\\"); continue;
          case '\n': sb.Append("\\n"); continue;
          case '\r': sb.Append("\\r"); continue;
          case '\t': sb.Append("\\t"); continue;
          case '\b': sb.Append("\\b"); continue;
          case '\f': sb.Append("\\f"); continue;
        }
        bool escape = c < 0x20 || c == (char)0x2028 || c == (char)0x2029;
        if (char.IsHighSurrogate(c))
        {
          if (i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) { sb.Append(c).Append(s[i + 1]); i++; continue; }
          escape = true;
        }
        else if (char.IsLowSurrogate(c)) escape = true;
        if (escape) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
        else sb.Append(c);
      }
      sb.Append('"');
    }

    // ---- internals -------------------------------------------------------------------

    void BeforeValue()
    {
      int depth = _isObject.Count;
      if (depth == 0)
      {
        if (_rootDone) throw new InvalidOperationException("JsonWriter: only one root value is allowed");
        _rootDone = true;
        return;
      }
      if (_isObject[depth - 1])
      {
        if (!_afterName) throw new InvalidOperationException("JsonWriter: a value inside an object needs Name() first");
        _afterName = false;
      }
      else
      {
        if (_count[depth - 1] > 0) _sb.Append(',');
        NewLine(depth);
      }
      _count[depth - 1]++;
    }

    void Push(bool isObject)
    {
      _isObject.Add(isObject);
      _count.Add(0);
    }

    void Pop(bool isObject, char close)
    {
      int depth = _isObject.Count;
      if (depth == 0 || _isObject[depth - 1] != isObject || _afterName)
        throw new InvalidOperationException("JsonWriter: unbalanced End" + (isObject ? "Object" : "Array"));
      bool empty = _count[depth - 1] == 0;
      _isObject.RemoveAt(depth - 1);
      _count.RemoveAt(depth - 1);
      if (!empty) NewLine(depth - 1);
      _sb.Append(close);
    }

    void NewLine(int depth)
    {
      if (!_pretty) return;
      _sb.Append('\n');
      _sb.Append(' ', depth * 2);
    }
  }
}
