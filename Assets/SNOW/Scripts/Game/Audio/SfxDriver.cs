// PROTOTYPE - NOT FOR PRODUCTION
using UnityEngine;

namespace Snow
{
  /// <summary>Hidden per-frame driver for Sfx (mixer, loops, music, ambience, limiter hookup). Added by Sfx itself.</summary>
  public sealed class SfxDriver : MonoBehaviour
  {
    internal Sfx owner;
    void Update() { if (owner != null) owner.Tick(); }
  }
}
