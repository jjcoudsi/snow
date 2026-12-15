// PROTOTYPE - NOT FOR PRODUCTION
// Wave 8: one-key frame benchmark (dev builds and the editor only; compiled out of release builds by the guard below).
// F8 starts (or aborts) a fixed run of segments; launching with -snowbench starts it 5 s after the first scene loads.
// Each segment records Time.unscaledDeltaTime and a few ProfilerRecorder counters into Sim/Dev/FrameStats, then the
// run writes a markdown report to <persistentDataPath>/bench/bench-<stamp>.md. Observations only: see
// docs/studio/wave8/PERF_BENCH.md for what the numbers decide. Self-bootstrapping: no scene or prefab edits.
#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using Snow.Sim.Dev;

namespace Snow.Game.DevTools
{
  /// <summary>Runs the fixed benchmark segments and writes the report. One instance, DontDestroyOnLoad.</summary>
  [DefaultExecutionOrder(32000)] // late: the sweep's LateUpdate must win over camera follow scripts
  public sealed class PerfBench : MonoBehaviour
  {
    enum Kind { Idle, CameraSweep, Stress }

    readonly struct Seg
    {
      public readonly string Name; public readonly Kind Kind; public readonly float Seconds;
      public Seg(string name, Kind kind, float seconds) { Name = name; Kind = kind; Seconds = seconds; }
    }

    /// <summary>The run, in order. Durations are wall-clock (unscaled) seconds.</summary>
    static readonly Seg[] Segments =
    {
      new Seg("A idle", Kind.Idle, 20f), // loc-ok: dev bench
      new Seg("B camera sweep", Kind.CameraSweep, 30f), // loc-ok: dev bench
      new Seg("C stress", Kind.Stress, 30f), // loc-ok: dev bench
    };

    const string CmdFlag = "-snowbench"; // loc-ok: command-line flag
    const float AutoStartDelay = 5f;
    const int StressBuyers = 8;
    const float StressSpawnEvery = 2f;

    /// <summary>Sweep loop over the M1 core town (x 0..184, z 0..120): high corners and two low street passes.</summary>
    static readonly Vector3[] SweepPoints =
    {
      new Vector3(-10f, 35f, -15f), new Vector3(92f, 8f, 40f), new Vector3(195f, 35f, -15f),
      new Vector3(195f, 35f, 135f), new Vector3(92f, 8f, 80f), new Vector3(-10f, 35f, 135f),
    };
    static readonly Vector3 SweepLookAt = new Vector3(92f, 0f, 60f);

    static PerfBench _instance;

    readonly struct Rec
    {
      public readonly string Name; public readonly double Scale; public readonly ProfilerRecorder R;
      public Rec(string name, double scale, ProfilerRecorder r) { Name = name; Scale = scale; R = r; }
    }

    readonly List<Rec> _recs = new List<Rec>();
    BenchReport _report;
    bool _running, _autoPending;
    int _seg;
    float _segT, _autoT, _spawnT;
    int _spawned;
    int _skipped;
    int _starsBefore = -1;
    Camera _cam;
    Vector3 _camPos;
    Quaternion _camRot;
    bool _camSaved;
    string _lastPath;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
      if (_instance != null) return;
      var go = new GameObject("SNOW Perf Bench");
      DontDestroyOnLoad(go);
      _instance = go.AddComponent<PerfBench>();
    }

    void Awake()
    {
      if (_instance != null && _instance != this) { Destroy(gameObject); return; }
      _instance = this;
      foreach (string a in Environment.GetCommandLineArgs())
        if (string.Equals(a, CmdFlag, StringComparison.OrdinalIgnoreCase)) _autoPending = true;
    }

    void OnDestroy()
    {
      if (_instance == this) _instance = null;
      RestoreCamera();
      DisposeRecorders();
    }

    void Update()
    {
      if (_autoPending)
      {
        _autoT += Time.unscaledDeltaTime;
        if (_autoT >= AutoStartDelay) { _autoPending = false; Begin(); }
      }

      Keyboard kb = Keyboard.current;
      if (kb != null && kb.f8Key.wasPressedThisFrame && !DevPanel.Captures)
      {
        if (_running) Finish(aborted: true);
        else Begin();
        return; // the key frame is not a sample
      }
      if (!_running) return;

      float dt = Time.unscaledDeltaTime;
      Seg seg = Segments[_seg];
      if (Time.timeScale == 0f || DevPanel.Captures)
      {
        // Paused or the dev panel has focus: not a gameplay frame. Wall-clock still advances so the run ends.
        _skipped++;
        _segT += dt;
        if (_segT >= seg.Seconds) EndSegment();
        return;
      }
      BenchSegment bs = _report.Segment(seg.Name);
      bs.AddFrame(dt * 1000.0);
      foreach (Rec r in _recs)
        if (r.R.Valid) bs.AddCounter(r.Name, r.R.LastValue * r.Scale);

      if (seg.Kind == Kind.Stress) TickStress(dt);

      _segT += dt;
      if (_segT >= seg.Seconds) EndSegment();
    }

    void LateUpdate()
    {
      if (!_running || Segments[_seg].Kind != Kind.CameraSweep || _cam == null) return;
      float u = Mathf.Clamp01(_segT / Segments[_seg].Seconds) * SweepPoints.Length;
      int i = Mathf.FloorToInt(u) % SweepPoints.Length;
      Vector3 p = Vector3.Lerp(SweepPoints[i], SweepPoints[(i + 1) % SweepPoints.Length], u - Mathf.Floor(u));
      _cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(SweepLookAt - p, Vector3.up));
    }

    void Begin()
    {
      _report = new BenchReport();
      _skipped = 0;
      _seg = -1;
      _running = true;
      StartRecorders();
      NextSegment();
      Debug.Log("[PerfBench] started (" + Segments.Length + " segments)");
    }

    void NextSegment()
    {
      _seg++;
      _segT = 0f;
      if (_seg >= Segments.Length) { Finish(aborted: false); return; }
      Seg seg = Segments[_seg];
      _report.Segment(seg.Name);
      if (seg.Kind == Kind.CameraSweep) SaveCamera();
      if (seg.Kind == Kind.Stress) BeginStress();
    }

    void EndSegment()
    {
      Seg seg = Segments[_seg];
      CountSkinned(_report.Segment(seg.Name));
      if (seg.Kind == Kind.CameraSweep) RestoreCamera();
      if (seg.Kind == Kind.Stress) EndStress();
      NextSegment();
    }

    void Finish(bool aborted)
    {
      if (aborted && _seg >= 0 && _seg < Segments.Length)
      {
        Seg seg = Segments[_seg];
        CountSkinned(_report.Segment(seg.Name));
        if (seg.Kind == Kind.CameraSweep) RestoreCamera();
        if (seg.Kind == Kind.Stress) EndStress();
      }
      _running = false;
      DisposeRecorders();
      WriteReport(aborted);
    }

    // ---- counters -----------------------------------------------------------------------------------------

    void StartRecorders()
    {
      DisposeRecorders();
      Add("draw calls", ProfilerCategory.Render, "Draw Calls Count", 1.0); // loc-ok: profiler counter
      Add("batches", ProfilerCategory.Render, "Batches Count", 1.0); // loc-ok: profiler counter
      Add("setpass", ProfilerCategory.Render, "SetPass Calls Count", 1.0); // loc-ok: profiler counter
      Add("GC alloc KB/frame", ProfilerCategory.Memory, "GC Allocated In Frame", 1.0 / 1024.0); // loc-ok: profiler counter
      Add("used MB", ProfilerCategory.Memory, "Total Used Memory", 1.0 / (1024.0 * 1024.0)); // loc-ok: profiler counter
      Add("main thread ms", ProfilerCategory.Internal, "Main Thread", 1e-6); // loc-ok: profiler counter (ns)
    }

    void Add(string name, ProfilerCategory cat, string stat, double scale)
    {
      ProfilerRecorder r = ProfilerRecorder.StartNew(cat, stat);
      _recs.Add(new Rec(name, scale, r));
    }

    void DisposeRecorders()
    {
      foreach (Rec r in _recs) r.R.Dispose();
      _recs.Clear();
    }

    static void CountSkinned(BenchSegment bs)
    {
      SkinnedMeshRenderer[] all = FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None);
      int active = 0, visible = 0;
      foreach (SkinnedMeshRenderer s in all)
      {
        if (s == null || !s.enabled || !s.gameObject.activeInHierarchy) continue;
        active++;
        if (s.isVisible) visible++;
      }
      bs.AddCounter("skinned active", active); // loc-ok: dev bench
      bs.AddCounter("skinned visible", visible); // loc-ok: dev bench
    }

    // ---- camera sweep -------------------------------------------------------------------------------------

    void SaveCamera()
    {
      _cam = Camera.main;
      if (_cam == null) { Debug.LogWarning("[PerfBench] no Camera.main: sweep records a static view"); return; }
      _camPos = _cam.transform.position;
      _camRot = _cam.transform.rotation;
      _camSaved = true;
    }

    void RestoreCamera()
    {
      if (_camSaved && _cam != null) _cam.transform.SetPositionAndRotation(_camPos, _camRot);
      _camSaved = false;
      _cam = null;
    }

    // ---- stress -------------------------------------------------------------------------------------------

    void BeginStress()
    {
      _spawnT = 0f;
      _spawned = 0;
      DevCommands cmd = DevPanel.Commands;
      if (cmd == null) { Debug.LogWarning("[PerfBench] no DevCommands bound: stress runs without stars/spawns"); return; }
      _starsBefore = cmd.Context?.State?.Police != null ? cmd.Context.State.Police.StarLevel : -1;
      Debug.Log("[PerfBench] " + cmd.Execute("stars 3")); // loc-ok: dev command
    }

    void TickStress(float dt)
    {
      if (_spawned >= StressBuyers) return;
      _spawnT -= dt;
      if (_spawnT > 0f) return;
      _spawnT = StressSpawnEvery;
      DevCommands cmd = DevPanel.Commands;
      if (cmd == null) { _spawned = StressBuyers; return; }
      cmd.Execute("spawn buyer"); // loc-ok: dev command
      _spawned++;
    }

    void EndStress()
    {
      DevCommands cmd = DevPanel.Commands;
      if (cmd != null && _starsBefore >= 0) cmd.Execute("stars " + _starsBefore); // loc-ok: dev command
      _starsBefore = -1;
    }

    // ---- report -------------------------------------------------------------------------------------------

    void WriteReport(bool aborted)
    {
      DateTime now = DateTime.Now;
      _report.AddHeader("Date", now.ToString("yyyy-MM-dd HH:mm:ss")); // loc-ok: dev report
      _report.AddHeader("GPU", SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + ", " + SystemInfo.graphicsMemorySize + " MB)"); // loc-ok: dev report
      _report.AddHeader("CPU", SystemInfo.processorType + " x" + SystemInfo.processorCount + ", RAM " + SystemInfo.systemMemorySize + " MB"); // loc-ok: dev report
      _report.AddHeader("Resolution", Screen.width + "x" + Screen.height + " " + Screen.fullScreenMode); // loc-ok: dev report
      int q = QualitySettings.GetQualityLevel();
      string qName = q >= 0 && q < QualitySettings.names.Length ? QualitySettings.names[q] : q.ToString();
      _report.AddHeader("Quality", qName + " (lodBias " + QualitySettings.lodBias + ", skinWeights " + QualitySettings.skinWeights + ")"); // loc-ok: dev report
      _report.AddHeader("VSync / target fps", QualitySettings.vSyncCount + " / " + Application.targetFrameRate); // loc-ok: dev report
      _report.AddHeader("Unity", Application.unityVersion + (Application.isEditor ? " (Editor Play mode)" : Debug.isDebugBuild ? " (Development Build)" : "")); // loc-ok: dev report
      _report.AddHeader("Game version", Application.version); // loc-ok: dev report
      _report.AddHeader("Skipped frames", _skipped + " (paused or dev panel open; not sampled)"); // loc-ok: dev report
      if (_skipped > 0) Debug.Log("[PerfBench] skipped " + _skipped + " frames (paused or dev panel open)");
      if (aborted) _report.AddHeader("Note", "aborted with F8; the last segment is partial"); // loc-ok: dev report

      try
      {
        string dir = Path.Combine(Application.persistentDataPath, "bench"); // loc-ok: folder name
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, $"bench-{now:yyyyMMdd-HHmmss}.md"); // loc-ok: file name
        File.WriteAllText(path, _report.ToMarkdown());
        _lastPath = path;
        Debug.Log("[PerfBench] report written: " + path);
      }
      catch (Exception e)
      {
        Debug.LogError("[PerfBench] could not write report: " + e.Message);
      }
    }

    void OnGUI()
    {
      if (!_running && _lastPath == null) return;
      string text = _running
        ? $"BENCH {Segments[_seg].Name}  {Mathf.Max(0f, Segments[_seg].Seconds - _segT):0}s left  ({_seg + 1}/{Segments.Length})  F8 aborts" // loc-ok: dev overlay
        : "BENCH done: " + _lastPath; // loc-ok: dev overlay
      GUI.Label(new Rect(12, Screen.height - 32, Screen.width - 24, 24), text); // loc-ok: dev overlay
    }
  }
}
#endif
