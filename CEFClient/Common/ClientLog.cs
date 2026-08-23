namespace CefClient.Common;

internal static class ClientLog
{
    private static readonly object SyncRoot = new();
    private static readonly string LogDirectory = Path.Combine(AppContext.BaseDirectory, "logs");

    public static void Write(string message, Exception? exception = null)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            var line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} {message}";
            if (exception is not null)
                line += Environment.NewLine + exception;
            lock (SyncRoot)
                File.AppendAllText(Path.Combine(LogDirectory, $"cef-{DateTime.UtcNow:yyyyMMdd}.log"), line + Environment.NewLine);
        }
        catch
        {
            // Logging must never terminate the browser process.
        }
    }
}
