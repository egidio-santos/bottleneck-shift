namespace BottleneckShift.Simulation.Tests {
  using NUnit.Framework;
  using Quantum.Testing;

  public class SimulationSmokeTests {
    [Test]
    public void Smoke_FrameEmulatorStep_AdvancesFrameNumber() {
      using var emulator = FrameEmulator.Create();
      var startNumber = emulator.Frame.Number;

      emulator.Step(5);

      Assert.That(emulator.Frame.Number, Is.EqualTo(startNumber + 5));
    }
  }
}
