// QA helper (wave 8, technical-artist): in Play mode, builds every character prefab in the Mixamo Resources folder
// through RiggedCharacters.BuildPreview (same prefab, controller, renderer setup and characters.json tint set as in
// game), lines them up 10 m apart on a grey ground plane 400 m above the town, under the game's own sun, sky and fog,
// and renders each with the main camera: full body front, three-quarter face close-up, and back.
// Output: Logs/CharacterShots/<id>_<front|face34|back>.png (768x1024), plus contact_sheet.png (two characters per row,
// three views each, half size) and index.txt (sheet order and the tint set each id got). Everything built is destroyed
// afterwards and the camera is put back. The camera's children (the first-person view model) are hidden while it
// renders. Capture in daylight: the shots use whatever time of day and mood the game is in.
using System.Collections.Generic;
using System.IO;
using System.Text;
using Snow.Sim;
using UnityEditor;
using UnityEngine;

namespace Snow.EditorTools
{
  public static class CharacterShots
  {
    const string PrefabDir = "Assets/SNOW/ThirdParty/Mixamo/Resources/Characters";
    static readonly Vector3 Origin = new Vector3(0f, 400f, 0f);
    const float Spacing = 10f, Fov = 30f, FaceDistance = 0.85f, FaceYaw = 40f;
    const int W = 768, H = 1024, SheetCols = 2, Half = 2;
    static readonly string[] Views = { "front", "face34", "back" };

    sealed class Shot { public string Id, Tint; public GameObject Go; public Animator Anim; }

    [MenuItem("SNOW/Dev/Capture Character Shots", false, 61)]
    static void Capture()
    {
      var cam = Camera.main;
      if (!Application.isPlaying || cam == null) { Debug.LogWarning("SNOW character shots: enter Play mode first"); return; }  // loc-ok: log text
      if (!RiggedCharacters.Enabled) { Debug.LogWarning("SNOW character shots: rigged characters are off (no catalog or controller)"); return; }  // loc-ok: log text
      var ids = new List<string>();
      if (Directory.Exists(PrefabDir))
        foreach (var p in Directory.GetFiles(PrefabDir, "*.prefab")) ids.Add(Path.GetFileNameWithoutExtension(p));
      ids.Sort(System.StringComparer.Ordinal);
      if (ids.Count == 0) { Debug.LogWarning("SNOW character shots: no prefabs in " + PrefabDir + " (SNOW > Art > Reimport Mixamo Characters)"); return; }  // loc-ok: log text

      string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "CharacterShots");
      Directory.CreateDirectory(dir);
      var cat = RiggedCharacters.Catalog;
      var root = new GameObject("CharacterShots (temp)").transform;
      root.position = Origin;
      Material groundMat = null;
      var shots = new List<Shot>();
      var index = new StringBuilder();

      // camera state, restored in finally
      var oldPos = cam.transform.position; var oldRot = cam.transform.rotation; var oldRt = cam.targetTexture; float oldFov = cam.fieldOfView;
      var hidden = new List<GameObject>();
      var rt = new RenderTexture(W, H, 24);
      var small = new RenderTexture(W / Half, H / Half, 0);
      var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
      Texture2D sheet = null;
      int n = 0;
      try
      {
        // neutral ground: mid grey, so skin and cloth values can be judged against it
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        Object.Destroy(ground.GetComponent<Collider>());
        ground.name = "ground";
        ground.transform.SetParent(root, false);
        ground.transform.localPosition = new Vector3((ids.Count - 1) * Spacing * 0.5f, 0f, 0f);
        ground.transform.localScale = new Vector3(ids.Count * Spacing / 10f + 2f, 1f, 3f);
        var gr = ground.GetComponent<Renderer>();
        groundMat = new Material(gr.sharedMaterial) { name = "CharacterShots ground" };
        var grey = new Color(0.5f, 0.5f, 0.5f, 1f);
        if (groundMat.HasProperty("_BaseColor")) groundMat.SetColor("_BaseColor", grey);
        if (groundMat.HasProperty("_Color")) groundMat.SetColor("_Color", grey);
        gr.sharedMaterial = groundMat;

        for (int i = 0; i < ids.Count; i++)
        {
          string tintName; bool police;
          TintTarget(cat, ids[i], out tintName, out police);
          var slot = new GameObject(ids[i]).transform;
          slot.SetParent(root, false);
          slot.localPosition = new Vector3(i * Spacing, 0f, 0f);
          var go = RiggedCharacters.BuildPreview(ids[i], tintName, police, slot);
          if (go == null) { Debug.LogWarning("SNOW character shots: " + ids[i] + " skipped (missing or not Humanoid)"); continue; }  // loc-ok: log text
          var anim = go.GetComponentInChildren<Animator>(true);
          // pose: the controller's default state (idle), evaluated now so the render doesn't catch the bind pose
          anim.Update(0f); anim.Update(0.3f); anim.Update(0.3f);
          var tint = cat.TintFor(tintName, police);
          shots.Add(new Shot { Id = ids[i], Go = go, Anim = anim, Tint = tint == null ? "stock" : (string.IsNullOrEmpty(tintName) ? (police ? "cop" : "civilian") : tintName) });
        }

        foreach (Transform t in cam.transform)
          if (t.gameObject.activeSelf) { hidden.Add(t.gameObject); t.gameObject.SetActive(false); }
        cam.fieldOfView = Fov;
        int rows = (shots.Count + SheetCols - 1) / SheetCols;
        int tw = W / Half, th = H / Half;
        if (rows > 0) sheet = new Texture2D(tw * Views.Length * SheetCols, th * rows, TextureFormat.RGB24, false);

        for (int s = 0; s < shots.Count; s++)
        {
          var sh = shots[s];
          var tr = sh.Go.transform;
          Vector3 feet = tr.position, fwd = tr.forward, up = Vector3.up;
          var headT = sh.Anim.GetBoneTransform(HumanBodyBones.Head);
          Vector3 head = headT != null ? headT.position : feet + up * 1.6f;
          float height = Mathf.Max(0.5f, head.y - feet.y + 0.18f);
          Vector3 mid = feet + up * (height * 0.5f);
          float dist = height * 0.5f * 1.15f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
          Vector3 faceAt = head + up * 0.05f;
          Vector3 faceDir = Quaternion.AngleAxis(FaceYaw, up) * fwd;
          int row = s / SheetCols, col = (s % SheetCols) * Views.Length;
          index.AppendLine("row " + (row + 1) + (s % SheetCols == 0 ? " left" : " right") + ": " + sh.Id + " (tint " + sh.Tint + ")");
          for (int v = 0; v < Views.Length; v++)
          {
            Vector3 pos, at;
            if (v == 0) { pos = mid + fwd * dist; at = mid; }
            else if (v == 1) { pos = faceAt + faceDir * FaceDistance + up * 0.03f; at = faceAt; }
            else { pos = mid - fwd * dist; at = mid; }
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(at - pos, up));
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, sh.Id + "_" + Views[v] + ".png"), tex.EncodeToPNG());
            n++;
            if (sheet != null)
            {
              Graphics.Blit(rt, small);
              RenderTexture.active = small;
              sheet.ReadPixels(new Rect(0, 0, tw, th), (col + v) * tw, sheet.height - (row + 1) * th);
              RenderTexture.active = null;
            }
          }
        }
        if (sheet != null)
        {
          sheet.Apply();
          File.WriteAllBytes(Path.Combine(dir, "contact_sheet.png"), sheet.EncodeToPNG());
          index.Insert(0, "contact_sheet.png: " + SheetCols + " characters per row, views " + string.Join(" / ", Views) + " each\n");
          File.WriteAllText(Path.Combine(dir, "index.txt"), index.ToString());
        }
      }
      finally
      {
        cam.targetTexture = oldRt; cam.ResetAspect(); cam.fieldOfView = oldFov;
        cam.transform.SetPositionAndRotation(oldPos, oldRot);
        foreach (var g in hidden) if (g != null) g.SetActive(true);
        RenderTexture.active = null;
        Object.Destroy(root.gameObject);
        if (groundMat != null) Object.Destroy(groundMat);
        Object.DestroyImmediate(rt); Object.DestroyImmediate(small); Object.DestroyImmediate(tex);
        if (sheet != null) Object.DestroyImmediate(sheet);
      }
      Debug.Log("SNOW character shots: " + n + " images of " + shots.Count + " characters -> " + dir);  // loc-ok: log text
    }

    /// <summary>The tint lookup the game would use for this model id: a cast member's own name, a cop (police), the
    /// player's set, or a plain civilian.</summary>
    static void TintTarget(CharacterCatalog cat, string id, out string name, out bool police)
    {
      name = ""; police = cat.Cops.Contains(id);
      foreach (var kv in cat.Cast) if (kv.Value == id) { name = kv.Key; return; }
      if (police) { name = "cop"; return; }
      if (id == cat.Player) name = "player";
    }
  }
}
