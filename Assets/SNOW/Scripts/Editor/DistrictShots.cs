// QA helper (wave 8): in Play mode, renders the main camera from every district dev spot (4 directions at eye height
// plus one raised view) into Logs/DistrictShots/ so the districts can be reviewed without walking them.
using System.IO;
using UnityEditor;
using UnityEngine;
using Snow.Sim.Dev;

namespace Snow.EditorTools
{
  public static class DistrictShots
  {
    [MenuItem("SNOW/Dev/Capture District Shots", false, 60)]
    static void Capture()
    {
      var cam = Camera.main;
      if (!Application.isPlaying || cam == null) { Debug.LogWarning("SNOW shots: enter Play mode first"); return; }  // loc-ok: log text
      string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "DistrictShots");
      Directory.CreateDirectory(dir);
      var rt = new RenderTexture(960, 540, 24);
      var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
      var oldPos = cam.transform.position; var oldRot = cam.transform.rotation; var oldRt = cam.targetTexture;
      int n = 0;
      foreach (var id in DevCommands.DistrictSpots)
      {
        if (!DevCommands.TryDistrictSpot(id, out float x, out float z)) continue;
        for (int i = 0; i < 5; i++)
        {
          bool high = i == 4;
          cam.transform.position = new Vector3(x, high ? 30f : 1.7f, z) + (high ? new Vector3(0, 0, -25f) : Vector3.zero);
          cam.transform.rotation = high ? Quaternion.Euler(45f, 0, 0) : Quaternion.Euler(3f, i * 90f, 0);
          cam.targetTexture = rt; cam.Render();
          RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = null;
          File.WriteAllBytes(Path.Combine(dir, id + "_" + (high ? "air" : (i * 90).ToString()) + ".png"), tex.EncodeToPNG());
          n++;
        }
      }
      cam.targetTexture = oldRt; cam.transform.SetPositionAndRotation(oldPos, oldRot);
      Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
      Debug.Log("SNOW shots: " + n + " images -> " + dir);  // loc-ok: log text
    }
  }
}
