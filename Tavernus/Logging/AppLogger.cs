namespace Tavernus.Logging;

public sealed class AppLogger
{
    private readonly string _path;
    private readonly object _lock = new();

    public AppLogger()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tavernus", "Logs");
        Directory.CreateDirectory(folder);
        _path = Path.Combine(folder, $"tavernus-{DateTime.Now:yyyyMMdd-HHmmss}.log");
        Info($"App startup. Version=0.1.0 OS={Environment.OSVersion}");
    }

    public void Info(string message) => Write("INFO", message, null);
    public void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private void Write(string level, string message, Exception? exception)
    {
        lock (_lock)
        {
            File.AppendAllText(_path, $"{DateTimeOffset.Now:O} [{level}] {message}{Environment.NewLine}{exception}{Environment.NewLine}");
        }
    }
}
