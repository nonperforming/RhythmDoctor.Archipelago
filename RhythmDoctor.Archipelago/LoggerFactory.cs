namespace RhythmDoctor.Archipelago;

public static class LoggerFactory
{
  public static Logger GetLogger<T>()
  {
    return new Logger();
  }

  public class Logger
  {
    private ManualLogSource _logSource = Plugin.Logger;

    public void Trace(string message) => _logSource.LogDebug(message);

    public void Trace(string format, params object[] args) => _logSource.LogDebug(string.Format(format, args));

    public void Trace(Exception exception, string format, params object[] args) => _logSource.LogDebug(exception);

    // Even with us publicizing BepInEx.Core, this is not accessible.
    // Why?
    public bool IsTraceEnabled => true; // ConsoleLogListener.ConfigConsoleDisplayedLevel.Value.HasFlag(LogLevel.Debug);

    public void Debug(string message) => _logSource.LogDebug(message);

    public void Debug(string format, params object[] args) => _logSource.LogDebug(string.Format(format, args));

    public void Debug(Exception exception, string format, params object[] args) => _logSource.LogDebug(exception);

    public bool IsDebugEnabled => true; // ConsoleLogListener.ConfigConsoleDisplayedLevel.Value.HasFlag(LogLevel.Debug);

    public void Information(string message) => _logSource.LogInfo(message);

    public void Information(string format, params object[] args) => _logSource.LogInfo(string.Format(format, args));

    public void Information(Exception exception, string format, params object[] args) => _logSource.LogInfo(exception);

    public bool IsInformationEnabled => true;

    public void Warning(string message) => _logSource.LogWarning(message);

    public void Warning(string format, params object[] args) => _logSource.LogWarning(string.Format(format, args));

    public void Warning(Exception exception, string format, params object[] args) => _logSource.LogWarning(exception);

    public bool IsWarningEnabled => true;

    public void Error(string message) => _logSource.LogError(message);

    public void Error(string format, params object[] args) => _logSource.LogError(string.Format(format, args));

    public void Error(Exception exception, string format, params object[] args) => _logSource.LogError(exception);

    public bool IsErrorEnabled => true;

    public void Fatal(string message) => _logSource.LogFatal(message);

    public void Fatal(string format, params object[] args) => _logSource.LogFatal(string.Format(format, args));

    public void Fatal(Exception exception, string format, params object[] args) => _logSource.LogFatal(exception);

    public bool IsFatalEnabled => true;
  }
}
