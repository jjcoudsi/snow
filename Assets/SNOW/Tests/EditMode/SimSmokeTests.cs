// EditMode smoke test: proves the Snow.Sim assembly loads inside the Unity editor and the
// Unity Test Runner can see it. Real Sim rules are tested by tests/Snow.Sim.Tests (dotnet).
using NUnit.Framework;

namespace Snow.Sim.Tests.Unity
{
  public class SimSmokeTests
  {
    [Test]
    public void SimAssemblyLoads()
    {
      Assert.AreEqual("Snow.Sim", SimInfo.Name);
      Assert.AreEqual("Snow.Sim", typeof(SimInfo).Assembly.GetName().Name);
    }
  }
}
