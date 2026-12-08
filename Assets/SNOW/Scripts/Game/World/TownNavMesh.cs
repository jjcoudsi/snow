// M1-11: runtime NavMesh for Bayview, baked from the physics colliders after Town.Build (and after the
// vending machines and other static props exist). Uses only the built-in UnityEngine.AI API
// (NavMeshBuilder / NavMeshData / NavMesh.AddNavMeshData), so it compiles and runs whether or not the
// com.unity.ai.navigation package has resolved; NavMeshAgent or NavMesh.CalculatePath both work on it.
// The Sim SidewalkGraph decides where to go; this decides how to get there. If the bake fails, callers
// fall back to steering along graph edges (IsBaked == false).
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.AI;

namespace Snow.Game
{
  using Snow.Sim;
  using Snow.Sim.Nav;

  /// <summary>Bakes, holds and queries the town's NavMesh. One instance per world; Clear() before a rebuild.</summary>
  public sealed class TownNavMesh
  {
    /// <summary>Agent shape the mesh is baked for (cops and walkers; ai-programmer wave 1).</summary>
    public const float AgentRadius = TownLayout.AgentRadius, AgentHeight = 2f;

    /// <summary>Step the agent can climb: kerbs are 0.25 m, the pier deck 0.4 m above the sand.</summary>
    public const float AgentClimb = 0.45f;

    public const float AgentSlope = 45f;

    /// <summary>Agent type the data is registered under (the project's default Humanoid id).</summary>
    public int AgentTypeId { get; private set; }

    public bool IsBaked => _instance.valid;

    /// <summary>Milliseconds the last bake took, and how many collider sources it used.</summary>
    public float LastBakeMs { get; private set; }
    public int LastSourceCount { get; private set; }

    NavMeshData _data;
    NavMeshDataInstance _instance;
    readonly List<NavMeshBuildSource> _sources = new List<NavMeshBuildSource>();
    readonly List<NavMeshBuildMarkup> _markups = new List<NavMeshBuildMarkup>();
    readonly NavMeshPath _path = new NavMeshPath();

    /// <summary>
    /// World volume baked: the town inside its invisible walls plus the pier. Height stops at 3 m so
    /// roofs and wall tops don't become walkable islands.
    /// </summary>
    public static Bounds TownBounds()
    {
      float x0 = TownLayout.RoadX(0) - 14f, x1 = TownLayout.RoadX(TownLayout.RoadXCount - 1) + 14f;
      float z0 = TownLayout.RoadZ(0) - 14f, z1 = TownLayout.PierEndZ + 2f;
      var b = new Bounds();
      b.SetMinMax(new Vector3(x0, -1f, z0), new Vector3(x1, 3f, z1));
      return b;
    }

    /// <summary>
    /// Synchronous bake from every collider on layerMask inside <see cref="TownBounds"/> (pass
    /// GameContext.WorldMask so the player's capsule is left out). Call once the town and its static
    /// props are built, from Start or later (not Awake). Returns false and leaves IsBaked false on failure.
    /// </summary>
    public bool Bake(int layerMask)
    {
      Clear();
      var sw = Stopwatch.StartNew();
      var bounds = TownBounds();
      _sources.Clear(); _markups.Clear();
      NavMeshBuilder.CollectSources(bounds, layerMask, NavMeshCollectGeometry.PhysicsColliders, 0, _markups, _sources);
      LastSourceCount = _sources.Count;

      var settings = NavMesh.GetSettingsByID(0);
      AgentTypeId = settings.agentTypeID;
      settings.agentRadius = AgentRadius;
      settings.agentHeight = AgentHeight;
      settings.agentClimb = AgentClimb;
      settings.agentSlope = AgentSlope;

      _data = NavMeshBuilder.BuildNavMeshData(settings, _sources, bounds, Vector3.zero, Quaternion.identity);
      if (_data != null) _instance = NavMesh.AddNavMeshData(_data);
      sw.Stop();
      LastBakeMs = (float)sw.Elapsed.TotalMilliseconds;
      _sources.Clear();
      if (!IsBaked)
      {
        UnityEngine.Debug.LogWarning("[TownNavMesh] bake failed; cops fall back to graph steering");
        Clear();
        return false;
      }
      return true;
    }

    /// <summary>Removes the mesh (new world, or before a rebake).</summary>
    public void Clear()
    {
      if (_instance.valid) _instance.Remove();
      _instance = default;
      if (_data != null) UnityEngine.Object.Destroy(_data);
      _data = null;
    }

    /// <summary>Nearest point on the mesh within maxDist of p.</summary>
    public bool Snap(Vector3 p, out Vector3 onMesh, float maxDist = 1.5f)
    {
      if (IsBaked && NavMesh.SamplePosition(p, out var hit, maxDist, NavMesh.AllAreas)) { onMesh = hit.position; return true; }
      onMesh = p;
      return false;
    }

    /// <summary>
    /// A complete path from a to b into corners (cleared first; the reused NavMeshPath means no
    /// allocation per call once corners has grown). False when either end is off the mesh or the
    /// path is partial.
    /// </summary>
    public bool TryPath(Vector3 a, Vector3 b, List<Vector3> corners)
    {
      corners.Clear();
      if (!Snap(a, out var sa) || !Snap(b, out var sb)) return false;
      if (!NavMesh.CalculatePath(sa, sb, NavMesh.AllAreas, _path) || _path.status != NavMeshPathStatus.PathComplete) return false;
      int n = _path.GetCornersNonAlloc(_cornerBuf);
      for (int i = 0; i < n; i++) corners.Add(_cornerBuf[i]);
      return true;
    }

    readonly Vector3[] _cornerBuf = new Vector3[256];

    /// <summary>
    /// Dev check (M1-11 "cops reach the pier"): every graph node must snap onto the mesh, and the pier
    /// end must be reachable from the first corner. Logs one line; returns the number of failing nodes
    /// (0 = good). Allocates; call once after a bake, never per frame.
    /// </summary>
    public int VerifyGraph(SidewalkGraph graph)
    {
      if (!IsBaked || graph == null) { UnityEngine.Debug.LogWarning("[TownNavMesh] verify: not baked"); return -1; }
      int bad = 0, from = TownGraph.Corner(0, 0);
      var corners = new List<Vector3>();
      Vector3 start = OnGround(graph.Pos(from));
      for (int i = 0; i < graph.NodeCount; i++)
      {
        Vector3 p = OnGround(graph.Pos(i));
        if (!TryPath(start, p, corners)) { bad++; UnityEngine.Debug.LogWarning("[TownNavMesh] node " + i + " (" + graph.Kind(i) + ") at " + p + " unreachable"); }
      }
      int pier = graph.FirstOfKind(NavNodeKind.PierEnd);
      bool pierOk = pier >= 0 && TryPath(start, OnGround(graph.Pos(pier)), corners);
      UnityEngine.Debug.Log("[TownNavMesh] baked in " + LastBakeMs.ToString("0") + " ms from " + LastSourceCount + " colliders; "
        + (graph.NodeCount - bad) + "/" + graph.NodeCount + " graph nodes reachable; pier " + (pierOk ? "reachable" : "NOT reachable"));
      return bad;
    }

    static Vector3 OnGround(V2 p) => new Vector3(p.X, 0.5f, p.Z);
  }
}
