// PROTOTYPE - NOT FOR PRODUCTION
// M1-23: SNOW > Dev menu. In Play mode it drives the F1 dev panel (Game/Debug/DevPanel), so every item
// goes through the same DevCommands parser as the panel and the tests. Outside Play mode it only offers
// the Development Build switch (a release build has no panel: Game/Debug is compiled out).
using UnityEditor;
using UnityEngine;
using Snow.Game.DevTools;
using Snow.Sim.Dev;

namespace Snow.EditorTools
{
  public static class SnowDevMenu
  {
    const string Root = "SNOW/Dev/";
    const string DevBuild = Root + "Development Build (has dev panel)";

    static bool Live => EditorApplication.isPlaying && DevPanel.Instance != null;

    static void Run(string line)
    {
      if (!Live) { Debug.LogWarning("SNOW dev: enter Play mode first."); return; }
      DevResult r = DevPanel.Instance.Run(line);
      if (r.Ok) Debug.Log("SNOW dev> " + line + "\n" + r.Message);
      else Debug.LogWarning("SNOW dev> " + line + "\n" + r.Message);
    }

    [MenuItem(Root + "Toggle Panel (F1)", false, 0)] static void Toggle() { if (Live) DevPanel.Instance.Toggle(); }
    [MenuItem(Root + "Toggle Panel (F1)", true)] static bool ToggleOk() => Live;
    [MenuItem(Root + "Command Window...", false, 1)] static void Window() => SnowDevWindow.ShowWindow();
    [MenuItem(Root + "Toggle Rules (Legacy / M1)", false, 2)] static void Mode() { if (Live) DevPanel.Instance.ToggleMode(); }

    [MenuItem(Root + "Stars 0", false, 20)] static void Stars0() => Run("stars 0");
    [MenuItem(Root + "Stars 3", false, 21)] static void Stars3() => Run("stars 3");
    [MenuItem(Root + "Cash +1000 Dirty", false, 22)] static void CashDirty() => Run("cash 1000 dirty");
    [MenuItem(Root + "Cash +1000 Clean", false, 23)] static void CashClean() => Run("cash 1000 clean");
    [MenuItem(Root + "Toggle Raids", false, 24)] static void Raids() => Run("raids toggle");
    [MenuItem(Root + "Give Pistol", false, 25)] static void Pistol() => Run("give pistol");
    [MenuItem(Root + "Skip To Pay Dex (12)", false, 40)] static void Beat12() => Run("skipto 12");
    [MenuItem(Root + "Skip To Stage Gate (17)", false, 41)] static void Beat17() => Run("skipto 17");

    [MenuItem(Root + "Stars 0", true)] static bool V1() => Live;
    [MenuItem(Root + "Stars 3", true)] static bool V2() => Live;
    [MenuItem(Root + "Cash +1000 Dirty", true)] static bool V3() => Live;
    [MenuItem(Root + "Cash +1000 Clean", true)] static bool V4() => Live;
    [MenuItem(Root + "Toggle Raids", true)] static bool V5() => Live;
    [MenuItem(Root + "Give Pistol", true)] static bool V6() => Live;
    [MenuItem(Root + "Skip To Pay Dex (12)", true)] static bool V7() => Live;
    [MenuItem(Root + "Skip To Stage Gate (17)", true)] static bool V8() => Live;

    [MenuItem(DevBuild, false, 100)]
    static void ToggleDevBuild()
    {
      EditorUserBuildSettings.development = !EditorUserBuildSettings.development;
      Debug.Log("SNOW: Development Build " + (EditorUserBuildSettings.development ? "on (dev panel included)" : "off (dev panel stripped)"));
    }

    [MenuItem(DevBuild, true)]
    static bool ToggleDevBuildOk()
    {
      Menu.SetChecked(DevBuild, EditorUserBuildSettings.development);
      return true;
    }
  }

  /// <summary>Type dev commands from the editor while the game runs.</summary>
  public sealed class SnowDevWindow : EditorWindow
  {
    string _input = "";
    string _last = "";
    Vector2 _scroll;

    public static void ShowWindow() => GetWindow<SnowDevWindow>("SNOW Dev");

    void OnGUI()
    {
      bool live = EditorApplication.isPlaying && DevPanel.Instance != null;
      if (!live) EditorGUILayout.HelpBox("Enter Play mode to run dev commands.", MessageType.Info);
      using (new EditorGUI.DisabledScope(!live))
      {
        EditorGUILayout.BeginHorizontal();
        _input = EditorGUILayout.TextField(_input);
        bool enter = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return;
        if ((GUILayout.Button("Run", GUILayout.Width(60)) || enter) && live && _input.Trim().Length > 0)
        {
          _last = DevPanel.Instance.Run(_input).ToString();
          _input = "";
          GUI.FocusControl(null);
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.LabelField("Skip to beat");
        for (int r = 0; r < 3; r++)
        {
          EditorGUILayout.BeginHorizontal();
          for (int i = r * 6; i < r * 6 + 6; i++)
            if (GUILayout.Button(i.ToString()) && live) _last = DevPanel.Instance.Run("skipto " + i).ToString();
          EditorGUILayout.EndHorizontal();
        }
      }
      _scroll = EditorGUILayout.BeginScrollView(_scroll);
      EditorGUILayout.HelpBox(string.Join("\n", DevCommands.Help), MessageType.None);
      if (_last.Length > 0) EditorGUILayout.HelpBox(_last, MessageType.None);
      EditorGUILayout.EndScrollView();
    }
  }
}
