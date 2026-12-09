// PROTOTYPE - NOT FOR PRODUCTION
using UnityEngine;

namespace Snow
{
  /// <summary>
  /// Hidden fallback driver for Sfx. SnowGame.Update owns the tick (Sfx.Tick(context), W2-09 review F3); this
  /// only ticks the mixer, loops, music, ambience and limiter in LateUpdate on frames where nobody else did
  /// (before that call is wired, or when SnowGame.Update returns early). Added by Sfx itself.
  /// </summary>
  public sealed class SfxDriver : MonoBehaviour
  {
    internal Sfx owner;
    void LateUpdate() { if (owner != null) owner.Tick(); }
  }
}
