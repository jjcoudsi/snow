using System;

namespace Snow.Sim.Runner
{
  public static class Program
  {
    public static int Main(string[] args)
    {
      if (args.Length > 0 && args[0] == "escapelab") return EscapeLab.Run(args);
      if (args.Length > 0 && args[0] == "opening") return OpeningRun.Run(args);
      Console.WriteLine("runner ok (" + SimInfo.Name + ")");
      return 0;
    }
  }
}
