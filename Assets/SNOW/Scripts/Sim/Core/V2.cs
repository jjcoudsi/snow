// Snow.Sim core: small value vectors with no engine types.
using System;
using System.Globalization;

namespace Snow.Sim
{
  /// <summary>
  /// A point or direction on the ground plane. X and Z match Unity's world x and z,
  /// so the Runtime side converts with <c>new Vector3(v.X, y, v.Z)</c>.
  /// </summary>
  [Serializable]
  public readonly struct V2 : IEquatable<V2>
  {
    public readonly float X;
    public readonly float Z;

    public V2(float x, float z) { X = x; Z = z; }

    public static V2 Zero => default;
    public static V2 UnitX => new V2(1f, 0f);
    public static V2 UnitZ => new V2(0f, 1f);

    public float SqrLength => X * X + Z * Z;
    public float Length => (float)Math.Sqrt(SqrLength);

    /// <summary>Unit vector, or zero when the length is (nearly) zero. Never NaN.</summary>
    public V2 Normalized
    {
      get
      {
        float len = Length;
        return len > 1e-6f ? new V2(X / len, Z / len) : Zero;
      }
    }

    public static V2 operator +(V2 a, V2 b) => new V2(a.X + b.X, a.Z + b.Z);
    public static V2 operator -(V2 a, V2 b) => new V2(a.X - b.X, a.Z - b.Z);
    public static V2 operator -(V2 a) => new V2(-a.X, -a.Z);
    public static V2 operator *(V2 a, float s) => new V2(a.X * s, a.Z * s);
    public static V2 operator *(float s, V2 a) => new V2(a.X * s, a.Z * s);
    public static V2 operator /(V2 a, float s) => new V2(a.X / s, a.Z / s);
    public static bool operator ==(V2 a, V2 b) => a.Equals(b);
    public static bool operator !=(V2 a, V2 b) => !a.Equals(b);

    public static float Dot(V2 a, V2 b) => a.X * b.X + a.Z * b.Z;
    /// <summary>2D cross product (signed area); positive when b is counter-clockwise from a.</summary>
    public static float Cross(V2 a, V2 b) => a.X * b.Z - a.Z * b.X;
    public static float Distance(V2 a, V2 b) => (a - b).Length;
    public static float SqrDistance(V2 a, V2 b) => (a - b).SqrLength;

    public static V2 Lerp(V2 a, V2 b, float t)
    {
      if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
      return new V2(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t);
    }

    /// <summary>Moves from towards to by at most maxStep; never overshoots.</summary>
    public static V2 MoveTowards(V2 from, V2 to, float maxStep)
    {
      V2 d = to - from;
      float len = d.Length;
      if (len <= maxStep || len <= 1e-6f) return to;
      return from + d * (maxStep / len);
    }

    public bool Equals(V2 other) => X.Equals(other.X) && Z.Equals(other.Z);
    public override bool Equals(object obj) => obj is V2 v && Equals(v);
    public override int GetHashCode() => unchecked(X.GetHashCode() * 397 ^ Z.GetHashCode());

    public override string ToString() =>
      "(" + X.ToString("0.###", CultureInfo.InvariantCulture) + ", " + Z.ToString("0.###", CultureInfo.InvariantCulture) + ")";
  }
}
