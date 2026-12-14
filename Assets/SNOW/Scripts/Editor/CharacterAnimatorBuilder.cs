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

    static bool Under(string path, string dir) { return path.Replace('\\', '/').StartsWith(dir, System.StringComparison.Ordinal); }

    void OnPreprocessModel()
    {
      bool body = Under(assetPath, Bodies), clip = Under(assetPath, Clips);
      if (!body && !clip) return;
      var mi = (ModelImporter)assetImporter;
      mi.animationType = ModelImporterAnimationType.Human;
      mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
      mi.importAnimation = clip;
      mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
      mi.addCollider = false; mi.isReadable = false;     // skinned meshes need no CPU copy
      if (body) mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
    }

    void OnPreprocessAnimation()
    {
      if (!Under(assetPath, Clips)) return;
      var mi = (ModelImporter)assetImporter;
      RigClip slot;
      bool loop = !RigClips.TryClassify(Path.GetFileNameWithoutExtension(assetPath), out slot) || RigClips.Loops(slot);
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
  }

  public static class CharacterAnimatorBuilder
  {
    const string ControllerPath = CharacterImport.Bodies + "CharacterAnimator.controller";

    [MenuItem("SNOW/Build Character Animator")]
    public static void Build()
    {
      var clips = FindClips(CharacterImport.Clips);
      if (clips[(int)RigClip.Idle] == null)
      {
        EditorUtility.DisplayDialog("SNOW", "No idle clip found in " + CharacterImport.Clips + "\nName clip files by slot: idle, walk, run, talk, hands_up, hit, die, aim (e.g. walk.fbx).", "OK");
        return;
      }
      var c = BuildController(clips, ControllerPath);
      var sb = new System.Text.StringBuilder("Character animator built: " + ControllerPath + "\n");
      for (int i = 0; i < RigClips.Count; i++) sb.Append("  ").Append(((RigClip)i).ToString()).Append(": ").Append(clips[i] != null ? clips[i].name : "(missing, uses idle)").Append('\n');
      Debug.Log(sb.ToString(), c);
      Selection.activeObject = c;
    }

    /// <summary>One clip per slot (first file by name wins), from every model and .anim under dir.</summary>
    public static AnimationClip[] FindClips(string dir)
    {
      var found = new AnimationClip[RigClips.Count];
      if (!AssetDatabase.IsValidFolder(dir.TrimEnd('/'))) { Debug.LogWarning("SNOW: clip folder missing: " + dir); return found; }
      var paths = new List<string>();
      foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip t:Model", new[] { dir.TrimEnd('/') })) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
      paths.Sort(System.StringComparer.Ordinal);
      foreach (var path in paths)
      {
        RigClip slot;
        if (!RigClips.TryClassify(Path.GetFileNameWithoutExtension(path), out slot)) { Debug.LogWarning("SNOW: clip file name has no slot word, skipped: " + path); continue; }
        if (found[(int)slot] != null) continue;
        foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
        {
          var clip = a as AnimationClip;
          if (clip == null || clip.name.StartsWith("__preview__", System.StringComparison.Ordinal)) continue;
          if (path.EndsWith(".anim", System.StringComparison.OrdinalIgnoreCase)) SetLoop(clip, RigClips.Loops(slot));
          found[(int)slot] = clip; break;
        }
      }
      return found;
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
