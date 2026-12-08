using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace Snow.Sim.Tests.Core
{
  // Until W2-11's SaveCodec exists, this guards what it will capture: every type reachable from GameState's
  // public fields is plain serialisable data, and module fields added later (e.g. police M1-08) are reachable.
  public class GameStateShapeTests
  {
    // Types with their own save codec (state + ToJson/FromSave), not walked field by field.
    static readonly HashSet<Type> OwnCodec = new HashSet<Type> { typeof(GameClock), typeof(SimRandom) };

    static bool IsLeaf(Type t) =>
      t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(V2) || t == typeof(V3);

    static Dictionary<Type, List<FieldInfo>> Walk()
    {
      var seen = new Dictionary<Type, List<FieldInfo>>();
      var todo = new Stack<Type>();
      todo.Push(typeof(GameState));
      while (todo.Count > 0)
      {
        Type t = todo.Pop();
        if (IsLeaf(t) || OwnCodec.Contains(t) || seen.ContainsKey(t)) continue;
        if (t.IsArray) { todo.Push(t.GetElementType()); continue; }
        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>)) { todo.Push(t.GetGenericArguments()[0]); continue; }
        var fields = t.GetFields(BindingFlags.Public | BindingFlags.Instance).ToList();
        seen[t] = fields;
        foreach (var f in fields) todo.Push(f.FieldType);
      }
      return seen;
    }

    [Test]
    public void EverySavedTypeIsSerializablePlainData()
    {
      foreach (var kv in Walk())
      {
        Type t = kv.Key;
        Assert.That(t.Namespace, Does.StartWith("Snow.Sim"), t + " is outside Sim");
        Assert.That(t.IsDefined(typeof(SerializableAttribute), false), Is.True, t + " needs [Serializable]");
        Assert.That(t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Dictionary<,>), Is.False, t + ": use sorted lists");
        foreach (var f in kv.Value)
          Assert.That(f.FieldType.IsGenericType && f.FieldType.GetGenericTypeDefinition() == typeof(Dictionary<,>), Is.False,
            t.Name + "." + f.Name + ": dictionaries are not saved; use sorted lists");
      }
    }

    [Test]
    public void ModuleFieldsAreReachableFromGameState()
    {
      Dictionary<Type, List<FieldInfo>> all = Walk();
      bool Has(Type t, string field) => all.TryGetValue(t, out var fs) && fs.Any(f => f.Name == field);
      Assert.That(Has(typeof(Snow.Sim.Police.PoliceState), "StarLevel"), Is.True);
      Assert.That(Has(typeof(Snow.Sim.Police.PoliceState), "Known"), Is.True);
      Assert.That(Has(typeof(Snow.Sim.Police.PoliceState), "StopAnchor"), Is.True);
      Assert.That(Has(typeof(GameState), "Saturation"), Is.True);
      Assert.That(Has(typeof(SaturationState), "Entries"), Is.True);
      Assert.That(Has(typeof(PlayerState), "PackProduct"), Is.True);
      Assert.That(Has(typeof(WalletState), "LaunderedToday"), Is.True);
    }

    [Test]
    public void NewGameFillsEveryModuleObject()
    {
      var s = GameState.NewGame(1UL, null);
      foreach (var f in typeof(GameState).GetFields(BindingFlags.Public | BindingFlags.Instance))
        if (!f.FieldType.IsValueType) Assert.That(f.GetValue(s), Is.Not.Null, "GameState." + f.Name);
      Assert.That(s.Customers.Regulars, Is.Not.Null, "CustomersState.Regulars");
      foreach (var f in typeof(CustomersState).GetFields(BindingFlags.Public | BindingFlags.Instance))
        if (!f.FieldType.IsValueType && f.FieldType != typeof(string)) Assert.That(f.GetValue(s.Customers), Is.Not.Null, "CustomersState." + f.Name);
      foreach (var f in typeof(PlayerState).GetFields(BindingFlags.Public | BindingFlags.Instance))
        if (!f.FieldType.IsValueType && f.FieldType != typeof(string)) Assert.That(f.GetValue(s.Player(0)), Is.Not.Null, "PlayerState." + f.Name);
    }
  }
}
