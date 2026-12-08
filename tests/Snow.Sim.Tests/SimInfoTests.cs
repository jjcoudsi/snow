using NUnit.Framework;

namespace Snow.Sim.Tests
{
  public class SimInfoTests
  {
    [Test]
    public void NameIsSnowSim()
    {
      Assert.That(SimInfo.Name, Is.EqualTo("Snow.Sim"));
    }
  }
}
