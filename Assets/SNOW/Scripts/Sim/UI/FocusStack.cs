// Snow.Sim UI (M1-16): who gets input, and what the cursor/look/move do for that layer
// (ui-programmer wave 1 §7, ux-designer §4-5, GAME_PLAN 11.2). Pure state; one Unity CursorApplier
// applies CursorPolicy.For(stack.Top). A transition consumes the frame: the key that opened or closed a
// layer is not seen by any layer that frame.
using System.Collections.Generic;

namespace Snow.Sim.UI
{
  /// <summary>Input layers, low to high in a typical stack. Gameplay is always at the bottom.</summary>
  public enum UiLayer { Gameplay, Phone, Sale, Talk, Search, Screen, Menu }

  /// <summary>What the cursor and the player controls do while a layer is on top.</summary>
  public readonly struct CursorPolicy
  {
    public readonly bool LockCursor;
    public readonly bool CursorVisible;
    public readonly bool Look;
    /// <summary>Walk speed multiplier (0 = no movement). Feel value, not money.</summary>
    public readonly float MoveScale;
    public readonly bool Sprint;
    public readonly bool Fire;
    public readonly bool Interact;
    /// <summary>The world clock runs (false only for menus: pause and main).</summary>
    public readonly bool WorldRuns;

    public CursorPolicy(bool lockCursor, bool cursorVisible, bool look, float moveScale, bool sprint, bool fire, bool interact, bool worldRuns)
    {
      LockCursor = lockCursor; CursorVisible = cursorVisible; Look = look; MoveScale = moveScale;
      Sprint = sprint; Fire = fire; Interact = interact; WorldRuns = worldRuns;
    }

    public static readonly CursorPolicy Gameplay = new CursorPolicy(true, false, true, 1f, true, true, true, true);
    /// <summary>Phone: world keeps running, walk 60%, no sprint, mouse-look stays live (GAME_PLAN 11.2).</summary>
    public static readonly CursorPolicy Phone = new CursorPolicy(true, false, true, 0.6f, false, false, false, true);
    /// <summary>Sale panel: can't move (WASD drives the panel), mouse-look stays (GAME_PLAN 8.1).</summary>
    public static readonly CursorPolicy Sale = new CursorPolicy(true, false, true, 0f, false, false, false, true);
    /// <summary>Conversation (4 lines max, no camera lock): look stays, no movement.</summary>
    public static readonly CursorPolicy Talk = new CursorPolicy(true, false, true, 0f, false, false, false, true);
    /// <summary>Cop stop-and-search: frozen, look stays.</summary>
    public static readonly CursorPolicy Search = new CursorPolicy(true, false, true, 0f, false, false, false, true);
    /// <summary>Full-screen result screens (caught, recap, pass out): free cursor, world held.</summary>
    public static readonly CursorPolicy Screen = new CursorPolicy(false, true, false, 0f, false, false, false, false);
    /// <summary>Pause, main menu, slots, settings, confirm: free visible cursor, world paused.</summary>
    public static readonly CursorPolicy Menu = new CursorPolicy(false, true, false, 0f, false, false, false, false);

    public static CursorPolicy For(UiLayer layer)
    {
      switch (layer)
      {
        case UiLayer.Phone: return Phone;
        case UiLayer.Sale: return Sale;
        case UiLayer.Talk: return Talk;
        case UiLayer.Search: return Search;
        case UiLayer.Screen: return Screen;
        case UiLayer.Menu: return Menu;
        default: return Gameplay;
      }
    }

    public bool SameAs(in CursorPolicy o) =>
      LockCursor == o.LockCursor && CursorVisible == o.CursorVisible && Look == o.Look && MoveScale == o.MoveScale
      && Sprint == o.Sprint && Fire == o.Fire && Interact == o.Interact && WorldRuns == o.WorldRuns;
  }

  /// <summary>The input focus stack. Gameplay can't be popped. A layer is in the stack at most once.</summary>
  public sealed class FocusStack
  {
    readonly List<UiLayer> _stack = new List<UiLayer>(8) { UiLayer.Gameplay };

    public UiLayer Top => _stack[_stack.Count - 1];
    public int Depth => _stack.Count;
    public UiLayer this[int index] => _stack[index];
    public CursorPolicy Cursor => CursorPolicy.For(Top);
    /// <summary>A push or pop happened this frame: nobody reads input until <see cref="BeginFrame"/>.</summary>
    public bool Consumed { get; private set; }

    /// <summary>Call once per frame before routing input.</summary>
    public void BeginFrame() => Consumed = false;

    public bool Has(UiLayer layer) => _stack.Contains(layer);

    /// <summary>True when this layer is on top and the frame was not consumed by a transition.</summary>
    public bool Accepts(UiLayer layer) => !Consumed && Top == layer;

    /// <summary>Pushes a layer (moving it to the top if it is already lower). Gameplay is ignored.</summary>
    public void Push(UiLayer layer)
    {
      if (layer == UiLayer.Gameplay || Top == layer) return;
      _stack.Remove(layer);
      _stack.Add(layer);
      Consumed = true;
    }

    /// <summary>Pops the top layer; never pops Gameplay. Returns the layer popped, or Gameplay if none.</summary>
    public UiLayer Pop()
    {
      if (_stack.Count <= 1) return UiLayer.Gameplay;
      var top = Top;
      _stack.RemoveAt(_stack.Count - 1);
      Consumed = true;
      return top;
    }

    /// <summary>Removes a layer wherever it is (an interrupt closing the phone under a search, for example).</summary>
    public bool Remove(UiLayer layer)
    {
      if (layer == UiLayer.Gameplay || !_stack.Remove(layer)) return false;
      Consumed = true;
      return true;
    }

    /// <summary>Back to gameplay only (new run, load, scene change: UI-09).</summary>
    public void Reset()
    {
      _stack.Clear();
      _stack.Add(UiLayer.Gameplay);
      Consumed = true;
    }
  }
}
