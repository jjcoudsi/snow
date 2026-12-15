// Snow.Sim UI: turns one key's per-frame state into "a real press happened" for toggles (the phone's Tab).
// Playtest 2026-12-15: the phone opened on Tab and closed itself 0.48 s later from the Tab path, with Tab held.
// The old guard (UiDriver: WasPressedThisFrame && the key was not down last frame) lets through a down/up/down
// flicker that the OS or the Input System produces while the key is held (macOS key repeat starts ~0.5 s in;
// a focus reset/resync of the keyboard does the same): the key reads up for a frame or two, then "pressed" again.
// A press therefore only counts after the key has been seen up for at least MinUpSec. A human double tap has the
// key up for far longer (~80 ms+); a repeat or resync blip is a frame or two (3-17 ms). Plain C#, no allocation.
namespace Snow.Sim.UI
{
  public sealed class PressGate
  {
    /// <summary>The key must have been up this long (seconds, unscaled) before a new press counts.</summary>
    public const float DefaultMinUpSec = 0.06f;

    readonly float _minUp;
    bool _down;
    float _upSince = float.NegativeInfinity;

    public PressGate(float minUpSec = DefaultMinUpSec) { _minUp = minUpSec; }

    /// <summary>How long the key had been up before the last press edge (counted or not). Infinity on the first.</summary>
    public float LastUpGap { get; private set; } = float.PositiveInfinity;
    /// <summary>True when the last <see cref="Step"/> saw a press edge and refused it (a repeat/resync blip).</summary>
    public bool RejectedThisFrame { get; private set; }
    /// <summary>Press edges refused since construction or <see cref="Reset"/>.</summary>
    public int Rejected { get; private set; }

    /// <summary>One frame. <paramref name="pressedThisFrame"/>: the input layer saw the key go down this frame
    /// (catches a tap that went down and up inside one frame); <paramref name="down"/>: the key is down now;
    /// <paramref name="now"/>: unscaled seconds. Returns true once per real press: never twice for one hold.</summary>
    public bool Step(bool pressedThisFrame, bool down, float now)
    {
      RejectedThisFrame = false;
      bool edge = (pressedThisFrame || down) && !_down;
      bool counted = false;
      if (edge)
      {
        LastUpGap = now - _upSince;
        counted = LastUpGap >= _minUp;
        if (!counted) { RejectedThisFrame = true; Rejected++; }
      }
      if (down) _down = true;
      else
      {
        if (_down || edge) _upSince = now;  // went up this frame (or a tap came and went inside it)
        _down = false;
      }
      return counted;
    }

    /// <summary>Forget the key (it reads as up since forever).</summary>
    public void Reset()
    {
      _down = false; _upSince = float.NegativeInfinity; LastUpGap = float.PositiveInfinity;
      RejectedThisFrame = false; Rejected = 0;
    }
  }
}
