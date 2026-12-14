// PROTOTYPE - NOT FOR PRODUCTION
// M1-19 part 2: closed captions for barks, sirens and important sounds. Whoever plays the sound pushes a
// caption id here (the bridge for Sim events, controllers for their own sounds); the HUD reads the newest
// few each frame and renders them (unity-ui-specialist). Ids are string ids in strings/en.json (cap.* or a
// cop bark id reused as-is). Fixed ring buffer of structs: no per-frame allocation.
using UnityEngine;

namespace Snow
{
  /// <summary>One caption: what was heard, an optional argument, where it came from and when.</summary>
  public struct Caption
  {
    /// <summary>String id of the caption text (cap.siren, cop.stop.a, ...).</summary>
    public string Id;
    /// <summary>Optional sender id for {name} ("vince", "dex", a regular's id: SimEvent.From as-is); the HUD
    /// resolves it with Senders.Name. null = none.</summary>
    public string From;
    /// <summary>Optional numeric argument ({value}); 0 when unused.</summary>
    public int Value;
    /// <summary>World position of the source; only meaningful when <see cref="HasPos"/>.</summary>
    public Vector3 Pos;
    public bool HasPos;
    /// <summary>Time.unscaledTime when pushed.</summary>
    public float Time;
    /// <summary>Danger captions (sirens, shots, cops) render in the alert colour.</summary>
    public bool Danger;
  }

  /// <summary>Ring buffer of the last <see cref="Capacity"/> captions.</summary>
  public sealed class Captions
  {
    public const int Capacity = 16;
    /// <summary>Default seconds a caption stays on screen.</summary>
    public const float HoldSecs = 3f;
    /// <summary>The same id from the same place within this many seconds refreshes the old caption instead of adding one.</summary>
    const float MergeSecs = 1.5f;

    readonly Caption[] _ring = new Caption[Capacity];
    int _head;   // next write slot
    int _count;

    /// <summary>Off = pushes are ignored (settings toggle; M1-15 can persist it).</summary>
    public bool Enabled = true;
    /// <summary>Bumped on every push or refresh, so the HUD can skip rebuilding when nothing changed.</summary>
    public int Version { get; private set; }
    public int Count => _count;

    public void Push(string id, bool danger = false, string from = null, int value = 0) => Add(id, danger, from, value, Vector3.zero, false);

    public void PushAt(string id, Vector3 pos, bool danger = false, string from = null, int value = 0) => Add(id, danger, from, value, pos, true);

    void Add(string id, bool danger, string from, int value, Vector3 pos, bool hasPos)
    {
      if (!Enabled || string.IsNullOrEmpty(id)) return;
      float now = UnityEngine.Time.unscaledTime;
      // merge a repeat of the newest same-id caption (barks every tick, a siren restarting)
      for (int k = 0; k < _count; k++)
      {
        int i = Index(k);
        if (now - _ring[i].Time > MergeSecs) break;
        if (_ring[i].Id != id || _ring[i].From != from) continue;
        _ring[i].Time = now; _ring[i].Pos = pos; _ring[i].HasPos = hasPos; _ring[i].Value = value;
        Version++;
        return;
      }
      _ring[_head] = new Caption { Id = id, From = from, Value = value, Pos = pos, HasPos = hasPos, Time = now, Danger = danger };
      _head = (_head + 1) % Capacity;
      if (_count < Capacity) _count++;
      Version++;
    }

    /// <summary>k-th newest caption (0 = newest), k &lt; Count.</summary>
    public Caption Get(int k) => _ring[Index(k)];

    int Index(int k) => ((_head - 1 - k) % Capacity + Capacity) % Capacity;

    /// <summary>How many of the newest captions are younger than <paramref name="hold"/> seconds (render these).</summary>
    public int ActiveCount(float hold = HoldSecs)
    {
      float now = UnityEngine.Time.unscaledTime;
      int n = 0;
      while (n < _count && now - _ring[Index(n)].Time <= hold) n++;
      return n;
    }

    /// <summary>
    /// Direction of a caption from the listener, in degrees: 0 = ahead, +90 = right, -90 = left, ±180 = behind.
    /// NaN when the caption has no position (draw it without an arrow).
    /// </summary>
    public static float Bearing(in Caption c, Transform listener)
    {
      if (!c.HasPos || listener == null) return float.NaN;
      Vector3 d = c.Pos - listener.position; d.y = 0f;
      if (d.sqrMagnitude < 0.25f) return float.NaN;
      Vector3 f = listener.forward; f.y = 0f;
      if (f.sqrMagnitude < 1e-6f) f = Vector3.forward;
      return Vector3.SignedAngle(f, d, Vector3.up);
    }

    public void Clear() { _head = 0; _count = 0; Version++; }
  }
}
