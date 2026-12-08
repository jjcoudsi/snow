// Snow.Sim nav (M1-11): the sidewalk graph (GAME_PLAN 9.x "Navigation", ARCHITECTURE Sim/Nav). Decides
// where cops and walkers go: patrol steps, search sweeps around the LKP, routes to the pier. Movement
// itself is the Runtime's job (TownNavMesh, or steering along these edges). Nodes are 2D (x, z) points;
// edges are undirected with their length as cost. Queries reuse buffers sized at build time, so after
// the first call a query allocates nothing (only a caller's List may grow once). Not thread-safe.
using System;
using System.Collections.Generic;

namespace Snow.Sim.Nav
{
  /// <summary>What a node is, for picking spawn and patrol points.</summary>
  public enum NavNodeKind : byte
  {
    /// <summary>One of the 80 corner nodes (a lattice point beside a crossing).</summary>
    Corner = 0,
    /// <summary>Between corners along a sidewalk or the beach line.</summary>
    MidBlock = 1,
    /// <summary>On the beach line where the pier lane starts.</summary>
    PierFoot = 2,
    /// <summary>On the pier deck.</summary>
    Pier = 3,
    /// <summary>The far end of the pier.</summary>
    PierEnd = 4,
  }

  /// <summary>An immutable graph of walkable points with A*, nearest-node and radius queries.</summary>
  public sealed class SidewalkGraph
  {
    readonly V2[] _pos;
    readonly NavNodeKind[] _kind;
    readonly int[] _first;     // CSR: edges of node n are [_first[n], _first[n + 1])
    readonly int[] _to;
    readonly float[] _len;
    readonly bool[] _crossing;

    // A* scratch, sized once
    readonly float[] _g;
    readonly int[] _from;
    readonly int[] _seen;      // == _stamp when _g/_from are valid this query
    readonly int[] _shut;      // == _stamp when closed this query
    readonly int[] _heap;      // binary heap of node ids keyed by _f
    readonly float[] _f;
    readonly int[] _queue;     // BFS
    int _stamp;

    SidewalkGraph(V2[] pos, NavNodeKind[] kind, int[] first, int[] to, float[] len, bool[] crossing)
    {
      _pos = pos; _kind = kind; _first = first; _to = to; _len = len; _crossing = crossing;
      int n = pos.Length;
      _g = new float[n]; _from = new int[n]; _seen = new int[n]; _shut = new int[n];
      _heap = new int[Math.Max(1, _to.Length + 1)]; _f = new float[n]; _queue = new int[n];
    }

    // ---- shape ---------------------------------------------------------------------------------

    public int NodeCount => _pos.Length;
    public int EdgeCount => _to.Length / 2;

    public V2 Pos(int node) => _pos[node];
    public NavNodeKind Kind(int node) => _kind[node];
    public int Degree(int node) => _first[node + 1] - _first[node];

    /// <summary>The k-th neighbour of node (0 &lt;= k &lt; Degree).</summary>
    public int Neighbor(int node, int k) => _to[_first[node] + k];

    /// <summary>Length of the k-th edge of node.</summary>
    public float EdgeLength(int node, int k) => _len[_first[node] + k];

    /// <summary>True when the k-th edge of node crosses a road (a crosswalk at a corner).</summary>
    public bool IsCrossing(int node, int k) => _crossing[_first[node] + k];

    /// <summary>True when a and b share an edge.</summary>
    public bool Adjacent(int a, int b)
    {
      for (int e = _first[a]; e < _first[a + 1]; e++) if (_to[e] == b) return true;
      return false;
    }

    /// <summary>The first node of a kind, or -1 (PierEnd and PierFoot are unique in the town graph).</summary>
    public int FirstOfKind(NavNodeKind kind)
    {
      for (int i = 0; i < _kind.Length; i++) if (_kind[i] == kind) return i;
      return -1;
    }

    // ---- point queries -------------------------------------------------------------------------

    /// <summary>Closest node to p (straight-line), or -1 for an empty graph.</summary>
    public int Nearest(V2 p)
    {
      int best = -1; float bd = float.MaxValue;
      for (int i = 0; i < _pos.Length; i++)
      {
        float dx = _pos[i].X - p.X, dz = _pos[i].Z - p.Z, d = dx * dx + dz * dz;
        if (d < bd) { bd = d; best = i; }
      }
      return best;
    }

    /// <summary>Clears into, then adds every node within radius of centre (search sweeps). Returns the count.</summary>
    public int NodesWithin(V2 centre, float radius, List<int> into)
    {
      into.Clear();
      float r2 = radius * radius;
      for (int i = 0; i < _pos.Length; i++)
      {
        float dx = _pos[i].X - centre.X, dz = _pos[i].Z - centre.Z;
        if (dx * dx + dz * dz <= r2) into.Add(i);
      }
      return into.Count;
    }

    /// <summary>
    /// A random neighbour of node for a patrol walk, avoiding an immediate U-turn back to cameFrom
    /// (unless it is a dead end). -1 if node has no edges.
    /// </summary>
    public int PatrolStep(int node, int cameFrom, IRandom rng)
    {
      int deg = Degree(node);
      if (deg == 0) return -1;
      if (deg == 1) return Neighbor(node, 0);
      int choices = deg;
      bool skip = cameFrom >= 0 && Adjacent(node, cameFrom);
      if (skip) choices--;
      int pick = rng.Range(0, choices);
      for (int k = 0; k < deg; k++)
      {
        int nb = Neighbor(node, k);
        if (skip && nb == cameFrom) continue;
        if (pick-- == 0) return nb;
      }
      return Neighbor(node, 0);
    }

    // ---- paths ---------------------------------------------------------------------------------

    /// <summary>
    /// Shortest path from start to goal by A* (straight-line heuristic, admissible because every edge
    /// cost is its straight length). Clears path, then fills it start..goal inclusive. False (path
    /// empty) when unreachable or an index is out of range.
    /// </summary>
    public bool FindPath(int start, int goal, List<int> path)
    {
      path.Clear();
      int n = _pos.Length;
      if ((uint)start >= (uint)n || (uint)goal >= (uint)n) return false;
      if (start == goal) { path.Add(start); return true; }
      NextStamp();
      int heapCount = 0;
      _g[start] = 0f; _from[start] = -1; _seen[start] = _stamp;
      _f[start] = Dist(start, goal);
      Push(start, ref heapCount);
      while (heapCount > 0)
      {
        int cur = Pop(ref heapCount);
        if (_shut[cur] == _stamp) continue; // stale heap entry
        if (cur == goal) { Unwind(goal, path); return true; }
        _shut[cur] = _stamp;
        float gc = _g[cur];
        for (int e = _first[cur]; e < _first[cur + 1]; e++)
        {
          int nb = _to[e];
          if (_shut[nb] == _stamp) continue;
          float gn = gc + _len[e];
          if (_seen[nb] == _stamp && gn >= _g[nb]) continue;
          _seen[nb] = _stamp; _g[nb] = gn; _from[nb] = cur;
          _f[nb] = gn + Dist(nb, goal);
          if (heapCount < _heap.Length) Push(nb, ref heapCount);
        }
      }
      return false;
    }

    /// <summary>Total edge length along a node path (0 for fewer than two nodes).</summary>
    public float PathLength(List<int> path)
    {
      float sum = 0f;
      for (int i = 1; i < path.Count; i++) sum += Dist(path[i - 1], path[i]);
      return sum;
    }

    /// <summary>Number of nodes reachable from start, start included (0 if out of range).</summary>
    public int ReachableCount(int start)
    {
      int n = _pos.Length;
      if ((uint)start >= (uint)n) return 0;
      NextStamp();
      int head = 0, tail = 0;
      _queue[tail++] = start; _seen[start] = _stamp;
      while (head < tail)
      {
        int cur = _queue[head++];
        for (int e = _first[cur]; e < _first[cur + 1]; e++)
        {
          int nb = _to[e];
          if (_seen[nb] == _stamp) continue;
          _seen[nb] = _stamp; _queue[tail++] = nb;
        }
      }
      return tail;
    }

    float Dist(int a, int b)
    {
      float dx = _pos[a].X - _pos[b].X, dz = _pos[a].Z - _pos[b].Z;
      return (float)Math.Sqrt(dx * dx + dz * dz);
    }

    void NextStamp()
    {
      if (++_stamp == int.MaxValue)
      {
        Array.Clear(_seen, 0, _seen.Length); Array.Clear(_shut, 0, _shut.Length); _stamp = 1;
      }
    }

    void Unwind(int goal, List<int> path)
    {
      for (int c = goal; c >= 0; c = _from[c]) path.Add(c);
      path.Reverse();
    }

    void Push(int node, ref int count)
    {
      int i = count++;
      _heap[i] = node;
      float f = _f[node];
      while (i > 0)
      {
        int p = (i - 1) >> 1;
        if (_f[_heap[p]] <= f) break;
        _heap[i] = _heap[p]; i = p;
      }
      _heap[i] = node;
    }

    int Pop(ref int count)
    {
      int top = _heap[0];
      int last = _heap[--count];
      if (count == 0) return top;
      float f = _f[last];
      int i = 0;
      while (true)
      {
        int l = 2 * i + 1;
        if (l >= count) break;
        int r = l + 1, c = r < count && _f[_heap[r]] < _f[_heap[l]] ? r : l;
        if (_f[_heap[c]] >= f) break;
        _heap[i] = _heap[c]; i = c;
      }
      _heap[i] = last;
      return top;
    }

    // ---- building ------------------------------------------------------------------------------

    /// <summary>Collects nodes and edges, then <see cref="Build"/> freezes them into a graph.</summary>
    public sealed class Builder
    {
      readonly List<V2> _p = new List<V2>();
      readonly List<NavNodeKind> _k = new List<NavNodeKind>();
      readonly List<(int a, int b, bool crossing)> _e = new List<(int, int, bool)>();

      public int NodeCount => _p.Count;
      public V2 PosOf(int node) => _p[node];

      public int AddNode(V2 pos, NavNodeKind kind) { _p.Add(pos); _k.Add(kind); return _p.Count - 1; }

      /// <summary>Undirected edge; duplicates and self-loops are ignored.</summary>
      public void AddEdge(int a, int b, bool crossing = false)
      {
        if (a == b || (uint)a >= (uint)_p.Count || (uint)b >= (uint)_p.Count) return;
        for (int i = 0; i < _e.Count; i++)
          if ((_e[i].a == a && _e[i].b == b) || (_e[i].a == b && _e[i].b == a)) return;
        _e.Add((a, b, crossing));
      }

      public SidewalkGraph Build()
      {
        int n = _p.Count;
        var deg = new int[n + 1];
        foreach (var e in _e) { deg[e.a]++; deg[e.b]++; }
        var first = new int[n + 1];
        for (int i = 0; i < n; i++) first[i + 1] = first[i] + deg[i];
        var fill = new int[n];
        int m = first[n];
        var to = new int[m]; var len = new float[m]; var cr = new bool[m];
        foreach (var e in _e)
        {
          float l = (_p[e.a] - _p[e.b]).Length;
          int ia = first[e.a] + fill[e.a]++; to[ia] = e.b; len[ia] = l; cr[ia] = e.crossing;
          int ib = first[e.b] + fill[e.b]++; to[ib] = e.a; len[ib] = l; cr[ib] = e.crossing;
        }
        return new SidewalkGraph(_p.ToArray(), _k.ToArray(), first, to, len, cr);
      }
    }

    /// <summary>The Bayview graph from <see cref="TownLayout"/>: see <see cref="TownGraph"/>.</summary>
    public static SidewalkGraph BuildTown() => TownGraph.Build();
  }
}
