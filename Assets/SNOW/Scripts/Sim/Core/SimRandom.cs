// Snow.Sim core: seeded, saveable randomness. PCG32 (O'Neill, pcg-random.org), integer maths only.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Snow.Sim
{
  /// <summary>Minimal random source the rules depend on (ARCHITECTURE §4).</summary>
  public interface IRandom
  {
    /// <summary>Uniform float in [0, 1).</summary>
    float Next01();
    /// <summary>Uniform int in [minIncl, maxExcl); returns minIncl when the range is empty.</summary>
    int Range(int minIncl, int maxExcl);
  }

  /// <summary>Well-known stream names. Add a const here for a new subsystem; existing streams are unaffected.</summary>
  public static class RngStreams
  {
    public const string World = "world";
    public const string Street = "street";
    public const string Events = "events";
    public const string Combat = "combat";
    public const string Police = "police";
    public const string Story = "story";

    /// <summary>The streams every new game creates up front (so saves always carry them).</summary>
    public static readonly IReadOnlyList<string> Default =
      Array.AsReadOnly(new[] { World, Street, Events, Combat, Police, Story });
  }

  /// <summary>Full saveable state of one PCG32 stream.</summary>
  [Serializable]
  public struct RngState : IEquatable<RngState>
  {
    public ulong State;
    /// <summary>Stream increment; always odd.</summary>
    public ulong Inc;

    public RngState(ulong state, ulong inc) { State = state; Inc = inc; }

    /// <summary>"0123456789abcdef:fedcba9876543210" (hex, so it survives JSON without precision loss).</summary>
    public override string ToString() =>
      State.ToString("x16", CultureInfo.InvariantCulture) + ":" + Inc.ToString("x16", CultureInfo.InvariantCulture);

    public static bool TryParse(string s, out RngState value)
    {
      value = default;
      if (s == null || s.Length != 33 || s[16] != ':') return false;
      if (!ulong.TryParse(s.Substring(0, 16), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong st)) return false;
      if (!ulong.TryParse(s.Substring(17, 16), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong inc)) return false;
      if ((inc & 1UL) == 0) return false;
      value = new RngState(st, inc);
      return true;
    }

    public bool Equals(RngState o) => State == o.State && Inc == o.Inc;
    public override bool Equals(object obj) => obj is RngState r && Equals(r);
    public override int GetHashCode() => (State ^ (Inc * 31UL)).GetHashCode();
  }

  /// <summary>
  /// One PCG32 stream (XSH-RR, 64-bit state, 32-bit output). Pure integer maths, so the
  /// sequence is the same on every platform and runtime. Float helpers convert exact integers.
  /// </summary>
  public sealed class Pcg32 : IRandom
  {
    const ulong Multiplier = 6364136223846793005UL;

    ulong _state;
    ulong _inc;

    /// <summary>Standard PCG32 seeding (pcg32_srandom_r): same (seed, sequence) → same numbers.</summary>
    public Pcg32(ulong seed, ulong sequence)
    {
      _state = 0UL;
      _inc = (sequence << 1) | 1UL;
      NextUInt();
      _state += seed;
      NextUInt();
    }

    public Pcg32(RngState state)
    {
      _state = state.State;
      _inc = state.Inc | 1UL;
    }

    public RngState State
    {
      get => new RngState(_state, _inc);
      set { _state = value.State; _inc = value.Inc | 1UL; }
    }

    /// <summary>Uniform 32-bit value.</summary>
    public uint NextUInt()
    {
      ulong old = _state;
      _state = unchecked(old * Multiplier + _inc);
      uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
      int rot = (int)(old >> 59);
      return (xorShifted >> rot) | (xorShifted << ((-rot) & 31));
    }

    /// <summary>Uniform in [0, bound) with no modulo bias; 0 when bound is 0.</summary>
    public uint NextUInt(uint bound)
    {
      if (bound <= 1u) return 0u;
      uint threshold = unchecked(0u - bound) % bound;
      while (true)
      {
        uint r = NextUInt();
        if (r >= threshold) return r % bound;
      }
    }

    /// <summary>Uniform int in [0, maxExcl); 0 when maxExcl &lt;= 0.</summary>
    public int NextInt(int maxExcl) => maxExcl <= 0 ? 0 : (int)NextUInt((uint)maxExcl);

    /// <inheritdoc/>
    public int Range(int minIncl, int maxExcl)
    {
      if (maxExcl <= minIncl) return minIncl;
      uint span = (uint)((long)maxExcl - minIncl);
      return (int)(minIncl + (long)NextUInt(span));
    }

    /// <summary>Uniform long in [minIncl, maxExcl) for spans up to 2^32 - 1 (money, sim seconds).</summary>
    public long Range(long minIncl, long maxExcl)
    {
      if (maxExcl <= minIncl) return minIncl;
      ulong span = (ulong)(maxExcl - minIncl);
      if (span <= uint.MaxValue) return minIncl + NextUInt((uint)span);
      ulong r = ((ulong)NextUInt() << 32 | NextUInt()) % span; // tiny bias only past 2^32
      return minIncl + (long)r;
    }

    /// <summary>Uniform float in [0, 1): 24 random bits times 2^-24 (exact on every platform).</summary>
    public float Next01() => (NextUInt() >> 8) * (1f / 16777216f);

    /// <summary>Same as <see cref="Next01"/>.</summary>
    public float NextFloat() => Next01();

    /// <summary>Uniform double in [0, 1) from 53 random bits (two draws).</summary>
    public double NextDouble()
    {
      ulong hi = NextUInt() >> 5;  // 27 bits
      ulong lo = NextUInt() >> 6;  // 26 bits
      return (hi * 67108864UL + lo) * (1.0 / 9007199254740992.0);
    }

    /// <summary>Uniform float in [min, max).</summary>
    public float Range(float min, float max) => max <= min ? min : min + (max - min) * Next01();

    /// <summary>True with probability p. Always draws once, so changing p never shifts later rolls.</summary>
    public bool Chance(float p)
    {
      float r = Next01();
      return p > 0f && r < p;
    }

    /// <summary>Picks an index with probability weight[i] / sum. Non-positive weights never win; -1 if none are positive.</summary>
    public int PickWeighted(IReadOnlyList<float> weights)
    {
      float r = Next01();
      if (weights == null) return -1;
      double total = 0;
      for (int i = 0; i < weights.Count; i++) if (weights[i] > 0f) total += weights[i];
      if (total <= 0) return -1;
      double target = r * total, acc = 0;
      int last = -1;
      for (int i = 0; i < weights.Count; i++)
      {
        if (weights[i] <= 0f) continue;
        acc += weights[i];
        last = i;
        if (target < acc) return i;
      }
      return last;
    }

    /// <summary>Fisher-Yates shuffle in place.</summary>
    public void Shuffle<T>(IList<T> list)
    {
      if (list == null) return;
      for (int i = list.Count - 1; i > 0; i--)
      {
        int j = NextInt(i + 1);
        T t = list[i]; list[i] = list[j]; list[j] = t;
      }
    }
  }

  /// <summary>
  /// The game's named random streams, all derived from one master seed. A stream's sequence
  /// depends only on (seed, name), never on which other streams exist or the order they were
  /// created, so adding a stream or drawing more from one never shifts another.
  /// Saved with the game via <see cref="ToJson"/> / <see cref="TryFromJson"/>.
  /// Cosmetic (view) randomness must use its own unsaved generator, not this.
  /// </summary>
  public sealed class SimRandom
  {
    readonly List<string> _names = new List<string>();      // kept sorted (stable save order)
    readonly List<Pcg32> _streams = new List<Pcg32>();

    public ulong Seed { get; }

    public SimRandom(ulong seed)
    {
      Seed = seed;
      foreach (string name in RngStreams.Default) Stream(name);
    }

    public Pcg32 World => Stream(RngStreams.World);
    public Pcg32 Street => Stream(RngStreams.Street);
    public Pcg32 Events => Stream(RngStreams.Events);
    public Pcg32 Combat => Stream(RngStreams.Combat);
    public Pcg32 Police => Stream(RngStreams.Police);
    public Pcg32 Story => Stream(RngStreams.Story);

    /// <summary>Stream names in save order (ordinal sort).</summary>
    public IReadOnlyList<string> Names => _names;

    /// <summary>Gets a named stream, creating it from (Seed, name) on first use.</summary>
    public Pcg32 Stream(string name)
    {
      if (string.IsNullOrEmpty(name)) throw new ArgumentException("stream name required", nameof(name));
      int i = Find(name);
      if (i >= 0) return _streams[i];
      var s = Create(Seed, name);
      i = ~i;
      _names.Insert(i, name);
      _streams.Insert(i, s);
      return s;
    }

    public bool Has(string name) => Find(name) >= 0;

    public RngState GetState(string name) => Stream(name).State;

    /// <summary>Restores one stream (creating it if needed). False if the increment is even (corrupt).</summary>
    public bool SetState(string name, RngState state)
    {
      if ((state.Inc & 1UL) == 0) return false;
      Stream(name).State = state;
      return true;
    }

    /// <summary>The stream a (seed, name) pair starts as. Exposed for tests and tools.</summary>
    public static Pcg32 Create(ulong seed, string name)
    {
      ulong h = Fnv1a64(name);
      return new Pcg32(SplitMix64(seed ^ h), h);
    }

    /// <summary>{"seed":"hex16","streams":{"combat":"state:inc",...}} in sorted name order.</summary>
    public JsonNode ToJson()
    {
      var streams = JsonNode.NewObject();
      for (int i = 0; i < _names.Count; i++) streams.Set(_names[i], _streams[i].State.ToString());
      return JsonNode.NewObject()
        .Set("seed", Seed.ToString("x16", CultureInfo.InvariantCulture))
        .Set("streams", streams);
    }

    /// <summary>Rebuilds from <see cref="ToJson"/> output. Never throws; false plus a reason on bad data.</summary>
    public static bool TryFromJson(JsonNode node, out SimRandom rng, out string error)
    {
      rng = null;
      error = null;
      if (node == null || !node.IsObject) { error = "rng: not an object"; return false; }
      string seedText = node["seed"].AsString();
      if (seedText == null || seedText.Length != 16
          || !ulong.TryParse(seedText, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong seed))
      { error = "rng: bad seed"; return false; }
      JsonNode streams = node["streams"];
      if (!streams.IsObject) { error = "rng: streams missing"; return false; }
      var result = new SimRandom(seed);
      for (int i = 0; i < streams.Count; i++)
      {
        string name = streams.KeyAt(i);
        if (string.IsNullOrEmpty(name) || !RngState.TryParse(streams.ValueAt(i).AsString(), out RngState st))
        { error = "rng: bad stream '" + name + "'"; return false; }
        result.SetState(name, st);
      }
      rng = result;
      return true;
    }

    int Find(string name)
    {
      int lo = 0, hi = _names.Count - 1;
      while (lo <= hi)
      {
        int mid = (lo + hi) >> 1;
        int c = string.CompareOrdinal(_names[mid], name);
        if (c == 0) return mid;
        if (c < 0) lo = mid + 1; else hi = mid - 1;
      }
      return ~lo;
    }

    /// <summary>FNV-1a over the UTF-16 code units: stable across platforms (unlike string.GetHashCode).</summary>
    public static ulong Fnv1a64(string s)
    {
      ulong h = 14695981039346656037UL;
      for (int i = 0; i < s.Length; i++)
      {
        h ^= s[i];
        h = unchecked(h * 1099511628211UL);
      }
      return h;
    }

    /// <summary>SplitMix64 finaliser: spreads similar seeds far apart.</summary>
    public static ulong SplitMix64(ulong x)
    {
      unchecked
      {
        x += 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
      }
    }
  }
}
