// Snow.Sim core: small value vectors with no engine types.
using System;
using System.Globalization;

namespace Snow.Sim
{
  /// <summary>A 3D point or direction (Y up, same axes as Unity) with no engine types.</summary>
  [Serializable]
  public readonly struct V3 : IEquatable<V3>
  {
    public readonly float X;
    public readonly float Y;
    public readonly float Z;

    public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
    public V3(V2 ground, float y) { X = ground.X; Y = y; Z = ground.Z; }

    public static V3 Zero => default;
    public static V3 Up => new V3(0f, 1f, 0f);

    /// <summary>Drops the height: the ground-plane position.</summary>
    public V2 XZ => new V2(X, Z);

    public float SqrLength => X * X + Y * Y + Z * Z;
    public float Length => (float)Math.Sqrt(SqrLength);

    /// <summary>Unit vector, or zero when the length is (nearly) zero. Never NaN.</summary>
    public V3 Normalized
    {
      get
      {
        float len = Length;
        return len > 1e-6f ? new V3(X / len, Y / len, Z / len) : Zero;
      }
    }

    public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static V3 operator -(V3 a) => new V3(-a.X, -a.Y, -a.Z);
    public static V3 operator *(V3 a, float s) => new V3(a.X * s, a.Y * s, a.Z * s);
    public static V3 operator *(float s, V3 a) => new V3(a.X * s, a.Y * s, a.Z * s);
    public static V3 operator /(V3 a, float s) => new V3(a.X / s, a.Y / s, a.Z / s);
    public static bool operator ==(V3 a, V3 b) => a.Equals(b);
    public static bool operator !=(V3 a, V3 b) => !a.Equals(b);

    public static float Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public static V3 Cross(V3 a, V3 b) =>
      new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    public static float Distance(V3 a, V3 b) => (a - b).Length;
    public static float SqrDistance(V3 a, V3 b) => (a - b).SqrLength;

    public static V3 Lerp(V3 a, V3 b, float t)
    {
      if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
      return new V3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
    }

    public bool Equals(V3 other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);
    public override bool Equals(object obj) => obj is V3 v && Equals(v);
    public override int GetHashCode() => unchecked((X.GetHashCode() * 397 ^ Y.GetHashCode()) * 397 ^ Z.GetHashCode());

    public override string ToString() =>
      "(" + X.ToString("0.###", CultureInfo.InvariantCulture) + ", " + Y.ToString("0.###", CultureInfo.InvariantCulture)
      + ", " + Z.ToString("0.###", CultureInfo.InvariantCulture) + ")";
  }
}
