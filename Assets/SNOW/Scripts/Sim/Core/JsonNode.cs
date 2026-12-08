// Snow.Sim core: a tiny JSON DOM, mapped by hand (no reflection, no type names).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Snow.Sim
{
  public enum JsonKind { Missing, Null, Bool, Number, String, Array, Object }

  /// <summary>
  /// One JSON value. Lookups never throw: a missing key, wrong index or wrong kind
  /// returns <see cref="Missing"/>, and every <c>AsX(def)</c> returns <c>def</c> when the
  /// value is absent or the wrong kind. Objects keep their key order (stable output).
  /// </summary>
  public sealed class JsonNode
  {
    /// <summary>Shared read-only sentinel for "not there". Never mutate it.</summary>
    public static readonly JsonNode Missing = new JsonNode(JsonKind.Missing);

    const int IndexThreshold = 8;

    public JsonKind Kind { get; }

    readonly bool _bool;
    readonly long _long;
    readonly double _double;
    readonly bool _isInteger;
    readonly string _string;
    readonly List<JsonNode> _items;
    readonly List<string> _keys;
    readonly List<JsonNode> _values;
    Dictionary<string, int> _index;

    JsonNode(JsonKind kind)
    {
      Kind = kind;
      if (kind == JsonKind.Array) _items = new List<JsonNode>();
      if (kind == JsonKind.Object) { _keys = new List<string>(); _values = new List<JsonNode>(); }
    }

    JsonNode(bool b) : this(JsonKind.Bool) { _bool = b; }
    JsonNode(long l) : this(JsonKind.Number) { _long = l; _double = l; _isInteger = true; }
    JsonNode(double d) : this(JsonKind.Number) { _double = d; }
    JsonNode(string s) : this(JsonKind.String) { _string = s; }

    // ---- factories -------------------------------------------------------------------

    public static JsonNode NewNull() => new JsonNode(JsonKind.Null);
    public static JsonNode NewObject() => new JsonNode(JsonKind.Object);
    public static JsonNode NewArray() => new JsonNode(JsonKind.Array);
    public static JsonNode From(bool b) => new JsonNode(b);
    public static JsonNode From(long l) => new JsonNode(l);
    public static JsonNode From(int i) => new JsonNode((long)i);
    /// <summary>A double; non-finite values become JSON null (JSON has no NaN/Infinity).</summary>
    public static JsonNode From(double d) =>
      double.IsNaN(d) || double.IsInfinity(d) ? NewNull() : new JsonNode(d);
    /// <summary>A float, stored as the double of its shortest decimal form (0.7f stays 0.7).</summary>
    public static JsonNode From(float f) =>
      float.IsNaN(f) || float.IsInfinity(f) ? NewNull()
        : new JsonNode(double.Parse(JsonWriter.FormatFloat(f), NumberStyles.Float, CultureInfo.InvariantCulture));
    /// <summary>A string; null becomes JSON null.</summary>
    public static JsonNode From(string s) => s == null ? NewNull() : new JsonNode(s);

    // ---- kind tests ------------------------------------------------------------------

    public bool IsMissing => Kind == JsonKind.Missing;
    /// <summary>True for JSON null and for missing values.</summary>
    public bool IsNullOrMissing => Kind == JsonKind.Null || Kind == JsonKind.Missing;
    public bool IsNull => Kind == JsonKind.Null;
    public bool IsBool => Kind == JsonKind.Bool;
    public bool IsNumber => Kind == JsonKind.Number;
    /// <summary>A number written without fraction or exponent that fits in a long.</summary>
    public bool IsInteger => Kind == JsonKind.Number && _isInteger;
    public bool IsString => Kind == JsonKind.String;
    public bool IsArray => Kind == JsonKind.Array;
    public bool IsObject => Kind == JsonKind.Object;

    // ---- containers ------------------------------------------------------------------

    /// <summary>Items in an array, properties in an object, else 0.</summary>
    public int Count => Kind == JsonKind.Array ? _items.Count : Kind == JsonKind.Object ? _keys.Count : 0;

    /// <summary>Array item, or Missing.</summary>
    public JsonNode this[int index] =>
      Kind == JsonKind.Array && index >= 0 && index < _items.Count ? _items[index] : Missing;

    /// <summary>Object property, or Missing.</summary>
    public JsonNode this[string key]
    {
      get
      {
        int i = IndexOf(key);
        return i >= 0 ? _values[i] : Missing;
      }
    }

    public bool Has(string key) => IndexOf(key) >= 0;

    /// <summary>Key of the i-th property (object order), or null.</summary>
    public string KeyAt(int i) => Kind == JsonKind.Object && i >= 0 && i < _keys.Count ? _keys[i] : null;
    /// <summary>Value of the i-th property (object order), or Missing.</summary>
    public JsonNode ValueAt(int i) => Kind == JsonKind.Object && i >= 0 && i < _values.Count ? _values[i] : Missing;

    int IndexOf(string key)
    {
      if (Kind != JsonKind.Object || key == null) return -1;
      if (_index != null) return _index.TryGetValue(key, out int i) ? i : -1;
      for (int k = 0; k < _keys.Count; k++)
        if (string.Equals(_keys[k], key, StringComparison.Ordinal)) return k;
      return -1;
    }

    void Mutable(JsonKind needed)
    {
      if (ReferenceEquals(this, Missing)) throw new InvalidOperationException("JsonNode.Missing is read-only");
      if (Kind != needed) throw new InvalidOperationException("JsonNode is " + Kind + ", not " + needed);
    }

    /// <summary>Sets a property. An existing key keeps its position. Returns this for chaining.</summary>
    public JsonNode Set(string key, JsonNode value)
    {
      Mutable(JsonKind.Object);
      if (key == null) throw new ArgumentNullException(nameof(key));
      value ??= NewNull();
      int i = IndexOf(key);
      if (i >= 0) { _values[i] = value; return this; }
      _keys.Add(key);
      _values.Add(value);
      if (_index != null) _index[key] = _keys.Count - 1;
      else if (_keys.Count > IndexThreshold)
      {
        _index = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int k = 0; k < _keys.Count; k++) _index[_keys[k]] = k;
      }
      return this;
    }

    public JsonNode Set(string key, long value) => Set(key, From(value));
    public JsonNode Set(string key, int value) => Set(key, From(value));
    public JsonNode Set(string key, double value) => Set(key, From(value));
    public JsonNode Set(string key, float value) => Set(key, From(value));
    public JsonNode Set(string key, bool value) => Set(key, From(value));
    public JsonNode Set(string key, string value) => Set(key, From(value));

    /// <summary>Appends to an array. Returns this for chaining.</summary>
    public JsonNode Add(JsonNode value)
    {
      Mutable(JsonKind.Array);
      _items.Add(value ?? NewNull());
      return this;
    }

    // ---- value reads (never throw) ---------------------------------------------------

    public bool TryGetLong(out long value)
    {
      value = 0;
      if (Kind != JsonKind.Number) return false;
      if (_isInteger) { value = _long; return true; }
      // Integral doubles such as 3.0 or 1e3 are accepted; fractions are not silently truncated.
      if (_double != Math.Floor(_double) || _double < -9.2233720368547758e18 || _double >= 9.2233720368547758e18) return false;
      value = (long)_double;
      return true;
    }

    public bool TryGetInt(out int value)
    {
      value = 0;
      if (!TryGetLong(out long l) || l < int.MinValue || l > int.MaxValue) return false;
      value = (int)l;
      return true;
    }

    public bool TryGetDouble(out double value)
    {
      value = Kind == JsonKind.Number ? _double : 0d;
      return Kind == JsonKind.Number;
    }

    public bool TryGetBool(out bool value)
    {
      value = Kind == JsonKind.Bool && _bool;
      return Kind == JsonKind.Bool;
    }

    public bool TryGetString(out string value)
    {
      value = Kind == JsonKind.String ? _string : null;
      return Kind == JsonKind.String;
    }

    public long AsLong(long def = 0) => TryGetLong(out long v) ? v : def;
    public int AsInt(int def = 0) => TryGetInt(out int v) ? v : def;
    public double AsDouble(double def = 0) => TryGetDouble(out double v) ? v : def;
    public float AsFloat(float def = 0) => TryGetDouble(out double v) ? (float)v : def;
    public bool AsBool(bool def = false) => TryGetBool(out bool v) ? v : def;
    public string AsString(string def = null) => TryGetString(out string v) ? v : def;

    // ---- paths -----------------------------------------------------------------------

    /// <summary>
    /// Dotted lookup, e.g. <c>"escape.hideSec.1"</c>. On an object a segment is a key; on an
    /// array it is an index ("0") or, failing that, the item whose <c>"id"</c> equals it
    /// (<c>"products.street_cut.bagCost"</c>). Returns Missing on any miss.
    /// </summary>
    public JsonNode Path(string path)
    {
      if (string.IsNullOrEmpty(path)) return this;
      JsonNode node = this;
      int start = 0;
      while (start <= path.Length)
      {
        int dot = path.IndexOf('.', start);
        if (dot < 0) dot = path.Length;
        node = node.Step(path.Substring(start, dot - start));
        if (node.IsMissing) return Missing;
        start = dot + 1;
      }
      return node;
    }

    JsonNode Step(string segment)
    {
      if (Kind == JsonKind.Object) return this[segment];
      if (Kind != JsonKind.Array) return Missing;
      if (int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out int index)) return this[index];
      for (int i = 0; i < _items.Count; i++)
        if (_items[i].IsObject && _items[i]["id"].AsString() == segment) return _items[i];
      return Missing;
    }

    // ---- equality and text -----------------------------------------------------------

    /// <summary>Structural equality. Numbers compare by value (1 equals 1.0); key order is ignored.</summary>
    public static bool DeepEquals(JsonNode a, JsonNode b)
    {
      if (ReferenceEquals(a, b)) return true;
      if (a == null || b == null || a.Kind != b.Kind) return false;
      switch (a.Kind)
      {
        case JsonKind.Missing:
        case JsonKind.Null: return true;
        case JsonKind.Bool: return a._bool == b._bool;
        case JsonKind.String: return string.Equals(a._string, b._string, StringComparison.Ordinal);
        case JsonKind.Number:
          return a._isInteger && b._isInteger ? a._long == b._long : a._double.Equals(b._double);
        case JsonKind.Array:
          if (a._items.Count != b._items.Count) return false;
          for (int i = 0; i < a._items.Count; i++)
            if (!DeepEquals(a._items[i], b._items[i])) return false;
          return true;
        default:
          if (a._keys.Count != b._keys.Count) return false;
          for (int i = 0; i < a._keys.Count; i++)
            if (!DeepEquals(a._values[i], b[a._keys[i]])) return false;
          return true;
      }
    }

    /// <summary>Serialises with <see cref="JsonWriter"/> (invariant culture, stable order).</summary>
    public string ToJson(bool pretty = false) => JsonWriter.Write(this, pretty);

    public override string ToString() => ToJson();

    // Raw accessors for the writer.
    internal long RawLong => _long;
    internal double RawDouble => _double;
    internal bool RawBool => _bool;
    internal string RawString => _string;
  }
}
