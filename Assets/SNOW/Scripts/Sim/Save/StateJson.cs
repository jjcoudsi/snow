// Snow.Sim save: GameState <-> JsonNode by walking public instance fields of the concrete, declared
// types (W2-11). No type names in the file and no polymorphism: a field's declared type decides how it
// is read. Fields are written in declaration (metadata) order, so output is stable. Missing keys keep
// the field's constructor default (new fields in later builds load from old saves); unknown keys are
// ignored. Never throws: problems are collected as errors.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace Snow.Sim.Save
{
  internal sealed class StateJson
  {
    public const int MaxDepth = 32;
    public const int MaxListLength = 100_000;

    static readonly Dictionary<Type, FieldInfo[]> FieldCache = new Dictionary<Type, FieldInfo[]>();
    static readonly object CacheLock = new object();

    readonly HashSet<Type> _skip;
    public readonly List<string> Errors = new List<string>();

    /// <param name="skip">Types written elsewhere (clock, rng): fields of these types are left out.</param>
    public StateJson(params Type[] skip) { _skip = new HashSet<Type>(skip ?? Array.Empty<Type>()); }

    /// <summary>Public, non-static, non-[NonSerialized] instance fields in declaration order.</summary>
    public static FieldInfo[] Fields(Type t)
    {
      lock (CacheLock)
      {
        if (FieldCache.TryGetValue(t, out FieldInfo[] f)) return f;
        var list = new List<FieldInfo>();
        foreach (var fi in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
          if (!fi.IsNotSerialized) list.Add(fi);
        list.Sort((a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
        f = list.ToArray();
        FieldCache[t] = f;
        return f;
      }
    }

    static bool IsList(Type t) => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>);

    // ---- write ------------------------------------------------------------------------------------

    public JsonNode Write(object value, Type t, string path, int depth = 0)
    {
      if (depth > MaxDepth) { Fail(path, "too deep"); return JsonNode.NewNull(); }
      if (value == null) return JsonNode.NewNull();
      if (t == typeof(bool)) return JsonNode.From((bool)value);
      if (t == typeof(int)) return JsonNode.From((int)value);
      if (t == typeof(long)) return JsonNode.From((long)value);
      if (t == typeof(short) || t == typeof(byte) || t == typeof(sbyte) || t == typeof(ushort) || t == typeof(uint))
        return JsonNode.From(Convert.ToInt64(value));
      if (t == typeof(ulong)) return JsonNode.From(((ulong)value).ToString(System.Globalization.CultureInfo.InvariantCulture));
      if (t == typeof(float)) return JsonNode.From((float)value);
      if (t == typeof(double)) return JsonNode.From((double)value);
      if (t == typeof(string)) return JsonNode.From((string)value);
      if (t.IsEnum)
      {
        string name = Enum.GetName(t, value);
        return name != null ? JsonNode.From(name) : JsonNode.From(Convert.ToInt64(value));
      }
      if (t == typeof(V2)) { var v = (V2)value; return JsonNode.NewArray().Add(JsonNode.From(v.X)).Add(JsonNode.From(v.Z)); }
      if (t == typeof(V3)) { var v = (V3)value; return JsonNode.NewArray().Add(JsonNode.From(v.X)).Add(JsonNode.From(v.Y)).Add(JsonNode.From(v.Z)); }
      if (t.IsArray || IsList(t))
      {
        Type et = t.IsArray ? t.GetElementType() : t.GetGenericArguments()[0];
        var arr = JsonNode.NewArray();
        int i = 0;
        foreach (object item in (IEnumerable)value) arr.Add(Write(item, et, path + "[" + i++ + "]", depth + 1));
        return arr;
      }
      if (!Supported(t, path)) return JsonNode.NewNull();
      var obj = JsonNode.NewObject();
      foreach (FieldInfo f in Fields(t))
      {
        if (_skip.Contains(f.FieldType)) continue;
        obj.Set(f.Name, Write(f.GetValue(value), f.FieldType, path + "." + f.Name, depth + 1));
      }
      return obj;
    }

    bool Supported(Type t, string path)
    {
      if (t.IsPrimitive || t.IsPointer || t.IsAbstract || t.IsInterface || t == typeof(object))
      { Fail(path, "unsupported type " + t.Name); return false; }
      if (t.IsGenericType) { Fail(path, "unsupported generic " + t.Name); return false; }
      if (!t.IsDefined(typeof(SerializableAttribute), false)) { Fail(path, t.Name + " is not [Serializable]"); return false; }
      return true;
    }

    // ---- read -------------------------------------------------------------------------------------

    /// <summary>Fills an existing object's fields from <paramref name="node"/> (missing keys keep defaults).</summary>
    public void Fill(object target, JsonNode node, string path, int depth = 0)
    {
      if (target == null) return;
      if (!node.IsObject) { Fail(path, "object expected"); return; }
      foreach (FieldInfo f in Fields(target.GetType()))
      {
        if (_skip.Contains(f.FieldType)) continue;
        JsonNode child = node[f.Name];
        if (child.IsMissing) continue;
        object current = f.GetValue(target);
        object v = Read(child, f.FieldType, current, path + "." + f.Name, depth + 1, out bool ok);
        if (ok) f.SetValue(target, v);
      }
    }

    /// <summary>Reads a value of declared type <paramref name="t"/>; <paramref name="current"/> is the field's
    /// default (kept on error).</summary>
    public object Read(JsonNode n, Type t, object current, string path, int depth, out bool ok)
    {
      ok = false;
      if (depth > MaxDepth) { Fail(path, "too deep"); return current; }
      if (t == typeof(bool)) { if (n.TryGetBool(out bool b)) { ok = true; return b; } return Bad(path, current); }
      if (t == typeof(int)) { if (n.TryGetInt(out int v)) { ok = true; return v; } return Bad(path, current); }
      if (t == typeof(long)) { if (n.TryGetLong(out long v)) { ok = true; return v; } return Bad(path, current); }
      if (t == typeof(short) || t == typeof(byte) || t == typeof(sbyte) || t == typeof(ushort) || t == typeof(uint))
      {
        if (n.TryGetLong(out long v))
          try { ok = true; return Convert.ChangeType(v, t, System.Globalization.CultureInfo.InvariantCulture); }
          catch (OverflowException) { ok = false; }
        return Bad(path, current);
      }
      if (t == typeof(ulong))
      {
        if (n.TryGetString(out string s) && ulong.TryParse(s, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out ulong u))
        { ok = true; return u; }
        return Bad(path, current);
      }
      // M1-15 S3-a: null, or a value that is not finite once cast, keeps the field's default (repair)
      if (t == typeof(float))
      {
        if (n.IsNull) return Keep(current);
        if (n.TryGetDouble(out double d)) { float f = (float)d; if (!Finite(f)) return Keep(current); ok = true; return f; }
        return Bad(path, current);
      }
      if (t == typeof(double))
      {
        if (n.IsNull) return Keep(current);
        if (n.TryGetDouble(out double d)) { if (double.IsNaN(d) || double.IsInfinity(d)) return Keep(current); ok = true; return d; }
        return Bad(path, current);
      }
      if (t == typeof(string))
      {
        if (n.IsNull) { ok = true; return null; }
        if (n.TryGetString(out string s)) { ok = true; return s; }
        return Bad(path, current);
      }
      if (t.IsEnum)
      {
        if (n.TryGetString(out string s) && Array.IndexOf(Enum.GetNames(t), s) >= 0) { ok = true; return Enum.Parse(t, s); }
        // M1-15 S3-c: an integer must name a defined value that fits the underlying type; otherwise keep the default
        if (n.TryGetLong(out long l))
        {
          object e;
          try { e = Enum.ToObject(t, l); } catch (ArgumentException) { return Keep(current); }
          if (Convert.ToInt64(e) != l || !Enum.IsDefined(t, e)) return Keep(current);
          ok = true; return e;
        }
        return Bad(path, current);
      }
      if (t == typeof(V2) || t == typeof(V3))
      {
        int len = t == typeof(V2) ? 2 : 3;
        if (!n.IsArray || n.Count != len) return Bad(path, current);
        var c = new float[len];
        for (int i = 0; i < len; i++)
        {
          if (!n[i].TryGetDouble(out double d)) return Bad(path, current);
          c[i] = (float)d;
          if (!Finite(c[i])) return Keep(current); // M1-15 S3-a
        }
        ok = true;
        return t == typeof(V2) ? (object)new V2(c[0], c[1]) : new V3(c[0], c[1], c[2]);
      }
      bool collection = t.IsArray || IsList(t);
      // M1-15 S2-a: a null collection keeps (or gets) an empty default instead of loading as null
      if (n.IsNull && collection) { if (current != null) return Keep(current); ok = true; return EmptyCollection(t); }
      if (n.IsNull && !t.IsValueType) { ok = true; return null; }
      if (collection)
      {
        if (!n.IsArray) return Bad(path, current);
        if (n.Count > MaxListLength) { Fail(path, "list too long"); return current; }
        Type et = t.IsArray ? t.GetElementType() : t.GetGenericArguments()[0];
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(et));
        for (int i = 0; i < n.Count; i++)
        {
          if (n[i].IsNull && !et.IsValueType && et != typeof(string)) continue; // M1-15 S2-a: drop null elements
          object item = Read(n[i], et, Default(et), path + "[" + i + "]", depth + 1, out bool itemOk);
          if (!itemOk) return current;
          list.Add(item);
        }
        if (t.IsArray)
        {
          Array a = Array.CreateInstance(et, list.Count);
          list.CopyTo(a, 0);
          ok = true;
          return a;
        }
        ok = true;
        return list;
      }
      if (!Supported(t, path)) return current;
      if (!n.IsObject) return Bad(path, current);
      object target = current ?? Default(t);
      if (target == null) { Fail(path, "cannot create " + t.Name); return current; }
      int before = Errors.Count;
      Fill(target, n, path, depth);
      ok = Errors.Count == before;
      return ok ? target : current;
    }

    static object Default(Type t)
    {
      if (t == typeof(string)) return null;
      try { return Activator.CreateInstance(t); }
      catch (Exception) { return null; }
    }

    object Bad(string path, object current) { Fail(path, "wrong type"); return current; }

    /// <summary>Not an error: the field keeps its default (ok stays false, so Fill does not assign).</summary>
    static object Keep(object current) => current;

    static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

    static object EmptyCollection(Type t)
    {
      Type et = t.IsArray ? t.GetElementType() : t.GetGenericArguments()[0];
      if (t.IsArray) return Array.CreateInstance(et, 0);
      return Activator.CreateInstance(typeof(List<>).MakeGenericType(et));
    }

    void Fail(string path, string what) { if (Errors.Count < 50) Errors.Add(path + ": " + what); }
  }
}
