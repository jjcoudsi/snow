// PROTOTYPE - NOT FOR PRODUCTION
// Rigged characters, art direction C (docs/studio/wave4/ART_DIRECTIONS.md):
//  * CharacterImport: import settings for Mixamo FBX files. Bodies in Assets/SNOW/Resources/Characters/ and clips in
//    Assets/SNOW/Art/CharacterAnims/ import as Humanoid (avatar from the file itself). Clips loop by slot (Sim RigClips).
//  * Menu SNOW/Build Character Animator: builds Assets/SNOW/Resources/Characters/CharacterAnimator.controller from
//    the clips in Assets/SNOW/Art/CharacterAnims/, matched to slots by file name (Sim RigClips.TryClassify):
//      idle*, walk*, run*, talk*, hands_up*, hit*, die* / death*, aim*      e.g. "walk.fbx", "Death_Backward.fbx"
//    Parameters (Sim RigParams): Locomotion float (blend tree idle 0 / walk 1 / run 2), Talk, HandsUp, Aim, Dead bools,
//    Hit trigger. Re-run it after adding clips; it overwrites the controller. Only Idle is required.
// Mixamo tips: download clips "Without Skin", FBX for Unity, and tick "In Place" for walk/run (we move characters
// ourselves; root motion is off).
// Mixamo download (docs/studio/wave4/MIXAMO_DOWNLOADS.md), git-ignored because the repo is public:
//    Assets/SNOW/ThirdParty/Mixamo/Characters/<Name>/<Name>.fbx    bodies, imported Humanoid
//    Assets/SNOW/ThirdParty/Mixamo/Anims/<Category>/<Clip>.fbx     clips, imported Humanoid (Hit_*, Death_*, Pistol_Shoot,
//                                                                  Pistol_Reload play once)
//  When that folder exists the menu writes everything into Assets/SNOW/ThirdParty/Mixamo/Resources/Characters/ (also
//  ignored, so the public repo never references Mixamo files): CharacterAnimator.controller, FirstPersonAnimator.controller
//  (from Pistol_Idle / Pistol_Aim / Pistol_Shoot / Pistol_Reload, Sim FpClips) and one prefab per characters.json
//  "sources" entry (model id -> Mixamo name, e.g. "player": "Ty"), which RiggedCharacters loads as Resources/Characters/<id>.
using System.Collections.Generic;
using System.IO;
using Snow.Sim;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Snow.EditorTools
{
  public class CharacterImport : AssetPostprocessor
  {
    public const string Bodies = "Assets/SNOW/Resources/Characters/";
    public const string Clips = "Assets/SNOW/Art/CharacterAnims/";
    public const string Mixamo = "Assets/SNOW/ThirdParty/Mixamo/";
    public const string MixamoBodies = Mixamo + "Characters/", MixamoClips = Mixamo + "Anims/";
    public const string MixamoOut = Mixamo + "Resources/Characters/";

    static bool Under(string path, string dir) { return path.Replace('\\', '/').StartsWith(dir, System.StringComparison.Ordinal); }

    void OnPreprocessModel()
    {
      bool body = Under(assetPath, Bodies) || Under(assetPath, MixamoBodies), clip = Under(assetPath, Clips) || Under(assetPath, MixamoClips);
      if (!body && !clip) return;
      var mi = (ModelImporter)assetImporter;
      mi.animationType = ModelImporterAnimationType.Human;
      mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
      mi.importAnimation = clip;
      mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
      mi.addCollider = false; mi.isReadable = false;     // skinned meshes need no CPU copy
      if (!body) return;
      mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;   // MixamoLookImport rewrites them as URP Lit
      // Cost (docs/studio/wave5/npc-budget.md, wave7/CHARACTER_LOOK_PERF.md): Mixamo bodies are 35-59k tris.
      // Unity 6 Mesh LOD (ART_BIBLE_C 3.3): LOD levels in the index buffer, picked by screen size per renderer. Cuts
      // raster and shadow tris at range; skinning still deforms LOD0 vertices, so GPU skinning is the CPU lever.
      mi.generateMeshLods = true;
      mi.maximumMeshLod = -1;   // every level the generator makes (about half the tris per level)
      mi.skinWeights = ModelImporterSkinWeights.Standard;   // 4 bones per vertex (the FBX has up to 8)
      mi.optimizeMeshPolygons = true; mi.optimizeMeshVertices = true;
      mi.meshCompression = ModelImporterMeshCompression.Off;   // disk-only saving; it quantises skinned verts
      // optimizeGameObjects stays off: FirstPersonArms scales leg bones and reads hand/head via GetBoneTransform.
    }

    void OnPreprocessAnimation()
    {
      if (!Under(assetPath, Clips) && !Under(assetPath, MixamoClips)) return;
      var mi = (ModelImporter)assetImporter;
      bool loop = Loops(Path.GetFileNameWithoutExtension(assetPath));
      var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
      for (int i = 0; i < clips.Length; i++)
      {
        clips[i].loopTime = loop;
        clips[i].lockRootRotation = true; clips[i].keepOriginalOrientation = true;
        clips[i].lockRootHeightY = true; clips[i].keepOriginalPositionY = true;
        clips[i].lockRootPositionXZ = true; clips[i].keepOriginalPositionXZ = true;
      }
      mi.clipAnimations = clips;
    }

    /// <summary>First-person slots first (Pistol_Shoot / Pistol_Reload once), then crowd slots (Hit / Die once); other
    /// clips loop, except Mixamo one-shots named in MIXAMO_DOWNLOADS.md (wave, point, nod, hand over, get up, punch...).</summary>
    public static bool Loops(string name)
    {
      FpClip fp; RigClip slot;
      if (FpClips.TryClassify(name, out fp)) return FpClips.Loops(fp);
      if (RigClips.TryClassify(name, out slot)) return RigClips.Loops(slot);
      string n = (name ?? "").ToLowerInvariant();
      foreach (var w in OneShots) if (n.StartsWith(w, System.StringComparison.Ordinal)) return false;
      return true;
    }

    static readonly string[] OneShots = { "wave", "point", "nod_", "shake_", "handover", "happy_react", "getup", "knockdown", "punch_", "sit_down", "sit_up", "pistol_draw", "pistol_holster", "turn_" };
  }

  public static class CharacterAnimatorBuilder
  {

    /// <summary>Output folder: the git-ignored Mixamo Resources folder when the Mixamo download is present, else
    /// Assets/SNOW/Resources/Characters/ (files you made yourself, safe to commit).</summary>
    static string OutDir => AssetDatabase.IsValidFolder(CharacterImport.Mixamo.TrimEnd('/')) ? CharacterImport.MixamoOut : CharacterImport.Bodies;

    /// <summary>Reimports every Mixamo body: its extracted textures first (normal maps, sizes), then the FBX (materials
    /// look those textures up, Mesh LOD), then rebuilds the animator and prefabs. Use after changing the import rules.</summary>
    [MenuItem("SNOW/Art/Reimport Mixamo Characters")]
    public static void ReimportCharacters()
    {
      string root = CharacterImport.MixamoBodies.TrimEnd('/');
      if (!AssetDatabase.IsValidFolder(root)) { Debug.LogWarning("SNOW: no " + root); return; }  // loc-ok: log text
      try
      {
        AssetDatabase.StartAssetEditing();
        foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { root }))
          AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(g), ImportAssetOptions.ForceUpdate);
      }
      finally { AssetDatabase.StopAssetEditing(); }
      try
      {
        AssetDatabase.StartAssetEditing();
        foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { root }))
          AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(g), ImportAssetOptions.ForceUpdate);
      }
      finally { AssetDatabase.StopAssetEditing(); }
      Build();
    }

    [MenuItem("SNOW/Build Character Animator")]
    public static void Build()
    {
      string outDir = OutDir;
      var dirs = new[] { CharacterImport.Clips, CharacterImport.MixamoClips };
      var sb = new System.Text.StringBuilder("SNOW characters -> " + outDir + "\n");
      Object select = null;

      // crowd / cops / cast
      var clips = FindClips(dirs, RigClips.Count, n => { RigClip k; return RigClips.TryClassify(n, out k) ? (int)k : -1; }, i => RigClips.Loops((RigClip)i));
      if (clips[(int)RigClip.Idle] != null)
      {
        var c = BuildController(clips, outDir + "CharacterAnimator.controller");
        sb.Append("CharacterAnimator:\n");
        for (int i = 0; i < RigClips.Count; i++) sb.Append("  ").Append(((RigClip)i).ToString()).Append(": ").Append(clips[i] != null ? AssetDatabase.GetAssetPath(clips[i]) : "(missing, uses idle)").Append('\n');
        select = c;
      }
      else sb.Append("CharacterAnimator: skipped, no idle clip (name files by slot: idle, walk, run, talk, hands_up, hit, die, aim)\n");

      // first-person arms
      var fp = FindClips(dirs, FpClips.Count, n => { FpClip k; return FpClips.TryClassify(n, out k) ? (int)k : -1; }, i => FpClips.Loops((FpClip)i));
      if (fp[(int)FpClip.Idle] != null || fp[(int)FpClip.Aim] != null)
      {
        var c = BuildFirstPersonController(fp, outDir + "FirstPersonAnimator.controller");
        sb.Append("FirstPersonAnimator:\n");
        for (int i = 0; i < FpClips.Count; i++) sb.Append("  ").Append(((FpClip)i).ToString()).Append(": ").Append(fp[i] != null ? AssetDatabase.GetAssetPath(fp[i]) : "(missing)").Append('\n');
        if (select == null) select = c;
      }
      else sb.Append("FirstPersonAnimator: skipped, no Pistol_Idle / Pistol_Aim clip\n");

      BuildPrefabs(outDir, sb);
      if (outDir != CharacterImport.Bodies && AssetDatabase.LoadAssetAtPath<Object>(CharacterImport.Bodies + "CharacterAnimator.controller") != null)
        sb.Append("WARNING: " + CharacterImport.Bodies + "CharacterAnimator.controller also exists; Resources.Load may pick either. Delete one.\n");
      Debug.Log(sb.ToString(), select);
      if (select != null) Selection.activeObject = select;
      else EditorUtility.DisplayDialog("SNOW", "No clips found in " + CharacterImport.Clips + " or " + CharacterImport.MixamoClips + ".", "OK");
    }

    /// <summary>Mixamo bodies embed their skin and clothing textures in the FBX; Unity leaves them inside and the imported
    /// materials come out plain white. Pull them out once into &lt;Name&gt;/Textures/ and reimport, so the material
    /// import finds them (diffuse, normal). A body that already has a Textures folder is skipped.</summary>
    static void ExtractBodyTextures(System.Text.StringBuilder sb)
    {
      string root = CharacterImport.MixamoBodies.TrimEnd('/');
      foreach (var dir in Directory.GetDirectories(root))
      {
        string texDir = dir.Replace('\\', '/') + "/Textures";
        if (Directory.Exists(texDir)) continue;
        foreach (var fbx in Directory.GetFiles(dir, "*.fbx"))
        {
          string path = fbx.Replace('\\', '/');
          var mi = AssetImporter.GetAtPath(path) as ModelImporter;
          if (mi == null) continue;
          Directory.CreateDirectory(texDir);
          AssetDatabase.Refresh();
          if (mi.ExtractTextures(texDir))
          {
            AssetDatabase.Refresh();
            mi.SaveAndReimport();
            sb.Append("  textures ").Append(Path.GetFileName(dir)).Append(" -> ").Append(texDir).Append('\n');
          }
          else sb.Append("  textures ").Append(Path.GetFileName(dir)).Append(": none embedded\n");
        }
      }
    }

    /// <summary>One prefab per characters.json "sources" entry: Resources/Characters/&lt;id&gt;.prefab (a model prefab of the
    /// Mixamo body, so it holds no mesh or animation data itself) inside outDir.</summary>
    static void BuildPrefabs(string outDir, System.Text.StringBuilder sb)
    {
      const string json = "Assets/SNOW/Resources/Data/characters.json";
      var cat = CharacterCatalog.Parse(File.Exists(json) ? File.ReadAllText(json) : null);
      if (cat.Sources.Count == 0 || !AssetDatabase.IsValidFolder(CharacterImport.MixamoBodies.TrimEnd('/'))) return;
      ExtractBodyTextures(sb);
      Directory.CreateDirectory(outDir);
      foreach (var kv in cat.Sources)
      {
        var model = FindBody(kv.Value);
        if (model == null) { sb.Append("  body ").Append(kv.Key).Append(": no ").Append(CharacterImport.MixamoBodies).Append(kv.Value).Append("/*.fbx\n"); continue; }
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        string path = outDir + kv.Key + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(inst, path);
        Object.DestroyImmediate(inst);
        sb.Append("  body ").Append(kv.Key).Append(" <- ").Append(AssetDatabase.GetAssetPath(model)).Append('\n');
      }
      AssetDatabase.SaveAssets();
    }

    static GameObject FindBody(string name)
    {
      string dir = CharacterImport.MixamoBodies + name;
      var exact = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "/" + name + ".fbx");
      if (exact != null) return exact;
      if (!AssetDatabase.IsValidFolder(dir)) return null;
      foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { dir }))
      {
        var g = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
        if (g != null) return g;
      }
      return null;
    }

    /// <summary>Crowd clips from one folder (kept for older callers).</summary>
    public static AnimationClip[] FindClips(string dir)
    {
      return FindClips(new[] { dir }, RigClips.Count, n => { RigClip k; return RigClips.TryClassify(n, out k) ? (int)k : -1; }, i => RigClips.Loops((RigClip)i));
    }

    /// <summary>One clip per slot (first file by path wins), from every model and .anim under the dirs that exist.
    /// slotOf: file name to slot (-1 = not this controller's).</summary>
    public static AnimationClip[] FindClips(string[] dirs, int count, System.Func<string, int> slotOf, System.Func<int, bool> loops)
    {
      var found = new AnimationClip[count];
      var paths = new List<string>();
      foreach (var dir in dirs)
      {
        if (!AssetDatabase.IsValidFolder(dir.TrimEnd('/'))) continue;
        var here = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip t:Model", new[] { dir.TrimEnd('/') })) here.Add(AssetDatabase.GUIDToAssetPath(guid));
        here.Sort(System.StringComparer.Ordinal);
        paths.AddRange(here);
      }
      foreach (var path in paths)
      {
        int slot = slotOf(Path.GetFileNameWithoutExtension(path));
        if (slot < 0 || found[slot] != null) continue;
        foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
        {
          var clip = a as AnimationClip;
          if (clip == null || clip.name.StartsWith("__preview__", System.StringComparison.Ordinal)) continue;
          if (path.EndsWith(".anim", System.StringComparison.OrdinalIgnoreCase)) SetLoop(clip, loops(slot));
          found[slot] = clip; break;
        }
      }
      return found;
    }

    /// <summary>First-person arms: Idle (default) and Aim held by the Aim bool, Reload held by the Reload bool, Shoot a
    /// one-shot on the Shoot trigger (from idle or aim) that returns to idle / aim. Missing clips fall back to the
    /// other of Idle / Aim; a missing Shoot or Reload state is simply left out.</summary>
    public static AnimatorController BuildFirstPersonController(AnimationClip[] clips, string path)
    {
      Directory.CreateDirectory(Path.GetDirectoryName(path));
      if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);
      var c = AnimatorController.CreateAnimatorControllerAtPath(path);
      c.AddParameter(FpClips.Aim, AnimatorControllerParameterType.Bool);
      c.AddParameter(FpClips.Reload, AnimatorControllerParameterType.Bool);
      c.AddParameter(FpClips.Shoot, AnimatorControllerParameterType.Trigger);
      var sm = c.layers[0].stateMachine;
      var idleClip = clips[(int)FpClip.Idle] != null ? clips[(int)FpClip.Idle] : clips[(int)FpClip.Aim];
      var aimClip = clips[(int)FpClip.Aim] != null ? clips[(int)FpClip.Aim] : idleClip;
      var idle = sm.AddState("Idle"); idle.motion = idleClip; sm.defaultState = idle;
      var aim = sm.AddState("Aim"); aim.motion = aimClip;
      var up = idle.AddTransition(aim); up.AddCondition(AnimatorConditionMode.If, 0, FpClips.Aim); Quick(up, 0.15f);
      var down = aim.AddTransition(idle); down.AddCondition(AnimatorConditionMode.IfNot, 0, FpClips.Aim); Quick(down, 0.2f);
      if (clips[(int)FpClip.Reload] != null)
      {
        var rel = sm.AddState("Reload"); rel.motion = clips[(int)FpClip.Reload];
        var toRel = sm.AddAnyStateTransition(rel); toRel.AddCondition(AnimatorConditionMode.If, 0, FpClips.Reload); Quick(toRel, 0.15f); toRel.canTransitionToSelf = false;
        var back = rel.AddTransition(idle); back.AddCondition(AnimatorConditionMode.IfNot, 0, FpClips.Reload); Quick(back, 0.2f);
      }
      if (clips[(int)FpClip.Shoot] != null)
      {
        var shoot = sm.AddState("Shoot"); shoot.motion = clips[(int)FpClip.Shoot];
        foreach (var from in new[] { idle, aim })
        {
          var t = from.AddTransition(shoot); t.AddCondition(AnimatorConditionMode.If, 0, FpClips.Shoot); Quick(t, 0.03f);
        }
        var again = shoot.AddTransition(shoot); again.AddCondition(AnimatorConditionMode.If, 0, FpClips.Shoot); Quick(again, 0.03f);
        var toAim = shoot.AddTransition(aim); toAim.AddCondition(AnimatorConditionMode.If, 0, FpClips.Aim);
        toAim.hasExitTime = true; toAim.exitTime = 0.8f; toAim.duration = 0.1f; toAim.hasFixedDuration = true;
        var toIdle = shoot.AddTransition(idle); toIdle.AddCondition(AnimatorConditionMode.IfNot, 0, FpClips.Aim);
        toIdle.hasExitTime = true; toIdle.exitTime = 0.8f; toIdle.duration = 0.15f; toIdle.hasFixedDuration = true;
      }
      EditorUtility.SetDirty(c);
      AssetDatabase.SaveAssets();
      return c;
    }

    static void SetLoop(AnimationClip clip, bool loop)
    {
      var s = AnimationUtility.GetAnimationClipSettings(clip);
      if (s.loopTime == loop) return;
      s.loopTime = loop; AnimationUtility.SetAnimationClipSettings(clip, s); EditorUtility.SetDirty(clip);
    }

    public static AnimatorController BuildController(AnimationClip[] clips, string path)
    {
      Directory.CreateDirectory(Path.GetDirectoryName(path));
      if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);
      var c = AnimatorController.CreateAnimatorControllerAtPath(path);
      c.AddParameter(RigParams.Locomotion, AnimatorControllerParameterType.Float);
      c.AddParameter(RigParams.Talk, AnimatorControllerParameterType.Bool);
      c.AddParameter(RigParams.HandsUp, AnimatorControllerParameterType.Bool);
      c.AddParameter(RigParams.Aim, AnimatorControllerParameterType.Bool);
      c.AddParameter(RigParams.Dead, AnimatorControllerParameterType.Bool);
      c.AddParameter(RigParams.Hit, AnimatorControllerParameterType.Trigger);

      var sm = c.layers[0].stateMachine;
      AnimationClip idle = clips[(int)RigClip.Idle];
      AnimationClip Or(RigClip k, AnimationClip fallback) { return clips[(int)k] != null ? clips[(int)k] : fallback; }

      // Locomotion: 1D blend tree on Locomotion (idle 0, walk 1, run 2)
      BlendTree tree;
      var loco = c.CreateBlendTreeInController("Locomotion", out tree, 0);
      tree.blendType = BlendTreeType.Simple1D;
      tree.blendParameter = RigParams.Locomotion;
      tree.useAutomaticThresholds = false;
      var walk = Or(RigClip.Walk, idle);
      tree.AddChild(idle, RigParams.IdleAt);
      tree.AddChild(walk, RigParams.WalkAt);
      tree.AddChild(Or(RigClip.Run, walk), RigParams.RunAt);
      sm.defaultState = loco;

      // held poses: any state -> pose while its bool is on, back to locomotion when off. The Runtime driver (Sim
      // RigPose) keeps at most one of Dead / HandsUp / Aim / Talk on, in that priority.
      Held(sm, loco, RigClips.StateName(RigClip.Talk), Or(RigClip.Talk, idle), RigParams.Talk);
      Held(sm, loco, RigClips.StateName(RigClip.Aim), Or(RigClip.Aim, idle), RigParams.Aim);
      Held(sm, loco, RigClips.StateName(RigClip.HandsUp), Or(RigClip.HandsUp, idle), RigParams.HandsUp);

      // dead: from anywhere, stays until Dead goes off (pooled bodies are reused)
      var dead = sm.AddState(RigClips.StateName(RigClip.Die));
      dead.motion = Or(RigClip.Die, idle);
      var toDead = sm.AddAnyStateTransition(dead);
      toDead.AddCondition(AnimatorConditionMode.If, 0, RigParams.Dead);
      Quick(toDead, 0.15f); toDead.canTransitionToSelf = false;
      var revive = dead.AddTransition(loco);
      revive.AddCondition(AnimatorConditionMode.IfNot, 0, RigParams.Dead);
      Quick(revive, 0.1f);

      // hit: one-shot reaction from anywhere (not while dead), then back to locomotion
      if (clips[(int)RigClip.Hit] != null)
      {
        var hit = sm.AddState(RigClips.StateName(RigClip.Hit));
        hit.motion = clips[(int)RigClip.Hit];
        var toHit = sm.AddAnyStateTransition(hit);
        toHit.AddCondition(AnimatorConditionMode.If, 0, RigParams.Hit);
        toHit.AddCondition(AnimatorConditionMode.IfNot, 0, RigParams.Dead);
        Quick(toHit, 0.05f); toHit.canTransitionToSelf = true;
        var back = hit.AddTransition(loco);
        back.hasExitTime = true; back.exitTime = 0.85f; back.duration = 0.15f; back.hasFixedDuration = true;
      }

      EditorUtility.SetDirty(c);
      AssetDatabase.SaveAssets();
      return c;
    }

    static void Held(AnimatorStateMachine sm, AnimatorState loco, string name, AnimationClip clip, string param)
    {
      var s = sm.AddState(name);
      s.motion = clip;
      var on = sm.AddAnyStateTransition(s);
      on.AddCondition(AnimatorConditionMode.If, 0, param);
      on.AddCondition(AnimatorConditionMode.IfNot, 0, RigParams.Dead);
      Quick(on, 0.2f); on.canTransitionToSelf = false;
      var off = s.AddTransition(loco);
      off.AddCondition(AnimatorConditionMode.IfNot, 0, param);
      Quick(off, 0.2f);
    }

    static void Quick(AnimatorStateTransition t, float seconds)
    {
      t.hasExitTime = false; t.duration = seconds; t.hasFixedDuration = true;
    }
  }
}
