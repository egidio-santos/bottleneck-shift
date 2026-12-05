namespace Quantum {
  using System;

  public static class ByWorkerCount {
    public static T Pick<T>(T[] valuesByWorkerCount, int workerCount, T whenEmpty) {
      if (valuesByWorkerCount == null || valuesByWorkerCount.Length == 0) {
        return whenEmpty;
      }
      return valuesByWorkerCount[Math.Clamp(workerCount, 1, valuesByWorkerCount.Length) - 1];
    }
  }
}
