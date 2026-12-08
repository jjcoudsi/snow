// Named arguments for Loc.Format. Small, reusable (Clear() and refill each frame for HUD text),
// linear lookup over a handful of entries. Numbers are whole values: money in dollars, clock in
// absolute sim minutes (wrapped to the day), int as is. Text values are inserted verbatim, and a
// text value for a {x:key} placeholder overrides the key-name provider.
//   var a = new LocArgs { { "amount", 400 }, { "count", 3 } };
using System.Collections;
using System.Collections.Generic;

namespace Snow.Sim.Text
{
  public sealed class LocArgs : IEnumerable<string>
  {
    string[] _names;
    long[] _nums;
    string[] _texts;
    int _count;

    public LocArgs(int capacity = 6)
    {
      if (capacity < 1) capacity = 1;
      _names = new string[capacity];
      _nums = new long[capacity];
      _texts = new string[capacity];
    }

    public int Count => _count;

    public LocArgs Clear()
    {
      for (int i = 0; i < _count; i++) { _names[i] = null; _texts[i] = null; }
      _count = 0;
      return this;
    }

    public LocArgs Set(string name, long value) { int i = Slot(name); _nums[i] = value; _texts[i] = null; return this; }
    public LocArgs Set(string name, string value) { int i = Slot(name); _nums[i] = 0; _texts[i] = value ?? ""; return this; }

    // Collection-initializer support.
    public void Add(string name, long value) => Set(name, value);
    public void Add(string name, string value) => Set(name, value);

    internal int IndexOf(string name)
    {
      for (int i = 0; i < _count; i++)
        if (string.Equals(_names[i], name, System.StringComparison.Ordinal)) return i;
      return -1;
    }

    internal bool IsText(int i) => _texts[i] != null;
    internal string TextAt(int i) => _texts[i];
    internal long NumberAt(int i) => _nums[i];

    int Slot(string name)
    {
      if (string.IsNullOrEmpty(name)) throw new System.ArgumentException("LocArgs name is empty");
      int i = IndexOf(name);
      if (i >= 0) return i;
      if (_count == _names.Length)
      {
        int n = _count * 2;
        System.Array.Resize(ref _names, n);
        System.Array.Resize(ref _nums, n);
        System.Array.Resize(ref _texts, n);
      }
      _names[_count] = name;
      return _count++;
    }

    public IEnumerator<string> GetEnumerator()
    {
      for (int i = 0; i < _count; i++) yield return _names[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
  }
}
