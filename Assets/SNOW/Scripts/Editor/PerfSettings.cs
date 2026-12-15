using UnityEditor;
using UnityEngine;

namespace Snow.EditorTools
{
  /// <summary>Project perf settings the studio agreed on (wave 7): GPU skinning for the Mixamo crowd.</summary>
  public static class PerfSettings
  {
    [MenuItem("SNOW/Perf/Enable GPU Skinning")]
    public static void EnableGpuSkinning()
    {
      PlayerSettings.meshDeformation = MeshDeformation.GPUBatched;
      AssetDatabase.SaveAssets();
      Debug.Log("SNOW perf: mesh deformation = " + PlayerSettings.meshDeformation);  // loc-ok: log text
    }
  }
}
