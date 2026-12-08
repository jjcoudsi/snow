// PROTOTYPE - NOT FOR PRODUCTION
// Master limiter on the AudioListener: OnAudioFilterRead on the listener's GameObject processes the final mix.
// Sfx adds it to the scene's AudioListener at runtime; part of the code mixer that replaces an AudioMixer asset.
using UnityEngine;

namespace Snow
{
  [DisallowMultipleComponent]
  public sealed class SnowLimiter : MonoBehaviour
  {
    readonly PeakLimiter lim = new PeakLimiter();

    void Awake() { lim.Setup(AudioSettings.outputSampleRate); }

    void OnAudioFilterRead(float[] data, int channels) { lim.Process(data, channels); }
  }
}
