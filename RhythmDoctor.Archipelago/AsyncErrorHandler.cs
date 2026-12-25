namespace RhythmDoctor.Archipelago;

// ReSharper disable once UnusedType.Global
public static class AsyncErrorHandler
{
  // ReSharper disable once UnusedMember.Global
  public static void HandleException(Exception exception)
  {
    LogTo.Error(exception.ToString());
  }
}
