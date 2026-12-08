// PROTOTYPE - NOT FOR PRODUCTION
// First-open setup for the SNOW project, so cloning the repo and pressing Play is enough:
// 1. if no render pipeline is set and URP is installed, creates a URP asset and assigns it;
// 2. creates Assets/Scenes/SNOW.unity with the SnowGame object and adds it to the build;
// 3. keeps a URP Lit and Unlit material in Resources so builds include those shaders.
// Menu: SNOW > Open Play Scene, SNOW > Run Setup Again.
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Snow.EditorTools
{
  [InitializeOnLoad]
  public static class SnowSetup
  {
    const string SCENE = "Assets/Scenes/SNOW.unity";
    const string SETTINGS = "Assets/SNOW/Settings";
    const string RESOURCES = "Assets/SNOW/Resources";

    static SnowSetup()
    {
      // SNOW builds its world at runtime, so a script reload mid-Play leaves it half-empty and spams errors.
      // Switch Unity's default "Recompile And Continue Playing" (0) to "Stop Playing And Recompile" (2).
      if (Application.isBatchMode) return; // CI builds: don't create assets or open scenes
      // Only once per machine, so a later deliberate choice in Preferences sticks.
      if (!EditorPrefs.GetBool("snow.compilePrefSet", false))
      {
        EditorPrefs.SetBool("snow.compilePrefSet", true);
        if (EditorPrefs.GetInt("ScriptCompilationDuringPlay", 0) == 0) EditorPrefs.SetInt("ScriptCompilationDuringPlay", 2);
      }
      EditorApplication.delayCall += () => { if (!SessionState.GetBool("snow.setup", false)) { SessionState.SetBool("snow.setup", true); Run(false); } };
    }

    [MenuItem("SNOW/Run Setup Again")]
    static void RunAgain() { Run(true); }

    [MenuItem("SNOW/Open Play Scene")]
    static void OpenScene()
    {
      if (!File.Exists(SCENE)) Run(true);
      if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(SCENE);
    }

    static void Run(bool force)
    {
      if (EditorApplication.isPlayingOrWillChangePlaymode) return;
      try { SetupPipeline(); } catch (Exception e) { Debug.LogWarning("SNOW: could not set up URP automatically (" + e.Message + "). The game still runs with the built-in renderer; you can assign a URP asset in Project Settings > Graphics."); }
      try { SetupMaterials(); } catch (Exception e) { Debug.LogWarning("SNOW: could not create the shader-keeper materials: " + e.Message); }
      try { SetupScene(force); } catch (Exception e) { Debug.LogWarning("SNOW: could not create the play scene: " + e.Message); }
    }

    static void EnsureFolder(string path)
    {
      if (AssetDatabase.IsValidFolder(path)) return;
      string parent = Path.GetDirectoryName(path).Replace('\\', '/'), leaf = Path.GetFileName(path);
      EnsureFolder(parent);
      AssetDatabase.CreateFolder(parent, leaf);
    }

    static void SetupPipeline()
    {
      if (GraphicsSettings.defaultRenderPipeline != null) return;
      Type assetType = Type.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset, Unity.RenderPipelines.Universal.Runtime");
      Type dataType = Type.GetType("UnityEngine.Rendering.Universal.UniversalRendererData, Unity.RenderPipelines.Universal.Runtime");
      if (assetType == null || dataType == null) { Debug.Log("SNOW: URP is not installed; using the built-in renderer."); return; }
      EnsureFolder(SETTINGS);
      string dataPath = SETTINGS + "/SnowURP_Renderer.asset", assetPath = SETTINGS + "/SnowURP.asset";
      var data = AssetDatabase.LoadAssetAtPath(dataPath, dataType) as ScriptableObject;
      if (data == null) { data = ScriptableObject.CreateInstance(dataType); AssetDatabase.CreateAsset(data, dataPath); }
      var asset = AssetDatabase.LoadAssetAtPath(assetPath, assetType) as RenderPipelineAsset;
      if (asset == null)
      {
        MethodInfo create = null;
        foreach (var m in assetType.GetMethods(BindingFlags.Public | BindingFlags.Static))
          if (m.Name == "Create" && m.GetParameters().Length == 1) create = m;
        if (create == null) throw new Exception("UniversalRenderPipelineAsset.Create not found");
        asset = create.Invoke(null, new object[] { data }) as RenderPipelineAsset;
        AssetDatabase.CreateAsset(asset, assetPath);
      }
      GraphicsSettings.defaultRenderPipeline = asset;
      int level = QualitySettings.GetQualityLevel();
      for (int i = 0; i < QualitySettings.names.Length; i++)
      {
        QualitySettings.SetQualityLevel(i, false);
        QualitySettings.renderPipeline = asset;
      }
      QualitySettings.SetQualityLevel(level, false);
      AssetDatabase.SaveAssets();
      Debug.Log("SNOW: created and assigned a URP asset at " + assetPath);
    }

    static void SetupMaterials()
    {
      EnsureFolder(RESOURCES);
      bool urp = GraphicsSettings.defaultRenderPipeline != null;
      Keep(RESOURCES + "/SnowBaseLit.mat", urp ? "Universal Render Pipeline/Lit" : "Standard");
      Keep(RESOURCES + "/SnowBaseUnlit.mat", urp ? "Universal Render Pipeline/Unlit" : "Unlit/Color");
      // keeps the emissive Lit variant in player builds (glowing sights, signs)
      Keep(RESOURCES + "/SnowBaseLitEmissive.mat", urp ? "Universal Render Pipeline/Lit" : "Standard");
      var em = AssetDatabase.LoadAssetAtPath<Material>(RESOURCES + "/SnowBaseLitEmissive.mat");
      if (em != null && !em.IsKeywordEnabled("_EMISSION"))
      {
        em.EnableKeyword("_EMISSION"); em.SetColor("_EmissionColor", Color.white);
        em.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; EditorUtility.SetDirty(em); AssetDatabase.SaveAssets();
      }
    }

    static void Keep(string path, string shaderName)
    {
      var shader = Shader.Find(shaderName);
      if (shader == null) return;
      var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
      if (mat == null) { AssetDatabase.CreateAsset(new Material(shader), path); }
      else if (mat.shader != shader) { mat.shader = shader; EditorUtility.SetDirty(mat); }
    }

    static void SetupScene(bool force)
    {
      if (!File.Exists(SCENE))
      {
        var current = SceneManager.GetActiveScene();
        if (current.isDirty && !force) return; // never throw away someone's unsaved work
        EnsureFolder("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("SNOW").AddComponent<SnowGame>();
        EditorSceneManager.SaveScene(scene, SCENE);
        Debug.Log("SNOW: created " + SCENE + ". Press Play.");
      }
      var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
      bool listed = false; foreach (var s in list) if (s.path == SCENE) listed = true;
      if (!listed) { list.Insert(0, new EditorBuildSettingsScene(SCENE, true)); EditorBuildSettings.scenes = list.ToArray(); }
      if (SceneManager.GetActiveScene().path != SCENE && !SceneManager.GetActiveScene().isDirty) EditorSceneManager.OpenScene(SCENE);
    }
  }
}
